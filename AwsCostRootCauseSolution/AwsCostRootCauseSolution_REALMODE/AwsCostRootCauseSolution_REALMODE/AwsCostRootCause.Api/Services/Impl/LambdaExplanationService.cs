using System.Text;
using System.Text.Json;
using AwsCostRootCause.Api.Domain;
using AwsCostRootCause.Api.Models;
using AwsCostRootCause.Api.Services.Interfaces;

namespace AwsCostRootCause.Api.Services;

/// <summary>
/// Lambda-based explanation service that calls AWS Lambda via API Gateway for AI-generated explanations
/// Uses Amazon Nova Lite model through Lambda function to analyze cost spikes and provide recommendations
/// </summary>
public class LambdaExplanationService : IAiExplanationService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<LambdaExplanationService>? _logger;
    private readonly string _apiEndpoint;

    public LambdaExplanationService(
        HttpClient httpClient,
        IConfiguration config,
        ILogger<LambdaExplanationService>? logger = null)
    {
        _httpClient = httpClient;
        _logger = logger;
        _apiEndpoint = config["LambdaService:ApiEndpoint"] ?? throw new ArgumentException("LambdaService:ApiEndpoint configuration is required");
        
        _logger?.LogInformation("Lambda explanation service initialized with endpoint: {ApiEndpoint}", _apiEndpoint);
    }

    public async Task<(string summary, string recommendations)> GenerateExplanationAsync(
        Domain.RootCause rootCause, 
        CancellationToken ct = default)
    {
        try
        {
            _logger?.LogInformation("Calling Lambda API for cost explanation at {Endpoint}", _apiEndpoint);

            var requestBody = new
            {
                rootCause = new
                {
                    Service = rootCause.Service,
                    AccountId = rootCause.AccountId,
                    StartDate = rootCause.StartDate.ToString("yyyy-MM-dd"),
                    EndDate = rootCause.EndDate.ToString("yyyy-MM-dd"),
                    BaselineCost = rootCause.BaselineCost,
                    CurrentCost = rootCause.CurrentCost,
                    Delta = rootCause.Delta,
                    PercentChange = rootCause.PercentChange,
                    LikelyCauseType = rootCause.LikelyCauseType,
                    LikelyOwnerTeam = rootCause.LikelyOwnerTeam,
                    LikelyFeature = rootCause.LikelyFeature,
                    EvidenceJson = rootCause.EvidenceJson
                }
            };

            var jsonContent = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(_apiEndpoint, content, ct);
            var responseBody = await response.Content.ReadAsStringAsync(ct);
            
            _logger?.LogDebug("Lambda API response: {Response}", responseBody);

            if (!response.IsSuccessStatusCode)
            {
                _logger?.LogError("Lambda API returned error status: {StatusCode}", response.StatusCode);
                return GetFallbackResponse(rootCause);
            }

            var (summary, recommendations) = ParseLambdaResponse(responseBody);

            _logger?.LogInformation("Successfully received explanation from Lambda API");

            return (summary, recommendations);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error calling Lambda API: {Message}", ex.Message);
            
            // Return fallback response
            return GetFallbackResponse(rootCause);
        }
    }

    private (string summary, string recommendations) ParseLambdaResponse(string responseBody)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            var root = doc.RootElement;
            
            // Lambda response format: { "Success": true, "Summary": "...", "Recommendations": "...", "Error": null }
            if (root.TryGetProperty("Success", out var success) && success.GetBoolean())
            {
                var summary = root.TryGetProperty("Summary", out var s) ? s.GetString() ?? "" : "";
                var recommendations = root.TryGetProperty("Recommendations", out var r) ? r.GetString() ?? "" : "";
                
                if (!string.IsNullOrWhiteSpace(summary))
                {
                    return (summary, recommendations);
                }
            }
            else if (root.TryGetProperty("Error", out var error))
            {
                var errorMessage = error.GetString();
                _logger?.LogError("Lambda API returned error: {Error}", errorMessage);
            }
            
            throw new InvalidOperationException("Could not parse Lambda response");
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error parsing Lambda response: {Response}", responseBody);
            throw;
        }
    }

    private (string summary, string recommendations) GetFallbackResponse(Domain.RootCause rootCause)
    {
        var summary = $"AWS {rootCause.Service} experienced a {rootCause.PercentChange:F1}% cost increase " +
                     $"(${rootCause.Delta:F2}), rising from ${rootCause.BaselineCost:F2} to ${rootCause.CurrentCost:F2}. " +
                     $"Analysis indicates the cause is related to: {rootCause.LikelyCauseType ?? "unknown factors"}.";

        var recommendations = 
            "1. Review recent infrastructure changes and deployments in the affected service.\n" +
            "2. Analyze resource utilization patterns to identify opportunities for rightsizing.\n" +
            "3. Implement cost allocation tags for better cost tracking and accountability.\n" +
            "4. Set up AWS Budgets alerts to catch future cost anomalies early.\n" +
            "5. Consider Reserved Instances or Savings Plans if usage patterns are consistent.";

        return (summary, recommendations);
    }
}
