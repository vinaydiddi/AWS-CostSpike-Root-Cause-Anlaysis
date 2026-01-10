namespace AwsCostRootCause.Api.Domain;

/// <summary>
/// Represents a historical data point for cost trending and anomaly detection
/// </summary>
public class CostTrendPoint
{
    public DateOnly Date { get; set; }
    public string Service { get; set; } = string.Empty;
    public string AccountId { get; set; } = string.Empty;
    public decimal Cost { get; set; }
    public bool IsAnomaly { get; set; }
    public double? AnomalyScore { get; set; } // 0-1 scale, higher = more anomalous
}

/// <summary>
/// Cost trend analysis over multiple periods
/// </summary>
public class CostTrendAnalysis
{
    public string Service { get; set; } = string.Empty;
    public string AccountId { get; set; } = string.Empty;
    
    public List<CostTrendPoint> TrendPoints { get; set; } = new();
    
    public decimal AverageCost { get; set; }
    public decimal StandardDeviation { get; set; }
    public decimal CurrentCost { get; set; }
    
    public bool IsRecurringAnomaly { get; set; }
    public string? RecurrencePattern { get; set; } // e.g., "Weekly spike on Mondays", "Month-end pattern"
    
    public string TrendDirection { get; set; } = "Stable"; // "Increasing", "Decreasing", "Stable", "Volatile"
    public decimal TrendSlope { get; set; } // $/day change rate
}
