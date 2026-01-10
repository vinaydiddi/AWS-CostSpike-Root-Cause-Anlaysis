using System.Text.Json;
using AwsCostRootCause.Api.Domain;
using AwsCostRootCause.Api.Services.Interfaces;
using Microsoft.Extensions.Configuration;

namespace AwsCostRootCause.Api.Services;

public class RootCauseAnalyzer : IRootCauseAnalyzer
{
    private readonly ICostDataProvider _costProvider;
    private readonly IConfiguration _config;
    private readonly IResourceCostProvider? _resourceProvider;
    private readonly ICostTrendAnalyzer? _trendAnalyzer;

    public RootCauseAnalyzer(
        ICostDataProvider costProvider, 
        IConfiguration config,
        IResourceCostProvider? resourceProvider = null,
        ICostTrendAnalyzer? trendAnalyzer = null)
    {
        _costProvider = costProvider;
        _config = config;
        _resourceProvider = resourceProvider;
        _trendAnalyzer = trendAnalyzer;
    }

    public async Task<IReadOnlyList<CostSpike>> DetectSpikesAsync(
        DateOnly baselineFrom, DateOnly baselineTo,
        DateOnly currentFrom, DateOnly currentTo,
        CancellationToken ct = default)
    {
        // Replace DateOnly.Min(baselineFrom, currentFrom) with the correct logic
        var minDate = baselineFrom < currentFrom ? baselineFrom : currentFrom;
        var maxDate = baselineTo > currentTo ? baselineTo : currentTo;

        var allCost = await _costProvider.GetCostDataAsync(
            minDate,
            maxDate,
            ct);

        var baseline = allCost
            .Where(c => c.Date >= baselineFrom && c.Date <= baselineTo)
            .GroupBy(c => new { c.AccountId, c.Service })
            .ToDictionary(g => (g.Key.AccountId, g.Key.Service), g => g.Sum(x => x.CostAmount));

        var current = allCost
            .Where(c => c.Date >= currentFrom && c.Date <= currentTo)
            .GroupBy(c => new { c.AccountId, c.Service })
            .ToDictionary(g => (g.Key.AccountId, g.Key.Service), g => g.Sum(x => x.CostAmount));

        var pctThreshold = _config.GetValue<decimal>("Analysis:SpikePercentThreshold", 0.3m);
        var minAmount = _config.GetValue<decimal>("Analysis:MinSpikeAmount", 50m);

        var spikes = new List<CostSpike>();

        foreach (var kvp in current)
        {
            var key = kvp.Key;
            var currentCost = kvp.Value;
            baseline.TryGetValue(key, out var baseCost);

            var delta = currentCost - baseCost;
            var pct = baseCost == 0 ? 0 : delta / baseCost;

            if (delta >= minAmount && pct >= pctThreshold)
            {
                spikes.Add(new CostSpike
                {
                    AccountId = key.AccountId,
                    Service = key.Service,
                    StartDate = currentFrom,
                    EndDate = currentTo,
                    BaselineCost = baseCost,
                    CurrentCost = currentCost
                });
            }
        }

        return spikes;
    }

