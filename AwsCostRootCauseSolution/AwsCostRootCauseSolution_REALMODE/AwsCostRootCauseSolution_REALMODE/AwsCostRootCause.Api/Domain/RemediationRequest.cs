namespace AwsCostRootCause.Api.Domain;

public class RemediationRequest
{
    public int Id { get; set; }
    public int RootCauseId { get; set; }
    public string RequestedBy { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string Status { get; set; } = "PendingApproval";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
}
