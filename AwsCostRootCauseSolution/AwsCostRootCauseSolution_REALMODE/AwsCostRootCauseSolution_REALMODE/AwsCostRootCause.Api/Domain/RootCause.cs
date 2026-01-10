namespace AwsCostRootCause.Api.Domain;

public class RootCause
{
    public int Id { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    public string AccountId { get; set; } = string.Empty;
    public string Service { get; set; } = string.Empty;

    public decimal BaselineCost { get; set; }
    public decimal CurrentCost { get; set; }
    public decimal Delta { get; set; }
    public decimal PercentChange { get; set; }

    public string? LikelyCauseType { get; set; }
    public string? LikelyOwnerTeam { get; set; }
    public string? LikelyFeature { get; set; }

    public string EvidenceJson { get; set; } = "{}";
    public string AiSummary { get; set; } = string.Empty;
    public string AiRecommendations { get; set; } = string.Empty;
    
    // Enhanced resource-level attribution
    public string? TopContributorResourceId { get; set; }
    public string? TopContributorResourceType { get; set; }
    public decimal TopContributorCostDelta { get; set; }
    
    public int TotalAffectedResources { get; set; }
    
    // Usage analysis
    public double? BaselineUsageQuantity { get; set; }
    public double? CurrentUsageQuantity { get; set; }
    public string? UsageUnit { get; set; }
    public bool IsUsageDriven { get; set; } // true if usage increased, false if rate increased
    
    // Trend context
    public bool IsRecurringAnomaly { get; set; }
    public string? TrendPattern { get; set; }
}
