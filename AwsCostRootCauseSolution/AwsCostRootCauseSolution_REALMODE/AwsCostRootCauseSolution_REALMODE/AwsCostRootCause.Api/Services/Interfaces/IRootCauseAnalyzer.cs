using AwsCostRootCause.Api.Domain;

namespace AwsCostRootCause.Api.Services.Interfaces;

public interface IRootCauseAnalyzer
{
    Task<IReadOnlyList<CostSpike>> DetectSpikesAsync(DateOnly baselineFrom, DateOnly baselineTo,
        DateOnly currentFrom, DateOnly currentTo, CancellationToken ct = default);

    Task<RootCause> BuildRootCauseAsync(CostSpike spike, IReadOnlyList<CloudEvent> events, DateOnly baselineFrom, DateOnly baselineTo, CancellationToken ct = default);
}
