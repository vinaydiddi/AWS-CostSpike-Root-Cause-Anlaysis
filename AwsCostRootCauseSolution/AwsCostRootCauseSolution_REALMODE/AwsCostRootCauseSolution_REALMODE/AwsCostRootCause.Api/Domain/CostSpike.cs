namespace AwsCostRootCause.Api.Domain;

public class CostSpike
{
    public string AccountId { get; set; } = string.Empty;
    public string Service { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal BaselineCost { get; set; }
    public decimal CurrentCost { get; set; }
    public decimal Delta => CurrentCost - BaselineCost;
    public decimal PercentChange => BaselineCost == 0 ? 0 : Delta / BaselineCost;
}
