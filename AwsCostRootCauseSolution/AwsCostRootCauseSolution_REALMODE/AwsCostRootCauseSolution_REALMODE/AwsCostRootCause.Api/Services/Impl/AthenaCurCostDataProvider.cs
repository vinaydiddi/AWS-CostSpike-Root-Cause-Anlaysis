using System.Globalization;
using Amazon.Athena;
using Amazon.Athena.Model;
using AwsCostRootCause.Api.Domain;
using AwsCostRootCause.Api.Services.Interfaces;
using Microsoft.Extensions.Configuration;

namespace AwsCostRootCause.Api.Services;

public class AthenaCurCostDataProvider : ICostDataProvider
{
    private readonly IAmazonAthena _athena;
    private readonly IConfiguration _config;

    public AthenaCurCostDataProvider(IAmazonAthena athena, IConfiguration config)
    {
        _athena = athena;
        _config = config;
    }

    public async Task<IReadOnlyList<CostRecord>> GetCostDataAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var db = _config["Aws:Athena:Database"] ?? throw new InvalidOperationException("Aws:Athena:Database not configured");
        var table = _config["Aws:Athena:CurTable"] ?? throw new InvalidOperationException("Aws:Athena:CurTable not configured");
        var workGroup = _config["Aws:Athena:WorkGroup"] ?? "primary";
        var output = _config["Aws:Athena:OutputLocation"] ?? throw new InvalidOperationException("Aws:Athena:OutputLocation not configured");

        var query = $@"
                        SELECT
                          date(line_item_usage_start_date) AS usage_date,
                          line_item_usage_account_id AS account_id,
                          product_product_name AS service,
                          sum(line_item_unblended_cost) AS cost
                        FROM {db}.{table}
                        WHERE line_item_usage_start_date >= date '{from:yyyy-MM-dd}'
                          AND line_item_usage_start_date < date '{to.AddDays(1):yyyy-MM-dd}'
                        GROUP BY 1,2,3
                        ";

        var startReq = new StartQueryExecutionRequest
        {
            QueryString = query,
            WorkGroup = workGroup,
            QueryExecutionContext = new QueryExecutionContext
            {
                Database = db
            },
            ResultConfiguration = new ResultConfiguration
            {
                OutputLocation = output
            }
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

        var results = new List<CostRecord>();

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
                if (cols.Count < 4) continue;

                if (!DateOnly.TryParse(cols[0].VarCharValue, out var date))
                    continue;

                var accountId = cols[1].VarCharValue ?? string.Empty;
                var service = cols[2].VarCharValue ?? string.Empty;

                if (!decimal.TryParse(cols[3].VarCharValue, NumberStyles.Any, CultureInfo.InvariantCulture, out var cost))
                    continue;

                results.Add(new CostRecord
                {
                    Date = date,
                    AccountId = accountId,
                    Service = service,
                    Environment = "prod",
                    CostAmount = cost
                });
            }

        } while (!string.IsNullOrEmpty(nextToken));

        return results;
    }
}
