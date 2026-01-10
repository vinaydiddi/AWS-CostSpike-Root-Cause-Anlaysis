namespace AwsCostExplanationLambda.Models;

public class ExplanationRequest
{
    public RootCause RootCause { get; set; } = new();
}
