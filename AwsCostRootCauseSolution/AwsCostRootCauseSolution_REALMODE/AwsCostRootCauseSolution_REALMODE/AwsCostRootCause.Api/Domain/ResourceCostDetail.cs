namespace AwsCostRootCause.Api.Domain;

/// <summary>
/// Detailed cost information for individual AWS resources
/// Enables drill-down from service-level to resource-level attribution
/// </summary>
public class ResourceCostDetail
{
    public string ResourceId { get; set; } = string.Empty;
    public string ResourceType { get; set; } = string.Empty; // e.g., "Instance", "Bucket", "Function"
    public string Service { get; set; } = string.Empty;
    public string AccountId { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    
    public decimal BaselineCost { get; set; }
    public decimal CurrentCost { get; set; }
    public decimal CostDelta { get; set; }
    public decimal PercentChange { get; set; }
    
    // Usage metrics
    public double? BaselineUsage { get; set; }
    public double? CurrentUsage { get; set; }
    public string? UsageUnit { get; set; } // e.g., "Hours", "GB", "Requests"
    
    // Tags for attribution
    public Dictionary<string, string>? Tags { get; set; }
    
    // Derived attribution
    public string? Team { get; set; }
    public string? Feature { get; set; }
    public string? Owner { get; set; }
    public string? Environment { get; set; }
}
