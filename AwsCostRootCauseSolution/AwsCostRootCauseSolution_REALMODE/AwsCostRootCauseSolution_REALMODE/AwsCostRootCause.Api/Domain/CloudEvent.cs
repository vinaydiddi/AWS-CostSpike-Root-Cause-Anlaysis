namespace AwsCostRootCause.Api.Domain;

public enum CloudEventType
{
    Deployment,
    ConfigChange,
    ScalingEvent,
    NetworkChange,
    SecurityEvent
}

public class CloudEvent
{
    public DateTimeOffset Timestamp { get; set; }
    public string AccountId { get; set; } = string.Empty;
    public string Service { get; set; } = string.Empty;
    public CloudEventType Type { get; set; }
    public string ResourceId { get; set; } = string.Empty;
    public string PerformedBy { get; set; } = string.Empty;
    public string? Team { get; set; }
    public string? Feature { get; set; }
    public string Description { get; set; } = string.Empty;
    public Dictionary<string, string>? ResourceTags { get; set; }
}
