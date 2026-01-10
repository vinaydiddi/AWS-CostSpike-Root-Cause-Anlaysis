using AwsCostRootCause.Api.Domain;

namespace AwsCostRootCause.Api.Services.Interfaces;

public interface ITeamFeatureMapper
{
    /// <summary>
    /// Enriches CloudEvent with team and feature information based on resource/account patterns
    /// </summary>
    void EnrichEvent(CloudEvent cloudEvent);
}
