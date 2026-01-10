using AwsCostRootCause.Api.Domain;
using AwsCostRootCause.Api.Services.Interfaces;

namespace AwsCostRootCause.Api.Services;

/// <summary>
/// Analyzes cost trends and detects anomalies using statistical methods
/// </summary>
public class CostTrendAnalyzer : ICostTrendAnalyzer
{
    private readonly ICostDataProvider _costProvider;

    public CostTrendAnalyzer(ICostDataProvider costProvider)
    {
        _costProvider = costProvider;
    }

    public async Task<IReadOnlyList<CostTrendAnalysis>> AnalyzeTrendsAsync(
        DateOnly startDate,
        int periodsCount = 12,
        int periodDays = 7,
        string? service = null,
        string? accountId = null,
        CancellationToken ct = default)
    {
        var trendAnalyses = new Dictionary<(string Service, string Account), CostTrendAnalysis>();

        // Collect data for all periods
        for (int i = 0; i < periodsCount; i++)
        {
            var periodStart = startDate.AddDays(-i * periodDays);
            var periodEnd = periodStart.AddDays(periodDays - 1);

            var data = await _costProvider.GetCostDataAsync(periodStart, periodEnd, ct);

            foreach (var record in data)
            {
                if (service != null && record.Service != service) continue;
                if (accountId != null && record.AccountId != accountId) continue;

                var key = (record.Service, record.AccountId);
                if (!trendAnalyses.TryGetValue(key, out var analysis))
                {
                    analysis = new CostTrendAnalysis
                    {
                        Service = record.Service,
                        AccountId = record.AccountId,
                        TrendPoints = new List<CostTrendPoint>()
                    };
                    trendAnalyses[key] = analysis;
                }

                analysis.TrendPoints.Add(new CostTrendPoint
                {
                    Date = periodStart,
                    Service = record.Service,
                    AccountId = record.AccountId,
                    Cost = record.CostAmount
                });
            }
        }

        // Calculate statistics and detect anomalies
        foreach (var analysis in trendAnalyses.Values)
        {
            analysis.TrendPoints = analysis.TrendPoints.OrderBy(p => p.Date).ToList();
            
            var costs = analysis.TrendPoints.Select(p => (double)p.Cost).ToList();
            if (costs.Count < 3) continue;

            // Calculate average and standard deviation
            var avg = costs.Average();
            var variance = costs.Sum(c => Math.Pow(c - avg, 2)) / costs.Count;
            var stdDev = Math.Sqrt(variance);

            analysis.AverageCost = (decimal)avg;
            analysis.StandardDeviation = (decimal)stdDev;
            analysis.CurrentCost = analysis.TrendPoints.Last().Cost;

            // Mark anomalies (costs beyond 2 standard deviations)
            foreach (var point in analysis.TrendPoints)
            {
                var zscore = Math.Abs((double)point.Cost - avg) / (stdDev > 0 ? stdDev : 1);
                point.IsAnomaly = zscore > 2.0;
                point.AnomalyScore = Math.Min(1.0, zscore / 3.0); // Normalize to 0-1
            }

            // Detect recurring patterns
            analysis.IsRecurringAnomaly = DetectRecurringPattern(analysis.TrendPoints);
            if (analysis.IsRecurringAnomaly)
            {
                analysis.RecurrencePattern = IdentifyPattern(analysis.TrendPoints);
            }

            // Calculate trend direction using linear regression
            var (slope, _) = CalculateLinearRegression(analysis.TrendPoints);
            analysis.TrendSlope = (decimal)slope;

            if (Math.Abs(slope) < avg * 0.01) // Less than 1% change per period
                analysis.TrendDirection = "Stable";
            else if (slope > avg * 0.05) // More than 5% increase per period
                analysis.TrendDirection = "Increasing";
            else if (slope < -avg * 0.05)
                analysis.TrendDirection = "Decreasing";
            else if (stdDev > avg * 0.3) // High variance
                analysis.TrendDirection = "Volatile";
            else
                analysis.TrendDirection = "Stable";
        }

        return trendAnalyses.Values.ToList();
    }

    public async Task<bool> IsRecurringAnomalyAsync(
        string service,
        string accountId,
        DateOnly spikeDate,
        CancellationToken ct = default)
    {
        // Analyze last 12 weeks
        var analysis = await AnalyzeTrendsAsync(
            spikeDate.AddDays(-84), // 12 weeks back
            periodsCount: 12,
            periodDays: 7,
            service: service,
            accountId: accountId,
            ct: ct);

        var serviceAnalysis = analysis.FirstOrDefault(a => a.Service == service && a.AccountId == accountId);
        return serviceAnalysis?.IsRecurringAnomaly ?? false;
    }

    private bool DetectRecurringPattern(List<CostTrendPoint> points)
    {
        if (points.Count < 6) return false;

        var anomalies = points.Where(p => p.IsAnomaly).ToList();
        if (anomalies.Count < 2) return false;

        // Check if anomalies occur at regular intervals
        var intervals = new List<int>();
        for (int i = 1; i < anomalies.Count; i++)
        {
            var daysDiff = anomalies[i].Date.DayNumber - anomalies[i - 1].Date.DayNumber;
            intervals.Add(daysDiff);
        }

        // If intervals are similar (within 20% variance), it's recurring
        if (intervals.Count < 2) return false;
        var avgInterval = intervals.Average();
        var maxDeviation = intervals.Max(i => Math.Abs(i - avgInterval));
        
        return maxDeviation < avgInterval * 0.2;
    }

    private string IdentifyPattern(List<CostTrendPoint> points)
    {
        var anomalies = points.Where(p => p.IsAnomaly).OrderBy(p => p.Date).ToList();
        if (anomalies.Count < 2) return "Unknown pattern";

        var daysBetween = anomalies[1].Date.DayNumber - anomalies[0].Date.DayNumber;

        return daysBetween switch
        {
            7 => "Weekly spike pattern",
            14 => "Bi-weekly spike pattern",
            >= 28 and <= 31 => "Monthly spike pattern",
            1 => "Daily spike pattern",
            _ => $"Recurring every ~{daysBetween} days"
        };
    }

    private (double slope, double intercept) CalculateLinearRegression(List<CostTrendPoint> points)
    {
        var n = points.Count;
        if (n < 2) return (0, 0);

        var xValues = Enumerable.Range(0, n).Select(x => (double)x).ToList();
        var yValues = points.Select(p => (double)p.Cost).ToList();

        var xMean = xValues.Average();
        var yMean = yValues.Average();

        var numerator = xValues.Zip(yValues, (x, y) => (x - xMean) * (y - yMean)).Sum();
        var denominator = xValues.Sum(x => Math.Pow(x - xMean, 2));

        var slope = denominator != 0 ? numerator / denominator : 0;
        var intercept = yMean - slope * xMean;

        return (slope, intercept);
    }
}
