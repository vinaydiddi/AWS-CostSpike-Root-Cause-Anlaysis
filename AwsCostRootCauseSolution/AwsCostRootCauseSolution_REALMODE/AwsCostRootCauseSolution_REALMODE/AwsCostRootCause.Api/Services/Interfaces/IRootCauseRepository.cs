using AwsCostRootCause.Api.Domain;

namespace AwsCostRootCause.Api.Services.Interfaces;

public interface IRootCauseRepository
{
    Task SaveRootCauseAsync(RootCause rootCause, CancellationToken ct = default);
    Task<IReadOnlyList<RootCause>> GetLatestAsync(int count, CancellationToken ct = default);
    Task<RootCause?> GetByIdAsync(int id, CancellationToken ct = default);
    IQueryable<RootCause> Query();
}
