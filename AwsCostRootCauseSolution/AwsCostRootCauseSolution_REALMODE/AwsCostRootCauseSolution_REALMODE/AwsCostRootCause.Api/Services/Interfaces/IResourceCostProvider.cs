using AwsCostRootCause.Api.Domain;

namespace AwsCostRootCause.Api.Services.Interfaces;

/// <summary>
/// Provides resource-level cost data with drill-down capabilities
/// </summary>
public interface IResourceCostProvider
{
    /// <summary>
    /// Get detailed cost breakdown by individual resources
    /// </summary>
    Task<IReadOnlyList<ResourceCostDetail>> GetResourceCostDetailsAsync(
        DateOnly baselineFrom, DateOnly baselineTo,
        DateOnly currentFrom, DateOnly currentTo,
        string? service = null,
        string? accountId = null,
        CancellationToken ct = default);
    
    /// <summary>
    /// Get top cost contributors within a service
    /// </summary>
    Task<IReadOnlyList<ResourceCostDetail>> GetTopContributorsAsync(
        DateOnly baselineFrom, DateOnly baselineTo,
        DateOnly currentFrom, DateOnly currentTo,
        string service,
        string? accountId = null,
        int topN = 10,
        CancellationToken ct = default);
}

/// <summary>
/// Provides cost trend analysis and anomaly detection
/// </summary>
public interface ICostTrendAnalyzer
{
    /// <summary>
    /// Analyze cost trends over multiple periods to detect patterns
    /// </summary>
    Task<IReadOnlyList<CostTrendAnalysis>> AnalyzeTrendsAsync(
        DateOnly startDate,
        int periodsCount = 12, // e.g., 12 weeks
        int periodDays = 7,     // e.g., weekly
        string? service = null,
        string? accountId = null,
        CancellationToken ct = default);
    
    /// <summary>
    /// Detect if current spike is part of a recurring pattern
    /// </summary>
    Task<bool> IsRecurringAnomalyAsync(
        string service,
        string accountId,
        DateOnly spikeDate,
        CancellationToken ct = default);
}
