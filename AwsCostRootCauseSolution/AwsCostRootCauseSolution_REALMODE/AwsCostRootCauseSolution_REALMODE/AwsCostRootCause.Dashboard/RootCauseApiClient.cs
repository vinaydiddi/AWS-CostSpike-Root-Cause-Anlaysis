using System.Net.Http.Json;
using System.Web;

public class RootCauseApiClient
{
    private readonly HttpClient _http;

    public RootCauseApiClient(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("RootCauseApi");
    }

    public record RootCauseDto(
        int Id,
        string AccountId,
        string Service,
        decimal BaselineCost,
        decimal CurrentCost,
        decimal Delta,
        decimal PercentChange,
        string? LikelyCauseType,
        string? LikelyOwnerTeam,
        string? LikelyFeature,
        string AiSummary,
        string AiRecommendations,
        // Enhanced fields
        string? TopContributorResourceId,
        string? TopContributorResourceType,
        decimal TopContributorCostDelta,
        int TotalAffectedResources,
        double? BaselineUsageQuantity,
        double? CurrentUsageQuantity,
        string? UsageUnit,
        bool IsUsageDriven,
        bool IsRecurringAnomaly,
        string? TrendPattern);

    public async Task<List<RootCauseDto>> GetRootCausesAsync(
        DateOnly from,
        DateOnly to,
        string? accountId,
        string? team)
    {
        var query = HttpUtility.ParseQueryString(string.Empty);
        query["from"] = from.ToString("yyyy-MM-dd");
        query["to"] = to.ToString("yyyy-MM-dd");
        if (!string.IsNullOrWhiteSpace(accountId)) query["accountId"] = accountId;
        if (!string.IsNullOrWhiteSpace(team)) query["team"] = team;

        var url = $"api/analysis/search?{query}";
        var data = await _http.GetFromJsonAsync<List<RootCauseDto>>(url);
        return data ?? new();
    }

    public async Task<RootCauseDto?> GetByIdAsync(int id)
    {
        return await _http.GetFromJsonAsync<RootCauseDto>($"api/analysis/{id}");
    }
}
