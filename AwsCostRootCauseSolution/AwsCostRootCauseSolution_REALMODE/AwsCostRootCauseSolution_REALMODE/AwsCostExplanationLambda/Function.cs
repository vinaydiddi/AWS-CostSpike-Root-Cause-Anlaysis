using System.Text;
using System.Text.Json;
using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using Amazon.Lambda.Core;
using Amazon.Lambda.APIGatewayEvents;
using AwsCostExplanationLambda.Models;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace AwsCostExplanationLambda;

public class Function
{
    private readonly IAmazonBedrockRuntime _bedrockClient;
    private readonly string _modelId;

    public Function()
    {
        _bedrockClient = new AmazonBedrockRuntimeClient();
        _modelId = Environment.GetEnvironmentVariable("BEDROCK_MODEL_ID") 
                   ?? "us.amazon.nova-lite-v1:0";
    }

    /// <summary>
    /// Lambda function handler for API Gateway proxy integration
    /// </summary>
    public async Task<APIGatewayProxyResponse> FunctionHandler(
        APIGatewayProxyRequest request, 
        ILambdaContext context)
    {
        try
        {
            context.Logger.LogInformation($"Processing request: {request.Body}");

            if (string.IsNullOrEmpty(request.Body))
            {
                return CreateResponse(400, new ExplanationResponse
                {
                    Success = false,
                    Error = "Request body is required"
                });
            }

            var explanationRequest = JsonSerializer.Deserialize<ExplanationRequest>(request.Body);
            if (explanationRequest?.RootCause == null)
            {
                return CreateResponse(400, new ExplanationResponse
                {
                    Success = false,
                    Error = "Invalid request format"
                });
            }

            var (summary, recommendations) = await GenerateExplanationAsync(
                explanationRequest.RootCause, 
                context);

            return CreateResponse(200, new ExplanationResponse
            {
                Success = true,
                Summary = summary,
                Recommendations = recommendations
            });
        }
        catch (Exception ex)
        {
            context.Logger.LogError($"Error processing request: {ex.Message}");
            return CreateResponse(500, new ExplanationResponse
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    private async Task<(string summary, string recommendations)> GenerateExplanationAsync(
        RootCause rootCause,
        ILambdaContext context)
    {
        // Parse evidence if available
        var evidenceInfo = "No CloudTrail evidence available.";
        if (!string.IsNullOrWhiteSpace(rootCause.EvidenceJson) && rootCause.EvidenceJson != "{}")
        {
            try
            {
                var evidence = JsonSerializer.Deserialize<JsonElement>(rootCause.EvidenceJson);
                if (evidence.ValueKind == JsonValueKind.Array && evidence.GetArrayLength() > 0)
                {
                    evidenceInfo = $"CloudTrail Events Found: {evidence.GetArrayLength()} events detected.\n";
                    int count = 0;
                    foreach (var evt in evidence.EnumerateArray())
                    {
                        if (count >= 5) break; // Limit to first 5 events
                        var timestamp = evt.TryGetProperty("Timestamp", out var ts) ? ts.GetString() : "Unknown";
                        var type = evt.TryGetProperty("Type", out var t) ? t.GetString() : "Unknown";
                        var description = evt.TryGetProperty("Description", out var d) ? d.GetString() : "Unknown";
                        var performedBy = evt.TryGetProperty("PerformedBy", out var pb) ? pb.GetString() : "Unknown";
                        evidenceInfo += $"  - [{timestamp}] {type}: {description} (by {performedBy})\n";
                        count++;
                    }
                }
            }
            catch { /* Ignore parsing errors */ }
        }

        var dateRange = !string.IsNullOrEmpty(rootCause.StartDate) && !string.IsNullOrEmpty(rootCause.EndDate)
            ? $"{rootCause.StartDate} to {rootCause.EndDate}"
            : "Date range not specified";

        var prompt = $@"You are an expert AWS FinOps analyst. Analyze cost spikes and provide actionable insights.

Analyze this AWS cost spike:

📊 COST DETAILS:
Service: {rootCause.Service}
Account ID: {rootCause.AccountId}
Time Period: {dateRange}
Baseline Cost: ${rootCause.BaselineCost:F2}
Current Cost: ${rootCause.CurrentCost:F2}
Cost Increase: ${rootCause.Delta:F2} ({rootCause.PercentChange:F1}%)

🔍 ANALYSIS:
Likely Cause: {rootCause.LikelyCauseType ?? "Unknown"}
Owner Team: {rootCause.LikelyOwnerTeam ?? "Unassigned"}
Feature/Domain: {rootCause.LikelyFeature ?? "Not Mapped"}

📋 EVIDENCE:
{evidenceInfo}

Based on the above information, provide your expert analysis in this exact JSON format:
{{
  ""summary"": ""A concise, professional explanation of what caused this cost spike. Include specific details about the service, cost impact, and likely root cause. (2-3 sentences)"",
  ""recommendations"": ""Specific, actionable steps to address this issue and prevent recurrence. Format as numbered list (1., 2., 3., etc.). Include both immediate actions and long-term preventive measures.""
}}

IMPORTANT: Respond ONLY with valid JSON, no markdown code blocks or additional text.";

        var requestBody = new
        {
            messages = new[]
            {
                new
                {
                    role = "user",
                    content = new[]
                    {
                        new { text = prompt }
                    }
                }
            },
            inferenceConfig = new
            {
                max_new_tokens = 2048,
                temperature = 0.3,
                top_p = 0.9
            }
        };

        var requestJson = JsonSerializer.Serialize(requestBody);
        context.Logger.LogInformation($"Invoking Bedrock model: {_modelId}");

        var invokeRequest = new InvokeModelRequest
        {
            ModelId = _modelId,
            Body = new MemoryStream(Encoding.UTF8.GetBytes(requestJson)),
            ContentType = "application/json"
        };

        var response = await _bedrockClient.InvokeModelAsync(invokeRequest);

        using var reader = new StreamReader(response.Body);
        var responseJson = await reader.ReadToEndAsync();

        var responseBody = JsonSerializer.Deserialize<JsonDocument>(responseJson);
        string generatedText = "";

        if (responseBody != null && responseBody.RootElement.TryGetProperty("output", out var output))
        {
            if (output.TryGetProperty("message", out var message))
            {
                if (message.TryGetProperty("content", out var content))
                {
                    if (content.ValueKind == JsonValueKind.Array && content.GetArrayLength() > 0)
                    {
                        var firstContent = content[0];
                        if (firstContent.TryGetProperty("text", out var textProp))
                        {
                            generatedText = textProp.GetString() ?? "";
                        }
                    }
                }
            }
        }

        if (string.IsNullOrWhiteSpace(generatedText))
        {
            return GetFallbackResponse(rootCause);
        }

        string summary = "";
        string recommendations = "";

        try
        {
            var jsonText = generatedText.Trim();
            if (jsonText.StartsWith("```json")) jsonText = jsonText.Substring(7);
            if (jsonText.StartsWith("```")) jsonText = jsonText.Substring(3);
            if (jsonText.EndsWith("```")) jsonText = jsonText.Substring(0, jsonText.Length - 3);
            jsonText = jsonText.Trim();

            using var parsed = JsonDocument.Parse(jsonText);
            var parsedRoot = parsed.RootElement;

            if (parsedRoot.TryGetProperty("summary", out var s) && s.ValueKind == JsonValueKind.String)
                summary = s.GetString() ?? "";

            if (parsedRoot.TryGetProperty("recommendations", out var r) && r.ValueKind == JsonValueKind.String)
                recommendations = r.GetString() ?? "";
        }
        catch (JsonException ex)
        {
            context.Logger.LogWarning($"Failed to parse JSON: {ex.Message}");
            summary = generatedText.Length > 500 ? generatedText.Substring(0, 500) : generatedText;
            recommendations = "Review the analysis above and take appropriate action.";
        }

        if (string.IsNullOrWhiteSpace(summary))
        {
            return GetFallbackResponse(rootCause);
        }

        if (string.IsNullOrWhiteSpace(recommendations))
        {
            recommendations = "1. Review recent configuration changes\n" +
                            "2. Analyze CloudTrail logs for unusual activity\n" +
                            "3. Implement AWS Budgets and cost alerts\n" +
                            "4. Consider resource right-sizing";
        }

        return (summary, recommendations);
    }

    private (string summary, string recommendations) GetFallbackResponse(RootCause rootCause)
    {
        var summary = $"AWS {rootCause.Service} experienced a {rootCause.PercentChange:F1}% cost increase " +
                     $"(${rootCause.Delta:F2}), rising from ${rootCause.BaselineCost:F2} to ${rootCause.CurrentCost:F2}. " +
                     $"Analysis indicates the cause is related to: {rootCause.LikelyCauseType}.";

        var recommendations = $@"1. **Immediate Actions**:
   - Review recent changes by {rootCause.LikelyOwnerTeam} team
   - Check {rootCause.LikelyFeature} feature deployment logs
   - Analyze CloudTrail events for {rootCause.Service}

2. **Cost Optimization**:
   - Implement AWS Budgets with alerts
   - Enable AWS Cost Anomaly Detection
   - Review {rootCause.Service} resource utilization

3. **Preventive Measures**:
   - Set up automated cost alerts
   - Implement resource tagging strategy
   - Establish change approval process for production";

        return (summary, recommendations);
    }

    private APIGatewayProxyResponse CreateResponse(int statusCode, ExplanationResponse response)
    {
        return new APIGatewayProxyResponse
        {
            StatusCode = statusCode,
            Body = JsonSerializer.Serialize(response),
            Headers = new Dictionary<string, string>
            {
                { "Content-Type", "application/json" },
                { "Access-Control-Allow-Origin", "*" }
            }
        };
    }
}