    public async Task<RootCause> BuildRootCauseAsync(CostSpike spike, IReadOnlyList<CloudEvent> events, DateOnly baselineFrom, DateOnly baselineTo, CancellationToken ct = default)
    {
        // Match events using normalized service names
        var relevantEvents = events
            .Where(e => e.AccountId == spike.AccountId && 
                       AwsServiceMapper.ServicesMatch(e.Service, spike.Service))
            .OrderBy(e => e.Timestamp)
            .ToList();

        string? causeType = null;
        string? ownerTeam = null;
        string? feature = null;

        // Analyze event patterns for root cause
        if (relevantEvents.Any())
        {
            // Check for deployments first (most common cause)
            var deployments = relevantEvents.Where(e => e.Type == CloudEventType.Deployment).ToList();
            if (deployments.Any())
            {
                causeType = "Deployment";
            }
            // Check for scaling events
            else if (relevantEvents.Any(e => e.Type == CloudEventType.ScalingEvent))
            {
                causeType = "Scaling/Capacity Change";
            }
            // Check for logging/debugging config changes
            else if (relevantEvents.Any(e => e.Type == CloudEventType.ConfigChange &&
                                            (e.Description.Contains("DEBUG", StringComparison.OrdinalIgnoreCase) ||
                                             e.Description.Contains("Logging", StringComparison.OrdinalIgnoreCase) ||
                                             e.Description.Contains("LogGroup", StringComparison.OrdinalIgnoreCase))))
            {
                causeType = "Logging/Monitoring Change";
            }
            // Check for storage/retention changes
            else if (relevantEvents.Any(e => e.Description.Contains("Retention", StringComparison.OrdinalIgnoreCase) ||
                                            e.Description.Contains("Storage", StringComparison.OrdinalIgnoreCase) ||
                                            e.Description.Contains("Lifecycle", StringComparison.OrdinalIgnoreCase)))
            {
                causeType = "Storage/Retention Policy Change";
            }
            // Generic config change
            else if (relevantEvents.Any(e => e.Type == CloudEventType.ConfigChange))
            {
                causeType = "Configuration Change";
            }

            // Extract team and feature from events
            ownerTeam = relevantEvents.Select(e => e.Team).FirstOrDefault(t => !string.IsNullOrEmpty(t));
            feature = relevantEvents.Select(e => e.Feature).FirstOrDefault(f => !string.IsNullOrEmpty(f));
        }
        else
        {
            // No matching events - infer based on service and cost pattern
            causeType = InferCauseFromServiceAndPattern(spike);
        }

        var evidenceJson = JsonSerializer.Serialize(relevantEvents.Select(e => new
        {
            e.Timestamp,
            e.Type,
            e.Description,
            e.PerformedBy,
            e.Team,
            e.Feature,
            e.ResourceId
        }));

        var rc = new RootCause
        {
            CreatedAt = DateTimeOffset.UtcNow,
            StartDate = spike.StartDate,
            EndDate = spike.EndDate,
            AccountId = spike.AccountId,
            Service = spike.Service,
            BaselineCost = spike.BaselineCost,
            CurrentCost = spike.CurrentCost,
            Delta = spike.Delta,
            PercentChange = spike.PercentChange,
            LikelyCauseType = causeType,
            LikelyOwnerTeam = ownerTeam,
            LikelyFeature = feature,
            EvidenceJson = evidenceJson,
            AiSummary = string.Empty,
            AiRecommendations = string.Empty
        };

        // Enhance with resource-level attribution if available
        if (_resourceProvider != null)
        {
            try
            {
                var topContributors = await _resourceProvider.GetTopContributorsAsync(
                    baselineFrom, baselineTo,
                    spike.StartDate, spike.EndDate,
                    spike.Service,
                    spike.AccountId,
                    topN: 1,
                    ct);

                if (topContributors.Any())
                {
                    var top = topContributors.First();
                    rc.TopContributorResourceId = top.ResourceId;
                    rc.TopContributorResourceType = top.ResourceType;
                    rc.TopContributorCostDelta = top.CostDelta;
                }

                // Get total affected resources count
                var allDetails = await _resourceProvider.GetResourceCostDetailsAsync(
                    baselineFrom, baselineTo,
                    spike.StartDate, spike.EndDate,
                    spike.Service,
                    spike.AccountId,
                    ct);

                rc.TotalAffectedResources = allDetails.Count;

                // Calculate usage metrics if available
                if (topContributors.Any() && topContributors.First().BaselineUsage.HasValue)
                {
                    var top = topContributors.First();
                    rc.BaselineUsageQuantity = top.BaselineUsage;
                    rc.CurrentUsageQuantity = top.CurrentUsage;
                    rc.UsageUnit = top.UsageUnit;

                    // Determine if usage-driven
                    if (rc.BaselineUsageQuantity > 0 && rc.CurrentUsageQuantity > 0)
                    {
                        var usageIncrease = (rc.CurrentUsageQuantity.Value - rc.BaselineUsageQuantity.Value) / rc.BaselineUsageQuantity.Value;
                        var costIncreasePercent = (double)spike.PercentChange;
                        rc.IsUsageDriven = usageIncrease >= costIncreasePercent * 0.7;
                    }
                }
            }
            catch (Exception)
            {
                // Gracefully degrade if resource attribution fails
                // Leave fields as default values
            }
        }

        // Check for recurring anomalies if trend analyzer available
        if (_trendAnalyzer != null)
        {
            try
            {
                rc.IsRecurringAnomaly = await _trendAnalyzer.IsRecurringAnomalyAsync(
                    spike.Service,
                    spike.AccountId,
                    spike.EndDate,
                    ct);

                if (rc.IsRecurringAnomaly)
                {
                    var trends = await _trendAnalyzer.AnalyzeTrendsAsync(
                        spike.EndDate.AddDays(-84), // 12 weeks back
                        periodsCount: 12,
                        periodDays: 7,
                        service: spike.Service,
                        accountId: spike.AccountId,
                        ct: ct);

                    var serviceTrend = trends.FirstOrDefault(t => t.Service == spike.Service && t.AccountId == spike.AccountId);
                    if (serviceTrend != null && !string.IsNullOrEmpty(serviceTrend.RecurrencePattern))
                    {
                        rc.TrendPattern = serviceTrend.RecurrencePattern;
                    }
                }
            }
            catch (Exception)
            {
                // Gracefully degrade if trend analysis fails
            }
        }

        return rc;
    }

