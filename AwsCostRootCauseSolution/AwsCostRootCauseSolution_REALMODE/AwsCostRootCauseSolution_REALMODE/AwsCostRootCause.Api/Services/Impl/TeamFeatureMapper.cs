using AwsCostRootCause.Api.Domain;
using AwsCostRootCause.Api.Services.Interfaces;

namespace AwsCostRootCause.Api.Services;

/// <summary>
/// Maps resources/accounts to teams and features using pattern matching
/// In production, this could integrate with a CMDB, AWS tags, or configuration service
/// </summary>
public class TeamFeatureMapper : ITeamFeatureMapper
{
    // Example mappings - should be externalized to configuration in production
    private static readonly Dictionary<string, (string Team, string? Feature)> AccountMappings = new()
    {
        // Example: { "123456789012", ("Platform Team", "Infrastructure") },
        // { "987654321098", ("Data Team", "Analytics Pipeline") }
    };

    private static readonly Dictionary<string, string> ResourcePatternToTeam = new(StringComparer.OrdinalIgnoreCase)
    {      
        { "security", "Security Team" },
        { "sre", "SRE Team" },
        { "ops", "Operations Team" }
    };

    private static readonly Dictionary<string, string> ResourcePatternToFeature = new(StringComparer.OrdinalIgnoreCase)
    {
        
        // Authentication & Security
        { "auth", "Authentication" },
        { "login", "Authentication" },
        { "identity", "Identity Management" },
        { "security", "Security" },      
        
        // General
        { "cdn", "Content Delivery" },
        { "export", "Export" },
        { "import", "Import" },
        { "user", "User Management" },
        { "profile", "User Profile" },
        { "account", "Account Management" },
        { "admin", "Admin Panel" }
    };

    public void EnrichEvent(CloudEvent cloudEvent)
    {
        if (cloudEvent == null)
            return;

        // Try account-based mapping first
        if (!string.IsNullOrEmpty(cloudEvent.AccountId) &&
            AccountMappings.TryGetValue(cloudEvent.AccountId, out var accountMapping))
        {
            cloudEvent.Team = accountMapping.Team;
            cloudEvent.Feature = accountMapping.Feature;
            return;
        }

        // Try AWS tags first (most accurate)
        if (cloudEvent.ResourceTags != null && cloudEvent.ResourceTags.Count > 0)
        {
            EnrichFromTags(cloudEvent, cloudEvent.ResourceTags);
        }

        // Try resource name pattern matching if tags didn't provide enough info
        if ((string.IsNullOrEmpty(cloudEvent.Team) || string.IsNullOrEmpty(cloudEvent.Feature)) && 
            !string.IsNullOrEmpty(cloudEvent.ResourceId))
        {
            EnrichFromResourceName(cloudEvent, cloudEvent.ResourceId);
        }

        // Try performer username pattern matching
        if (string.IsNullOrEmpty(cloudEvent.Team) && !string.IsNullOrEmpty(cloudEvent.PerformedBy))
        {
            EnrichFromUsername(cloudEvent, cloudEvent.PerformedBy);
        }
    }

    private void EnrichFromTags(CloudEvent cloudEvent, Dictionary<string, string> tags)
    {
        // Priority 1: Direct Owner tag
        if (tags.TryGetValue("Owner", out var owner) && !string.IsNullOrEmpty(owner))
        {
            cloudEvent.Team = owner.EndsWith("Team", StringComparison.OrdinalIgnoreCase) ? owner : $"{owner} Team";
        }

        // Priority 2: ApplicationOwner or InfrastructureOwner
        if (string.IsNullOrEmpty(cloudEvent.Team))
        {
            if (tags.TryGetValue("ApplicationOwner", out var appOwner) && !string.IsNullOrEmpty(appOwner))
            {
                // Extract team name from email/path format (e.g., "Platform/CXone_Platform@nice.com")
                var teamName = appOwner.Split('/')[0].Split('@')[0].Trim();
                cloudEvent.Team = teamName.EndsWith("Team", StringComparison.OrdinalIgnoreCase) ? teamName : $"{teamName} Team";
            }
            else if (tags.TryGetValue("InfrastructureOwner", out var infraOwner) && !string.IsNullOrEmpty(infraOwner))
            {
                var teamName = infraOwner.Split('/')[0].Split('@')[0].Trim();
                cloudEvent.Team = teamName.EndsWith("Team", StringComparison.OrdinalIgnoreCase) ? teamName : $"{teamName} Team";
            }
        }

        // Feature from Service tag
        if (tags.TryGetValue("Service", out var service) && !string.IsNullOrEmpty(service))
        {
            cloudEvent.Feature = service;
        }

        // Feature from Product tag if Service not available
        if (string.IsNullOrEmpty(cloudEvent.Feature) && tags.TryGetValue("Product", out var product) && !string.IsNullOrEmpty(product))
        {
            cloudEvent.Feature = product;
        }
    }

    private void EnrichFromResourceName(CloudEvent cloudEvent, string resourceName)
    {
        var lowerResource = resourceName.ToLowerInvariant();

        // Match team (only if not already set)
        if (string.IsNullOrEmpty(cloudEvent.Team))
        {
            foreach (var kvp in ResourcePatternToTeam)
            {
                if (lowerResource.Contains(kvp.Key))
                {
                    cloudEvent.Team = kvp.Value;
                    break;
                }
            }
        }

        // Match feature (only if not already set)
        if (string.IsNullOrEmpty(cloudEvent.Feature))
        {
            foreach (var kvp in ResourcePatternToFeature)
            {
                if (lowerResource.Contains(kvp.Key))
                {
                    cloudEvent.Feature = kvp.Value;
                    break;
                }
            }
        }
    }

    private void EnrichFromUsername(CloudEvent cloudEvent, string username)
    {
        // Extract team from username patterns like "john.doe@platform" or "platform-deployer"
        var lowerUsername = username.ToLowerInvariant();

        foreach (var kvp in ResourcePatternToTeam)
        {
            if (lowerUsername.Contains(kvp.Key))
            {
                cloudEvent.Team = kvp.Value;
                break;
            }
        }
    }
}
