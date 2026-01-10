using AwsCostRootCause.Api.Domain;

namespace AwsCostRootCause.Api.Services.Interfaces;

public interface IEventsDataProvider
{
    Task<IReadOnlyList<CloudEvent>> GetEventsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
}
