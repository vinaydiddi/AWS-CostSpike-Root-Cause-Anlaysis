using AwsCostRootCause.Api.Domain;
using AwsCostRootCause.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AwsCostRootCause.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AnalysisController : ControllerBase
{
    private readonly IRootCauseAnalyzer _analyzer;
    private readonly IEventsDataProvider _eventsProvider;
    private readonly IAiExplanationService _aiService;
    private readonly IRootCauseRepository _repo;
    private readonly ILogger<AnalysisController> _logger;

    public AnalysisController(
        IRootCauseAnalyzer analyzer,
        IEventsDataProvider eventsProvider,
        IAiExplanationService aiService,
        IRootCauseRepository repo,
        ILogger<AnalysisController> logger)
    {
        _analyzer = analyzer;
        _eventsProvider = eventsProvider;
        _aiService = aiService;
        _repo = repo;
        _logger = logger;
    }

    public record RunAnalysisRequest(DateOnly BaselineFrom, DateOnly BaselineTo, DateOnly CurrentFrom, DateOnly CurrentTo);

    [HttpPost("run")]
    public async Task<ActionResult<IReadOnlyList<RootCause>>> Run([FromBody] RunAnalysisRequest request, CancellationToken ct)
    {
        var spikes = await _analyzer.DetectSpikesAsync(request.BaselineFrom, request.BaselineTo,
            request.CurrentFrom, request.CurrentTo, ct);

        if (!spikes.Any())
            return Ok(Array.Empty<RootCause>());

        var fromEvents = request.BaselineFrom.ToDateTime(TimeOnly.MinValue);
        var toEvents = request.CurrentTo.ToDateTime(TimeOnly.MaxValue);

        var events = await _eventsProvider.GetEventsAsync(fromEvents, toEvents, ct);

        var results = new List<RootCause>();

        foreach (var spike in spikes)
        {
            var rc = await _analyzer.BuildRootCauseAsync(spike, events, request.BaselineFrom, request.BaselineTo, ct);
            var (summary, recs) = await _aiService.GenerateExplanationAsync(rc, ct);

            // Fallbacks when AI is unavailable or rate-limited
            if (string.IsNullOrWhiteSpace(summary))
            {
                summary = $"Detected a cost spike in {rc.Service} for account {rc.AccountId}. " +
                          $"Baseline ?{rc.BaselineCost:N0} ? Current ?{rc.CurrentCost:N0} (? ?{rc.Delta:N0}, {rc.PercentChange:P0}). " +
                          (rc.LikelyCauseType is not null ? $"Likely cause: {rc.LikelyCauseType}." : "Cause undetermined.");
            }
            if (string.IsNullOrWhiteSpace(recs))
            {
                recs = "1) Review recent deployments and config changes. 2) Rightsize resources or adjust autoscaling. 3) Validate logging/metrics levels to avoid excess costs.";
            }

            rc.AiSummary = summary;
            rc.AiRecommendations = recs;

            await _repo.SaveRootCauseAsync(rc, ct);
            results.Add(rc);
        }

        return Ok(results);
    }

    [HttpPost("run-quick")]
    public async Task<ActionResult<IReadOnlyList<RootCause>>> RunQuick(CancellationToken ct)
    {
        // Quick analysis: Compare last week vs this week
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var request = new RunAnalysisRequest(
            BaselineFrom: today.AddDays(-14),  // Two weeks ago
            BaselineTo: today.AddDays(-7),      // One week ago
            CurrentFrom: today.AddDays(-7),     // One week ago
            CurrentTo: today                    // Today
        );

        _logger.LogInformation("Running quick analysis: Baseline={BaselineFrom} to {BaselineTo}, Current={CurrentFrom} to {CurrentTo}",
            request.BaselineFrom, request.BaselineTo, request.CurrentFrom, request.CurrentTo);

        return await Run(request, ct);
    }

    [HttpGet("latest")]
    public async Task<ActionResult<IReadOnlyList<RootCause>>> Latest([FromQuery] int count = 20, CancellationToken ct = default)
    {
        var list = await _repo.GetLatestAsync(count, ct);
        return Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RootCause>> GetById(int id, CancellationToken ct)
    {
        var rc = await _repo.GetByIdAsync(id, ct);
        if (rc is null) return NotFound();
        return Ok(rc);
    }

    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<RootCause>>> Search(
        [FromQuery] DateOnly from,
        [FromQuery] DateOnly to,
        [FromQuery] string? accountId,
        [FromQuery] string? team,
        CancellationToken ct)
    {
        try
        {
            // Convert DateOnly range to DateTimeOffset range (UTC)
            var fromDateTime = DateTime.SpecifyKind(from.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var toDateTime = DateTime.SpecifyKind(to.ToDateTime(TimeOnly.MaxValue), DateTimeKind.Utc);
            var fromOffset = new DateTimeOffset(fromDateTime);
            var toOffset = new DateTimeOffset(toDateTime);

            // Build server-side query for non-date filters to limit returned rows
            var baseQuery = _repo.Query();

            if (!string.IsNullOrWhiteSpace(accountId))
                baseQuery = baseQuery.Where(r => r.AccountId == accountId);

            if (!string.IsNullOrWhiteSpace(team))
                baseQuery = baseQuery.Where(r => r.LikelyOwnerTeam == team);

            // Fetch candidates from the database without ordering (SQLite doesn't support DateTimeOffset in ORDER BY)
            var candidates = await baseQuery.ToListAsync(ct);

            // Apply date range filter and ordering on the client side
            var filtered = candidates
                .Where(r => r.CreatedAt >= fromOffset && r.CreatedAt <= toOffset)
                .OrderByDescending(r => r.CreatedAt)
                .ToList();

            return Ok(filtered);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Search failed for from={From} to={To} accountId={AccountId} team={Team}", from, to, accountId, team);
            return Problem(detail: ex.Message, statusCode: 500);
        }
    }
}
