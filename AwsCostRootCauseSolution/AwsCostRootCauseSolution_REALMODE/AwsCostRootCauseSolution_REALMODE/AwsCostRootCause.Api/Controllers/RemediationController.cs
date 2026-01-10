using AwsCostRootCause.Api.Data;
using AwsCostRootCause.Api.Domain;
using AwsCostRootCause.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AwsCostRootCause.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RemediationController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IRootCauseRepository _repo;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<RemediationController> _logger;

    public RemediationController(
        AppDbContext db,
        IRootCauseRepository repo,
        IHttpClientFactory httpClientFactory,
        IConfiguration config,
        ILogger<RemediationController> logger)
    {
        _db = db;
        _repo = repo;
        _httpClientFactory = httpClientFactory;
        _config = config;
        _logger = logger;
    }

    public record RemediationRequestDto(int RootCauseId, string RequestedBy, string? Note);

    [HttpPost("requests")]
    public async Task<IActionResult> Create([FromBody] RemediationRequestDto dto, CancellationToken ct)
    {
        // Get root cause details
        var rootCause = await _repo.GetByIdAsync(dto.RootCauseId, ct);
        if (rootCause == null)
        {
            return NotFound(new { message = "Root cause not found." });
        }

        var req = new RemediationRequest
        {
            RootCauseId = dto.RootCauseId,
            RequestedBy = dto.RequestedBy,
            Note = dto.Note,
            Status = "PendingApproval",
            CreatedAt = DateTimeOffset.UtcNow
        };

        _db.RemediationRequests.Add(req);
        await _db.SaveChangesAsync(ct);

        // Send Teams notification
        await SendTeamsNotificationAsync(req, rootCause, ct);

        return Ok(new { message = "Remediation request created and Teams notification sent.", id = req.Id });
    }

    private async Task SendTeamsNotificationAsync(
        RemediationRequest request, 
        RootCause rootCause, 
        CancellationToken ct)
    {
        try
        {
            var webhookUrl = _config["Teams:WebhookUrl"];
            if (string.IsNullOrEmpty(webhookUrl))
            {
                _logger.LogWarning("Teams webhook URL not configured. Skipping notification.");
                return;
            }

            var dailyWaste = rootCause.Delta / ((rootCause.EndDate.DayNumber - rootCause.StartDate.DayNumber) + 1);
            var detailsUrl = $"http://localhost:5001/RootCauseDetail/{rootCause.Id}";

            var teamsMessage = new
            {
                type = "message",
                attachments = new[]
                {
                    new
                    {
                        contentType = "application/vnd.microsoft.card.adaptive",
                        content = new
                        {
                            type = "AdaptiveCard",
                            body = new object[]
                            {
                                new
                                {
                                    type = "TextBlock",
                                    size = "Large",
                                    weight = "Bolder",
                                    text = "🚨 Cost Remediation Request",
                                    color = "Attention"
                                },
                                new
                                {
                                    type = "FactSet",
                                    facts = new[]
                                    {
                                        new { title = "Request ID:", value = request.Id.ToString() },
                                        new { title = "Requested By:", value = request.RequestedBy },
                                        new { title = "Status:", value = request.Status },
                                        new { title = "Service:", value = rootCause.Service },
                                        new { title = "Account ID:", value = rootCause.AccountId },
                                        new { title = "Cost Increase:", value = $"₹{rootCause.Delta:N0} ({rootCause.PercentChange:P0})" },
                                        new { title = "Daily Waste:", value = $"₹{dailyWaste:N0}" },
                                        new { title = "Likely Cause:", value = rootCause.LikelyCauseType ?? "Unknown" },
                                        new { title = "Team:", value = rootCause.LikelyOwnerTeam ?? "Unassigned" },
                                        new { title = "Feature:", value = rootCause.LikelyFeature ?? "Not Mapped" }
                                    }
                                },
                                new
                                {
                                    type = "TextBlock",
                                    text = request.Note ?? "No additional notes provided.",
                                    wrap = true,
                                    spacing = "Medium"
                                },
                                new
                                {
                                    type = "TextBlock",
                                    text = "**AI Summary:**",
                                    weight = "Bolder",
                                    spacing = "Medium"
                                },
                                new
                                {
                                    type = "TextBlock",
                                    text = !string.IsNullOrWhiteSpace(rootCause.AiSummary) 
                                        ? rootCause.AiSummary 
                                        : "No AI summary available.",
                                    wrap = true,
                                    isSubtle = true
                                }
                            },
                            actions = new[]
                            {
                                new
                                {
                                    type = "Action.OpenUrl",
                                    title = "View Details",
                                    url = detailsUrl
                                },
                                new
                                {
                                    type = "Action.OpenUrl",
                                    title = "Approve Request",
                                    url = $"http://localhost:5000/api/remediation/requests/{request.Id}/approve"
                                },
                                new
                                {
                                    type = "Action.OpenUrl",
                                    title = "Reject Request",
                                    url = $"http://localhost:5000/api/remediation/requests/{request.Id}/reject"
                                }
                            },
                            schema = "http://adaptivecards.io/schemas/adaptive-card.json",
                            version = "1.4"
                        }
                    }
                }
            };

            var httpClient = _httpClientFactory.CreateClient();
            var response = await httpClient.PostAsJsonAsync(webhookUrl, teamsMessage, ct);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Teams notification sent successfully for remediation request {RequestId}", request.Id);
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync(ct);
                _logger.LogError("Failed to send Teams notification. Status: {Status}, Error: {Error}", 
                    response.StatusCode, errorContent);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending Teams notification for remediation request {RequestId}", request.Id);
            // Don't throw - notification failure shouldn't block the remediation request
        }
    }

    [HttpPost("requests/{id:int}/approve")]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        var request = await _db.RemediationRequests.FindAsync(new object[] { id }, ct);
        if (request == null)
        {
            return NotFound(new { message = "Remediation request not found." });
        }

        request.Status = "Approved";
        request.ApprovedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Remediation request {RequestId} approved", id);

        return Ok(new { message = "Remediation request approved.", status = request.Status });
    }

    [HttpPost("requests/{id:int}/reject")]
    public async Task<IActionResult> Reject(int id, CancellationToken ct)
    {
        var request = await _db.RemediationRequests.FindAsync(new object[] { id }, ct);
        if (request == null)
        {
            return NotFound(new { message = "Remediation request not found." });
        }

        request.Status = "Rejected";
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Remediation request {RequestId} rejected", id);

        return Ok(new { message = "Remediation request rejected.", status = request.Status });
    }

    [HttpGet("requests")]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var requests = await _db.RemediationRequests
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

        return Ok(requests);
    }

    [HttpGet("requests/{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var request = await _db.RemediationRequests.FindAsync(new object[] { id }, ct);
        if (request == null)
        {
            return NotFound();
        }

        return Ok(request);
    }
}
