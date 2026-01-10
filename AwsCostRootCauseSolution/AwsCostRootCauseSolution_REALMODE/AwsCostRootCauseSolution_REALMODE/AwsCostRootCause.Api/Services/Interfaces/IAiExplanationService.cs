using AwsCostRootCause.Api.Domain;

namespace AwsCostRootCause.Api.Services.Interfaces;

public interface IAiExplanationService
{
    Task<(string summary, string recommendations)> GenerateExplanationAsync(RootCause rootCause, CancellationToken ct = default);
}
