using AwsCostRootCause.Api.Domain;

namespace AwsCostRootCause.Api.Services.Interfaces;

public interface ICostDataProvider
{
    Task<IReadOnlyList<CostRecord>> GetCostDataAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
}
