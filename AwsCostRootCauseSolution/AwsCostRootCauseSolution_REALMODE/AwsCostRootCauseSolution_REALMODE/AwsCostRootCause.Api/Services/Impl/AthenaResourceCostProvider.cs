using System.Globalization;
using System.Text.Json;
using Amazon.Athena;
using Amazon.Athena.Model;
using AwsCostRootCause.Api.Domain;
using AwsCostRootCause.Api.Services.Interfaces;
using Microsoft.Extensions.Configuration;

namespace AwsCostRootCause.Api.Services;

/// <summary>
/// Provides resource-level cost data from AWS CUR with full attribution
/// </summary>
public class AthenaResourceCostProvider : IResourceCostProvider
{
    private readonly IAmazonAthena _athena;
    private readonly IConfiguration _config;
    private readonly ITeamFeatureMapper _teamMapper;

    public AthenaResourceCostProvider(IAmazonAthena athena, IConfiguration config, ITeamFeatureMapper teamMapper)
    {
        _athena = athena;
        _config = config;
        _teamMapper = teamMapper;
    }

    public async Task<IReadOnlyList<ResourceCostDetail>> GetResourceCostDetailsAsync(
        DateOnly baselineFrom, DateOnly baselineTo,
        DateOnly currentFrom, DateOnly currentTo,
        string? service = null,
        string? accountId = null,
        CancellationToken ct = default)
    {
        // Get baseline resource costs
        var baselineData = await QueryResourceCostsAsync(baselineFrom, baselineTo, service, accountId, ct);
        
        // Get current resource costs
        var currentData = await QueryResourceCostsAsync(currentFrom, currentTo, service, accountId, ct);
        
        // Merge and calculate deltas
        var results = new List<ResourceCostDetail>();
        var baselineDict = baselineData.GroupBy(r => r.ResourceId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.CurrentCost));
        
        foreach (var current in currentData)
        {
            var baselineCost = baselineDict.TryGetValue(current.ResourceId, out var bc) ? bc : 0m;
            var delta = current.CurrentCost - baselineCost;
            
            // Only include resources with significant changes
            if (Math.Abs(delta) < 1m) continue;
            
            results.Add(new ResourceCostDetail
            {
                ResourceId = current.ResourceId,
                ResourceType = current.ResourceType,
                Service = current.Service,
                AccountId = current.AccountId,
                Region = current.Region,
                BaselineCost = baselineCost,
                CurrentCost = current.CurrentCost,
                CostDelta = delta,
                PercentChange = baselineCost > 0 ? (delta / baselineCost) * 100 : 100,
                BaselineUsage = current.BaselineUsage,
                CurrentUsage = current.CurrentUsage,
                UsageUnit = current.UsageUnit,
                Tags = current.Tags,
                Team = current.Team,
                Feature = current.Feature,
                Owner = current.Owner,
                Environment = current.Environment
            });
        }
        
