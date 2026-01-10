using Amazon.CloudTrail;
using Amazon.CloudTrail.Model;
using AwsCostRootCause.Api.Domain;
using AwsCostRootCause.Api.Services.Interfaces;

namespace AwsCostRootCause.Api.Services;

public class CloudTrailEventsProvider : IEventsDataProvider
{
    private readonly IAmazonCloudTrail _cloudTrail;
    private readonly ITeamFeatureMapper? _teamFeatureMapper;

    public CloudTrailEventsProvider(IAmazonCloudTrail cloudTrail, ITeamFeatureMapper? teamFeatureMapper = null)
    {
        _cloudTrail = cloudTrail;
        _teamFeatureMapper = teamFeatureMapper;
    }

    public async Task<IReadOnlyList<CloudEvent>> GetEventsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default)
    {
        var results = new List<CloudEvent>();
        string? nextToken = null;
        int pageCount = 0;

        do
        {
            var req = new LookupEventsRequest
            {
                StartTime = from.UtcDateTime,
                EndTime = to.UtcDateTime,
                NextToken = nextToken
            };

            try
            {
                var resp = await _cloudTrail.LookupEventsAsync(req, ct);
                nextToken = resp.NextToken;
                pageCount++;

                foreach (var ev in resp.Events)
                {
                    var eventName = ev.EventName ?? string.Empty;
                    var eventSource = ev.EventSource ?? string.Empty;
                    var username = ev.Username ?? "unknown";
                    var accountId = ev.CloudTrailEvent?.Contains("recipientAccountId") == true
                        ? ExtractAccountId(ev.CloudTrailEvent)
                        : "unknown";

                    // Normalize service name for consistent matching
                    string service = AwsServiceMapper.NormalizeCloudTrailService(eventSource);
                    CloudEventType type = DetermineEventType(eventSource, eventName);

                    var resourceId = ev.Resources.FirstOrDefault()?.ResourceName ?? "unknown";

                    var cloudEvent = new CloudEvent
                    {
                        Timestamp = ev.EventTime != default(DateTime)
                            ? new DateTimeOffset((DateTime)ev.EventTime, TimeSpan.Zero)
                            : DateTimeOffset.UtcNow,
                        AccountId = accountId,
                        Service = service,
                        Type = type,
                        ResourceId = resourceId,
                        PerformedBy = username,
                        Team = null,
                        Feature = null,
                        Description = $"{eventSource}:{eventName}"
                    };

                    // Enrich with team/feature if mapper is available
                    _teamFeatureMapper?.EnrichEvent(cloudEvent);

                    results.Add(cloudEvent);
                }

                // Small delay to avoid CloudTrail throttling
                await Task.Delay(500, ct);

                // Safety: limit pages to avoid long loops when rate limited
                if (pageCount >= 5)
                {
                    break;
                }
            }
            catch (AmazonCloudTrailException ex) when (ex.Message.Contains("Rate exceeded", StringComparison.OrdinalIgnoreCase))
            {
                // Fail soft: return whatever we have so far
                break;
            }
        } while (!string.IsNullOrEmpty(nextToken));

        return results;
    }

    private static CloudEventType DetermineEventType(string eventSource, string eventName)
    {
        var lowerEventName = eventName.ToLowerInvariant();
        var lowerSource = eventSource.ToLowerInvariant();

        // Deployment indicators - comprehensive list
        if (lowerEventName.Contains("create") || lowerEventName.Contains("update") ||
            lowerEventName.Contains("deploy") || lowerEventName.Contains("publish") ||
            lowerEventName.Contains("putfunction") || lowerEventName.Contains("updatefunction") ||
            lowerEventName.Contains("createstack") || lowerEventName.Contains("updatestack") ||
            lowerEventName.Contains("putimage") || lowerEventName.Contains("uploaddocument") ||
            lowerEventName.Contains("registerimage") || lowerEventName.Contains("createdeployment"))
        {
            return CloudEventType.Deployment;
        }

        // Scaling indicators - comprehensive patterns
        if (lowerEventName.Contains("runinstances") || lowerEventName.Contains("startinstances") ||
            lowerEventName.Contains("modifyinstance") || lowerEventName.Contains("autoscaling") ||
            lowerEventName.Contains("scale") || lowerEventName.Contains("resize") ||
            lowerEventName.Contains("setdesiredcount") || lowerEventName.Contains("updateservice") ||
            lowerEventName.Contains("modifycapacity") || lowerEventName.Contains("updatetable") ||
            lowerEventName.Contains("modifydbinstance") || lowerEventName.Contains("modifycluster") ||
            lowerEventName.Contains("updatenodegroupconfig") || lowerEventName.Contains("createcapacityprovider") ||
            lowerEventName.Contains("putscalingpolicy") || lowerEventName.Contains("increasereplicacount"))
        {
            return CloudEventType.ScalingEvent;
        }

        // Config change is default
        return CloudEventType.ConfigChange;
    }

    private static string ExtractAccountId(string cloudTrailEventJson)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(cloudTrailEventJson);
            if (doc.RootElement.TryGetProperty("recipientAccountId", out var accountIdProp))
            {
                return accountIdProp.GetString() ?? "unknown";
            }
        }
        catch { }
        return "unknown";
    }
}
