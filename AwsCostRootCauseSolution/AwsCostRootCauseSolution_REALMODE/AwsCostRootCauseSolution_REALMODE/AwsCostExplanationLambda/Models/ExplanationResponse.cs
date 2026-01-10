namespace AwsCostExplanationLambda.Models;

public class ExplanationResponse
{
    public string Summary { get; set; } = "";
    public string Recommendations { get; set; } = "";
    public bool Success { get; set; }
    public string? Error { get; set; }
}
