namespace AwsCostRootCause.Api.Domain;

public class CostRecord
{
    public DateOnly Date { get; set; }
    public string AccountId { get; set; } = string.Empty;
    public string Service { get; set; } = string.Empty;
    public string Environment { get; set; } = "prod";
    public decimal CostAmount { get; set; }
    public Dictionary<string, string>? ResourceTags { get; set; }
}
