namespace AwsCostExplanationLambda.Models;

public class RootCause
{
    public string Service { get; set; } = "";
    public string AccountId { get; set; } = "";
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
    public decimal BaselineCost { get; set; }
    public decimal CurrentCost { get; set; }
    public decimal Delta { get; set; }
    public decimal PercentChange { get; set; }
    public string LikelyCauseType { get; set; } = "";
    public string LikelyOwnerTeam { get; set; } = "";
    public string LikelyFeature { get; set; } = "";
    public string? EvidenceJson { get; set; }
}
