namespace AwsCostRootCause.Api.Models;

public class ExplanationRequest
{
    public Domain.RootCause RootCause { get; set; } = new();
}
