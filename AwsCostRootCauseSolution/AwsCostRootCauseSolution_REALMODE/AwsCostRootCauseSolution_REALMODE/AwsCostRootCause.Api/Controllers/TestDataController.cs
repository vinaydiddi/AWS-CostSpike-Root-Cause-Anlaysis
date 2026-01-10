using AwsCostRootCause.Api.Data;
using AwsCostRootCause.Api.Domain;
using Microsoft.AspNetCore.Mvc;

namespace AwsCostRootCause.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TestDataController : ControllerBase
{
    private readonly AppDbContext _db;

    public TestDataController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Seeds the database with sample cost spike data for testing the dashboard
    /// DELETE /api/testdata - Call this endpoint to populate test data
    /// </summary>
    [HttpPost("seed")]
    public async Task<IActionResult> SeedTestData()
    {
        // Clear existing data
        _db.RootCauses.RemoveRange(_db.RootCauses);
        await _db.SaveChangesAsync();

        var testData = new List<RootCause>
        {
            // Spike 1: EC2 - Usage-driven, recurring anomaly
            new RootCause
            {
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-2),
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-7)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)),
                AccountId = "123456789012",
                Service = "EC2",
                BaselineCost = 15000.00m,
                CurrentCost = 28500.00m,
                Delta = 13500.00m,
                PercentChange = 0.90m,
                LikelyCauseType = "Auto-Scaling Event",
                LikelyOwnerTeam = "Platform Team",
                LikelyFeature = "API Gateway",
                TopContributorResourceId = "i-0a1b2c3d4e5f6g7h8",
                TopContributorResourceType = "EC2 Instance (m5.4xlarge)",
                TopContributorCostDelta = 8200.00m,
                TotalAffectedResources = 12,
                BaselineUsageQuantity = 720,
                CurrentUsageQuantity = 1368,
                UsageUnit = "Instance-Hours",
                IsUsageDriven = true,
                IsRecurringAnomaly = true,
                TrendPattern = "Weekly spike pattern detected (last 3 weeks)",
                AiSummary = "EC2 cost increased by 90% (₹13,500) due to auto-scaling triggered by increased API traffic. Analysis shows 12 new m5.4xlarge instances were launched and remained running. Instance hours increased from 720 to 1,368 hours. This appears to be a recurring pattern happening weekly, suggesting either scheduled jobs or predictable traffic spikes.",
                AiRecommendations = "1. Review auto-scaling policies - instances may not be scaling down properly after traffic subsides\n2. Implement scheduled scaling for predictable weekly patterns\n3. Consider using Spot Instances or Savings Plans for predictable workloads (potential 60% savings)\n4. Investigate if all scaled instances are necessary - right-size instance types\n5. Set up CloudWatch alarms for instance count thresholds",
                EvidenceJson = "{}"
            },

            // Spike 2: S3 - Usage-driven
            new RootCause
            {
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-3),
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow),
                AccountId = "123456789012",
                Service = "S3",
                BaselineCost = 8500.00m,
                CurrentCost = 21000.00m,
                Delta = 12500.00m,
                PercentChange = 1.47m,
                LikelyCauseType = "Storage Growth",
                LikelyOwnerTeam = "Storage Services Team",
                LikelyFeature = "Recording",
                TopContributorResourceId = "recordings-prod-us-east-1",
                TopContributorResourceType = "S3 Bucket",
                TopContributorCostDelta = 12500.00m,
                TotalAffectedResources = 1,
                BaselineUsageQuantity = 2500,
                CurrentUsageQuantity = 7350,
                UsageUnit = "GB-Storage",
                IsUsageDriven = true,
                IsRecurringAnomaly = false,
                TrendPattern = null,
                AiSummary = "S3 storage costs spiked 147% due to call recording data retention. The recordings-prod bucket grew from 2.5TB to 7.35TB. This appears to be legitimate business growth, but lacks lifecycle policies for automated archival.",
                AiRecommendations = "1. Implement S3 Intelligent-Tiering for automatic cost optimization (30-40% savings)\n2. Create lifecycle policies to transition recordings older than 90 days to Glacier\n3. Review data retention policies - archive or delete recordings past compliance requirements\n4. Enable S3 Storage Lens to analyze access patterns\n5. Consider compression for audio files before storage",
                EvidenceJson = "{}"
            },

            // Spike 3: RDS - Rate change
            new RootCause
            {
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-5),
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow),
                AccountId = "987654321098",
                Service = "RDS",
                BaselineCost = 12000.00m,
                CurrentCost = 18600.00m,
                Delta = 6600.00m,
                PercentChange = 0.55m,
                LikelyCauseType = "Instance Type Change",
                LikelyOwnerTeam = "Data Lake Team",
                LikelyFeature = "Analytics Pipeline",
                TopContributorResourceId = "analytics-prod-db",
                TopContributorResourceType = "RDS PostgreSQL (db.r5.4xlarge)",
                TopContributorCostDelta = 6600.00m,
                TotalAffectedResources = 1,
                BaselineUsageQuantity = 720,
                CurrentUsageQuantity = 720,
                UsageUnit = "Instance-Hours",
                IsUsageDriven = false,
                IsRecurringAnomaly = false,
                TrendPattern = null,
                AiSummary = "RDS cost increased 55% due to instance type upgrade from db.r5.2xlarge to db.r5.4xlarge. Usage hours remained constant at 720, confirming this is a rate change, not usage growth. The upgrade was likely performed to address performance issues.",
                AiRecommendations = "1. Verify if the larger instance type is truly necessary - monitor CPU and memory utilization\n2. Consider Reserved Instances for 40-60% savings on predictable workloads\n3. Enable Performance Insights to analyze query performance and optimize before scaling\n4. Review if read replicas can offload some queries instead of vertical scaling\n5. Evaluate Aurora Serverless for variable workloads",
                EvidenceJson = "{}"
            },

            // Spike 4: Lambda - Usage-driven
            new RootCause
            {
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-1),
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow),
                AccountId = "123456789012",
                Service = "Lambda",
                BaselineCost = 3200.00m,
                CurrentCost = 9800.00m,
                Delta = 6600.00m,
                PercentChange = 2.06m,
                LikelyCauseType = "Invocation Surge",
                LikelyOwnerTeam = "Bot Builder Team",
                LikelyFeature = "Bot Service",
                TopContributorResourceId = "bot-message-processor",
                TopContributorResourceType = "Lambda Function (1024MB)",
                TopContributorCostDelta = 5200.00m,
                TotalAffectedResources = 8,
                BaselineUsageQuantity = 2500000,
                CurrentUsageQuantity = 7650000,
                UsageUnit = "Invocations",
                IsUsageDriven = true,
                IsRecurringAnomaly = false,
                TrendPattern = null,
                AiSummary = "Lambda costs tripled (206% increase) due to bot-message-processor function invocations surging from 2.5M to 7.65M. This correlates with a new bot deployment or integration. Memory allocation is 1024MB but execution time suggests over-provisioning.",
                AiRecommendations = "1. Optimize function memory - test with 512MB to reduce costs by ~40%\n2. Implement Lambda PowerTuning to find optimal memory/cost balance\n3. Review for infinite loops or retry storms causing excessive invocations\n4. Consider SQS batching to reduce invocation count\n5. Enable X-Ray tracing to identify performance bottlenecks",
                EvidenceJson = "{}"
            },

            // Spike 5: DynamoDB - Usage-driven
            new RootCause
            {
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-4),
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-6)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)),
                AccountId = "987654321098",
                Service = "DynamoDB",
                BaselineCost = 5400.00m,
                CurrentCost = 11880.00m,
                Delta = 6480.00m,
                PercentChange = 1.20m,
                LikelyCauseType = "Hot Partition",
                LikelyOwnerTeam = "Integrations Team",
                LikelyFeature = "State Streams",
                TopContributorResourceId = "agent-state-stream",
                TopContributorResourceType = "DynamoDB Table",
                TopContributorCostDelta = 6480.00m,
                TotalAffectedResources = 1,
                BaselineUsageQuantity = 45000000,
                CurrentUsageQuantity = 99000000,
                UsageUnit = "Read Capacity Units",
                IsUsageDriven = true,
                IsRecurringAnomaly = false,
                TrendPattern = null,
                AiSummary = "DynamoDB read costs increased 120% due to RCU consumption spike on agent-state-stream table. Read operations jumped from 45M to 99M RCUs, suggesting inefficient query patterns or missing caching layer. Hot partition pattern detected.",
                AiRecommendations = "1. Implement ElastiCache (Redis/Memcached) for frequently accessed state data (70% cost reduction potential)\n2. Review partition key design - current pattern may be causing hot partitions\n3. Use DynamoDB DAX for read-heavy workloads\n4. Enable DynamoDB auto-scaling to handle traffic bursts efficiently\n5. Analyze access patterns with CloudWatch Contributor Insights",
                EvidenceJson = "{}"
            },

            // Spike 6: ELB - Rate-driven, recurring
            new RootCause
            {
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-6),
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-4)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow),
                AccountId = "123456789012",
                Service = "ELB",
                BaselineCost = 4200.00m,
                CurrentCost = 7140.00m,
                Delta = 2940.00m,
                PercentChange = 0.70m,
                LikelyCauseType = "Data Transfer",
                LikelyOwnerTeam = "Network Team",
                LikelyFeature = "Load Balancer",
                TopContributorResourceId = "api-gateway-alb",
                TopContributorResourceType = "Application Load Balancer",
                TopContributorCostDelta = 2940.00m,
                TotalAffectedResources = 1,
                BaselineUsageQuantity = 850,
                CurrentUsageQuantity = 1445,
                UsageUnit = "GB-Transfer",
                IsUsageDriven = true,
                IsRecurringAnomaly = true,
                TrendPattern = "Monthly data transfer spike (end of month pattern)",
                AiSummary = "Application Load Balancer data transfer costs increased 70% due to outbound traffic surge from 850GB to 1.4TB. This is a recurring end-of-month pattern, likely related to reporting or batch exports.",
                AiRecommendations = "1. Review response payload sizes - implement compression (gzip/br) for API responses\n2. Implement CloudFront CDN for cacheable content to reduce ALB data transfer costs\n3. Schedule batch jobs during off-peak hours with lower data transfer rates\n4. Analyze if all response data is necessary - implement pagination and filtering\n5. Consider moving large file transfers to S3 with pre-signed URLs",
                EvidenceJson = "{}"
            },

            // Spike 7: CloudWatch - Usage-driven
            new RootCause
            {
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-7),
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-8)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)),
                AccountId = "987654321098",
                Service = "CloudWatch",
                BaselineCost = 1800.00m,
                CurrentCost = 4680.00m,
                Delta = 2880.00m,
                PercentChange = 1.60m,
                LikelyCauseType = "Log Ingestion",
                LikelyOwnerTeam = "DevOps Team",
                LikelyFeature = "Monitoring",
                TopContributorResourceId = "/aws/lambda/prod",
                TopContributorResourceType = "CloudWatch Log Group",
                TopContributorCostDelta = 2880.00m,
                TotalAffectedResources = 3,
                BaselineUsageQuantity = 120,
                CurrentUsageQuantity = 312,
                UsageUnit = "GB-Logs",
                IsUsageDriven = true,
                IsRecurringAnomaly = false,
                TrendPattern = null,
                AiSummary = "CloudWatch Logs costs increased 160% due to verbose logging from Lambda functions. Log ingestion jumped from 120GB to 312GB. Log group /aws/lambda/prod is the primary contributor, suggesting debug-level logging left enabled in production.",
                AiRecommendations = "1. Immediately review and reduce log verbosity in production Lambda functions\n2. Implement structured logging with proper log levels (ERROR, WARN, INFO only)\n3. Set CloudWatch Logs retention policies (7-30 days) instead of indefinite retention\n4. Use metric filters and alarms instead of verbose logging where possible\n5. Consider log aggregation tools like OpenSearch for long-term storage (cheaper)",
                EvidenceJson = "{}"
            }
        };

        await _db.RootCauses.AddRangeAsync(testData);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            Message = "Test data seeded successfully!",
            RecordsCreated = testData.Count,
            TotalCostImpact = testData.Sum(x => x.Delta),
            Services = testData.Select(x => x.Service).Distinct().ToList()
        });
    }

    /// <summary>
    /// Clears all test data from the database
    /// </summary>
    [HttpDelete("clear")]
    public async Task<IActionResult> ClearTestData()
    {
        var count = _db.RootCauses.Count();
        _db.RootCauses.RemoveRange(_db.RootCauses);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            Message = "All test data cleared",
            RecordsDeleted = count
        });
    }
}