    private static string? InferCauseFromServiceAndPattern(CostSpike spike)
    {
        var service = AwsServiceMapper.NormalizeCurService(spike.Service);
        var percentIncrease = spike.PercentChange * 100;
        var isLargeIncrease = percentIncrease > 100;
        var isModerateIncrease = percentIncrease > 50;

        // Service-specific inference with detailed patterns
        return service switch
        {
            // Compute Services
            "Lambda" when isLargeIncrease => "Possible: Significant increase in invocations, cold starts, or timeout/memory changes",
            "Lambda" when isModerateIncrease => "Possible: Increased function duration or memory allocation",
            "Lambda" => "Possible: More invocations or configuration optimization needed",
            
            "EC2" when isLargeIncrease => "Possible: New instances launched or instance type upsize",
            "EC2" when isModerateIncrease => "Possible: Increased instance hours or reserved capacity expiration",
            "EC2" => "Possible: Instance configuration change or utilization increase",
            
            "ECS" or "EKS" when isLargeIncrease => "Possible: Task/Pod scaling, new services deployed, or increased container count",
            "ECS" or "EKS" when isModerateIncrease => "Possible: Container configuration changes or increased CPU/memory allocation",
            "ECS" or "EKS" => "Possible: Service scaling or resource allocation changes",
            
            "Elastic Beanstalk" => "Possible: Environment scaling or instance type changes",
            "Batch" => "Possible: Increased job submissions or compute environment changes",
            
            // Storage Services
            "S3" when isLargeIncrease => "Possible: Significant storage growth, increased request volume, or cross-region replication",
            "S3" when isModerateIncrease => "Possible: Storage class changes, lifecycle policy modifications, or API request spikes",
            "S3" => "Possible: Storage growth, request volume increase, or data transfer costs",
            
            "EBS" when isLargeIncrease => "Possible: New volumes created, volume size increase, or IOPS provisioning",
            "EBS" => "Possible: Volume modifications or snapshot storage growth",
            
            "EFS" or "FSx" => "Possible: File system size growth or throughput mode changes",
            "Backup" => "Possible: Backup policy changes or increased backup frequency/retention",
            
            // Database Services
            "RDS" when isLargeIncrease => "Possible: Instance resize, Multi-AZ enabled, or read replica creation",
            "RDS" when isModerateIncrease => "Possible: IOPS increase, storage growth, or backup retention changes",
            "RDS" => "Possible: Database configuration changes or increased usage",
            
            "DynamoDB" when isLargeIncrease => "Possible: On-demand capacity spike, GSI/LSI additions, or global table replication",
            "DynamoDB" when isModerateIncrease => "Possible: Increased read/write capacity units or storage growth",
            "DynamoDB" => "Possible: Throughput changes or data access pattern shifts",
            
            "ElastiCache" => "Possible: Node type upgrade, cluster size increase, or replication changes",
            "Redshift" => "Possible: Cluster resize, concurrency scaling, or Spectrum query volume",
            "DocumentDB" or "Neptune" => "Possible: Instance changes or increased query load",
            
            // Networking Services
            "ELB" => "Possible: Increased traffic, new load balancers, or additional target groups",
            "CloudFront" when isLargeIncrease => "Possible: Significant traffic spike or new distributions",
            "CloudFront" => "Possible: Increased data transfer or request volume",
            "API Gateway" when isLargeIncrease => "Possible: API traffic surge or WebSocket connections spike",
            "API Gateway" => "Possible: Increased API calls or caching changes",
            
            "Data Transfer" when isLargeIncrease => "Possible: Major inter-region/internet traffic increase",
            "Data Transfer" => "Possible: Increased cross-AZ, cross-region, or internet egress traffic",
            "VPC" => "Possible: NAT Gateway usage, VPN connections, or VPC endpoints changes",
            "Direct Connect" => "Possible: Bandwidth increase or additional connections",
            "Route 53" => "Possible: Increased DNS query volume or health check additions",
            
            // Analytics & Big Data
            "Athena" => "Possible: Increased query volume or data scanned per query",
            "Glue" when isLargeIncrease => "Possible: More ETL jobs, increased DPU hours, or data catalog growth",
            "Glue" => "Possible: Job frequency increase or crawler activity",
            "EMR" => "Possible: Cluster size increase, longer running jobs, or spot instance fallback",
            "Kinesis" => "Possible: Shard count increase or data retention period extension",
            "OpenSearch" => "Possible: Cluster size increase or instance type upgrade",
            "QuickSight" => "Possible: More users, dashboards, or SPICE capacity increase",
            "MSK" => "Possible: Broker count increase or storage expansion",
            
            // ML & AI Services
            "SageMaker" when isLargeIncrease => "Possible: Training job spike, endpoint scaling, or notebook instance hours",
            "SageMaker" => "Possible: Model training/inference changes or notebook usage increase",
            "Bedrock" => "Possible: Increased model invocations or larger request volumes",
            "Rekognition" or "Textract" or "Comprehend" => "Possible: API call volume increase",
            "Transcribe" or "Translate" or "Polly" => "Possible: Processing volume increase",
            
            // Monitoring & Observability
            "CloudWatch" when isLargeIncrease => "Possible: Log retention increase, custom metrics explosion, or dashboard API calls",
            "CloudWatch" when isModerateIncrease => "Possible: Increased log ingestion or metric publishing",
            "CloudWatch" => "Possible: Logging level changes or metrics volume increase",
            "X-Ray" => "Possible: Tracing sample rate increase or service growth",
            "CloudTrail" => "Possible: Data events enabled or management events volume increase",
            
            // Messaging & Integration
            "SQS" => "Possible: Message volume spike or longer message retention",
            "SNS" => "Possible: Notification volume increase or topic/subscription growth",
            "EventBridge" => "Possible: Event volume increase or new event buses/rules",
            "Step Functions" => "Possible: Workflow executions increase or state transition volume",
            
            // Security Services
            "GuardDuty" => "Possible: Data sources enabled or threat detection volume increase",
            "WAF" when isLargeIncrease => "Possible: Web ACL rule additions or request volume spike",
            "WAF" => "Possible: Bot control enabled or managed rule groups added",
            "Macie" => "Possible: Data discovery jobs or classification scope increase",
            "KMS" => "Possible: Encryption operations increase or key rotation frequency",
            
            // DevOps Services
            "CodeBuild" => "Possible: Build frequency increase or compute type upgrade",
            "CodePipeline" => "Possible: Pipeline executions increase or artifact storage growth",
            
            // Container Services
            "ECR" => "Possible: Image storage growth or data transfer increase",
            
            // Fallback
            _ when isLargeIncrease => $"Possible: Significant usage increase detected - Manual review recommended for {service}",
            _ when isModerateIncrease => $"Possible: Moderate usage increase - Review {service} configuration",
            _ => "No CloudTrail events found - Manual review and optimization assessment recommended"
        };
    }
}