        return results.OrderByDescending(r => Math.Abs(r.CostDelta)).ToList();
    }

    public async Task<IReadOnlyList<ResourceCostDetail>> GetTopContributorsAsync(
        DateOnly baselineFrom, DateOnly baselineTo,
        DateOnly currentFrom, DateOnly currentTo,
        string service,
        string? accountId = null,
        int topN = 10,
        CancellationToken ct = default)
    {
        var allDetails = await GetResourceCostDetailsAsync(
            baselineFrom, baselineTo, 
            currentFrom, currentTo,
            service, accountId, ct);
        
        return allDetails
            .Where(r => r.CostDelta > 0) // Only increases
            .OrderByDescending(r => r.CostDelta)
            .Take(topN)
            .ToList();
    }

    private async Task<List<ResourceCostDetail>> QueryResourceCostsAsync(
        DateOnly from, DateOnly to,
        string? service = null,
        string? accountId = null,
        CancellationToken ct = default)
    {
        var db = _config["Aws:Athena:Database"] ?? throw new InvalidOperationException("Aws:Athena:Database not configured");
        var table = _config["Aws:Athena:CurTable"] ?? throw new InvalidOperationException("Aws:Athena:CurTable not configured");
        var workGroup = _config["Aws:Athena:WorkGroup"] ?? "primary";
        var output = _config["Aws:Athena:OutputLocation"] ?? throw new InvalidOperationException("Aws:Athena:OutputLocation not configured");

        var whereClause = new List<string>
        {
            $"line_item_usage_start_date >= date '{from:yyyy-MM-dd}'",
            $"line_item_usage_start_date < date '{to.AddDays(1):yyyy-MM-dd}'"
        };
        
        if (!string.IsNullOrEmpty(service))
            whereClause.Add($"product_product_name = '{service}'");
        if (!string.IsNullOrEmpty(accountId))
            whereClause.Add($"line_item_usage_account_id = '{accountId}'");

        var query = $@"
            SELECT
                line_item_resource_id AS resource_id,
                line_item_product_code AS service,
                line_item_usage_account_id AS account_id,
                product_region AS region,
                line_item_line_item_type AS resource_type,
                line_item_usage_type AS usage_type,
                sum(line_item_usage_amount) AS usage_quantity,
                line_item_usage_unit AS usage_unit,
                sum(line_item_unblended_cost) AS cost,
                max(resource_tags) AS tags
            FROM {db}.{table}
            WHERE {string.Join(" AND ", whereClause)}
                AND line_item_resource_id IS NOT NULL
                AND line_item_resource_id != ''
            GROUP BY 1,2,3,4,5,6,8
            HAVING sum(line_item_unblended_cost) > 0.01
            ";

        var execId = await ExecuteQueryAsync(query, db, workGroup, output, ct);
        var results = new List<ResourceCostDetail>();

        string? nextToken = null;
        do
        {
            var res = await _athena.GetQueryResultsAsync(new GetQueryResultsRequest
            {
                QueryExecutionId = execId,
                NextToken = nextToken
            }, ct);

            nextToken = res.NextToken;
            var rows = res.ResultSet.Rows;
            if (rows.Count <= 1) continue;

            foreach (var row in rows.Skip(1))
            {
                var cols = row.Data;
                if (cols.Count < 9) continue;

                var resourceId = cols[0].VarCharValue ?? string.Empty;
                var svc = cols[1].VarCharValue ?? string.Empty;
                var acctId = cols[2].VarCharValue ?? string.Empty;
                var region = cols[3].VarCharValue ?? string.Empty;
                var resType = cols[4].VarCharValue ?? "Unknown";
                
                if (!double.TryParse(cols[6].VarCharValue, NumberStyles.Any, CultureInfo.InvariantCulture, out var usage))
                    usage = 0;
                
                var usageUnit = cols[7].VarCharValue ?? "";
                
                if (!decimal.TryParse(cols[8].VarCharValue, NumberStyles.Any, CultureInfo.InvariantCulture, out var cost))
                    continue;

                Dictionary<string, string>? tags = null;
                if (!string.IsNullOrEmpty(cols[9].VarCharValue))
                {
                    try
                    {
                        tags = JsonSerializer.Deserialize<Dictionary<string, string>>(cols[9].VarCharValue);
                    }
                    catch { /* Ignore tag parse errors */ }
                }

                var detail = new ResourceCostDetail
                {
                    ResourceId = resourceId,
                    ResourceType = resType,
                    Service = svc,
                    AccountId = acctId,
                    Region = region,
                    CurrentCost = cost,
                    CurrentUsage = usage,
                    UsageUnit = usageUnit,
                    Tags = tags
                };

                // Enrich with team/feature from tags
                if (tags != null)
                {
                    if (tags.TryGetValue("Owner", out var owner))
                        detail.Owner = owner;
                    if (tags.TryGetValue("Environment", out var env))
                        detail.Environment = env;
                    
                    // Use TeamFeatureMapper logic
                    var cloudEvent = new CloudEvent { ResourceId = resourceId, ResourceTags = tags };
                    _teamMapper.EnrichEvent(cloudEvent);
                    detail.Team = cloudEvent.Team;
                    detail.Feature = cloudEvent.Feature;
                }

                results.Add(detail);
            }

        } while (!string.IsNullOrEmpty(nextToken));

        return results;
    }

    private async Task<string> ExecuteQueryAsync(string query, string db, string workGroup, string output, CancellationToken ct)
    {
        var startReq = new StartQueryExecutionRequest
        {
            QueryString = query,
            WorkGroup = workGroup,
            QueryExecutionContext = new QueryExecutionContext { Database = db },
            ResultConfiguration = new ResultConfiguration { OutputLocation = output }
        };

        var startResp = await _athena.StartQueryExecutionAsync(startReq, ct);
        var execId = startResp.QueryExecutionId;

        GetQueryExecutionResponse execResp;
        do
        {
            await Task.Delay(1000, ct);
            execResp = await _athena.GetQueryExecutionAsync(new GetQueryExecutionRequest
            {
                QueryExecutionId = execId
            }, ct);

            var state = execResp.QueryExecution.Status.State;
            if (state == QueryExecutionState.FAILED || state == QueryExecutionState.CANCELLED)
            {
                throw new Exception($"Athena query failed: {execResp.QueryExecution.Status.StateChangeReason}");
            }

        } while (execResp.QueryExecution.Status.State != QueryExecutionState.SUCCEEDED);

        return execId;
    }
}
