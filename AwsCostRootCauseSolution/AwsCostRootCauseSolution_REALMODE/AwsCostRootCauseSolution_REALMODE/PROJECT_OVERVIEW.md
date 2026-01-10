# AWS Cost Root Cause Analysis Platform - Project Overview

## What Is This Project?

The AWS Cost Root Cause Analysis Platform is an **AI-powered cloud cost optimization solution** that automatically detects unexpected cost increases in your AWS infrastructure and explains why they happened. Unlike traditional AWS Cost Explorer which only shows *what* costs increased, this platform reveals the *root cause* behind cost spikes - identifying the specific resources, teams, and events responsible.

### The Problem It Solves

**Challenge**: AWS bills can spike unexpectedly, but understanding *why* requires manually correlating data from multiple sources:
- Cost and Usage Reports (which resources cost money?)
- CloudTrail logs (who made changes?)
- Resource tags (which team/application is responsible?)
- Historical trends (is this normal or anomalous?)

**Solution**: This platform automates the entire analysis by:
1. Detecting cost anomalies automatically
2. Correlating CloudTrail events with cost spikes
3. Attributing costs to specific teams and resources
4. Generating plain-English AI explanations for stakeholders
5. Providing actionable recommendations

---

## Key Features

### 🔍 Automated Spike Detection
- Compares baseline vs current periods (configurable timeframes)
- Identifies cost increases above configurable thresholds (default: 20% increase + $10 minimum)
- Analyzes costs by AWS service, account, and region

### 🎯 Root Cause Identification
- **Resource-level attribution**: Identifies exact EC2 instances, S3 buckets, RDS databases causing spikes
- **Event correlation**: Links cost changes to specific CloudTrail API calls (EC2 launches, storage increases)
- **Team attribution**: Maps resources to teams using AWS tags (Owner, Service, Product)
- **Usage vs pricing analysis**: Distinguishes quantity increases from rate changes

### 📊 Trend Analysis
- Historical cost pattern analysis (30-90 days)
- Statistical anomaly detection (Z-score based)
- Recurring pattern identification (daily, weekly, monthly cycles)
- Helps distinguish one-time spikes from systemic issues

### 🤖 AI-Powered Explanations
- Uses Amazon Bedrock (Nova Lite model) to generate plain-English summaries
- Provides context for non-technical stakeholders
- Generates actionable remediation recommendations
- Explains technical details in business terms

### 📱 User-Friendly Dashboard
- Web-based interface built with ASP.NET Core Razor Pages
- Interactive date range selection
- Paginated results with sorting
- Detailed drill-down views for each cost spike

### 🔔 Notifications (Optional)
- Microsoft Teams integration for instant alerts
- Configurable webhook support

---

## Architecture Overview

### System Components

```
┌─────────────────┐      ┌──────────────────┐      ┌─────────────────┐
│   Dashboard     │─────▶│    API Service   │─────▶│   AWS Services  │
│  (Razor Pages)  │      │  (REST API)      │      │                 │
│  Port 5001      │      │  Port 5000       │      │  • Athena       │
└─────────────────┘      └──────────────────┘      │  • CloudTrail   │
                                │                   │  • S3           │
                                │                   └─────────────────┘
                                ▼
                         ┌──────────────────┐
                         │  Lambda Function │
                         │  (AI Explainer)  │
                         │                  │
                         │  • Bedrock Nova  │
                         └──────────────────┘
                                │
                                ▼
                         ┌──────────────────┐
                         │   SQLite DB      │
                         │  (Analysis Data) │
                         └──────────────────┘
```

### Component Details

#### 1. **AwsCostRootCause.Api** (Backend API)
- **Technology**: ASP.NET Core 8.0 Web API
- **Port**: 5000
- **Database**: SQLite (local storage for analysis results)
- **Purpose**: Core business logic and AWS integration

**Key Services:**
- `AthenaCurCostDataProvider`: Queries AWS Cost and Usage Report via Athena
- `CloudTrailEventsProvider`: Retrieves API events from CloudTrail
- `RootCauseAnalyzer`: Detects spikes and builds root cause analysis
- `CostTrendAnalyzer`: Analyzes historical patterns and anomalies
- `AthenaResourceCostProvider`: Gets resource-level cost details
- `LambdaExplanationService`: Calls Lambda for AI explanations
- `TeamFeatureMapper`: Maps resources to organizational teams

**Main Endpoints:**
- `POST /api/analysis/run` - Run new cost analysis
- `GET /api/analysis/all` - List all analyses (paginated)
- `GET /api/analysis/{id}` - Get specific analysis details
- `POST /api/remediation/generate` - Generate remediation plan
- `GET /api/testdata/spike` - Generate test data for development

#### 2. **AwsCostRootCause.Dashboard** (Frontend)
- **Technology**: ASP.NET Core 8.0 Razor Pages
- **Port**: 5001
- **Purpose**: User interface for running and viewing analyses

**Key Pages:**
- `Index.cshtml` - Home page with analysis controls and results list
- `RootCauseDetail.cshtml` - Detailed view of specific cost spike

**Features:**
- Date range picker for baseline and current periods
- Real-time analysis execution
- Paginated results table
- Responsive design

#### 3. **AwsCostExplanationLambda** (AI Service)
- **Technology**: .NET 8.0 Lambda Function
- **Trigger**: HTTP (Function URL or API Gateway)
- **Purpose**: Generate AI-powered cost explanations

**Process:**
1. Receives root cause analysis data from API
2. Constructs detailed prompt for AI model
3. Calls Amazon Bedrock Nova Lite model
4. Parses AI response into structured format
5. Returns summary and recommendations

**Model**: `us.amazon.nova-lite-v1:0` (cost-effective, fast inference)

#### 4. **SQLite Database**
- **File**: `aws_rootcause.db`
- **Purpose**: Store analysis history

**Main Tables:**
- `RootCauses` - Cost spike records with full analysis
- `CostSpikes` - Raw spike detection data
- `CloudEvents` - CloudTrail events linked to spikes
- `ResourceCostDetails` - Resource-level attribution
- `CostTrendAnalysis` - Historical trend data

---

## Data Flow

### Analysis Execution Flow

```
1. User initiates analysis via Dashboard
   ↓
2. Dashboard calls API: POST /api/analysis/run
   ↓
3. API queries Athena for CUR data
   - Baseline period costs (e.g., last 7 days)
   - Current period costs (e.g., current 7 days)
   - Aggregated by service, account, region
   ↓
4. API detects spikes
   - Calculates percentage change
   - Filters by threshold (20% + $10)
   ↓
5. For each spike, API gathers:
   a) Resource-level details from CUR
   b) CloudTrail events in timeframe
   c) Team/feature attribution from tags
   d) Historical trend analysis
   ↓
6. API calls Lambda for AI explanation
   - Lambda invokes Bedrock Nova model
   - Generates summary and recommendations
   ↓
7. API saves complete analysis to SQLite
   ↓
8. Dashboard displays results to user
```

### AWS Data Sources

#### Cost and Usage Report (CUR)
- **Format**: Parquet files in S3
- **Queried via**: Amazon Athena
- **Key fields**:
  - `line_item_product_code` (AWS service)
  - `line_item_resource_id` (specific resource)
  - `line_item_blended_cost` (cost amount)
  - `line_item_usage_amount` (quantity)
  - `resource_tags_*` (tag values)

#### CloudTrail Events
- **API**: CloudTrail LookupEvents
- **Filtered by**: Time range matching cost spike
- **Key fields**:
  - `EventName` (API call made)
  - `Username` (who made the call)
  - `EventTime` (when it happened)
  - `Resources` (what was affected)

---

## Key Algorithms

### 1. Spike Detection Algorithm

```
FOR each AWS service:
  baseline_cost = SUM(costs in baseline period)
  current_cost = SUM(costs in current period)
  
  delta = current_cost - baseline_cost
  percent_change = (delta / baseline_cost) * 100
  
  IF percent_change >= SpikePercentThreshold AND delta >= MinSpikeAmount:
    MARK as spike
```

**Default Thresholds:**
- `SpikePercentThreshold`: 20%
- `MinSpikeAmount`: $10

### 2. Resource Attribution

```
FOR each detected spike:
  GET all resources in service with costs in current period
  
  FOR each resource:
    resource_baseline = costs in baseline period
    resource_current = costs in current period
    resource_delta = resource_current - resource_baseline
  
  SORT resources by resource_delta DESC
  top_contributor = FIRST resource
```

### 3. Trend Analysis (Statistical Anomaly Detection)

```
historical_costs = costs for service over last 90 days
mean = AVERAGE(historical_costs)
std_dev = STANDARD_DEVIATION(historical_costs)

z_score = (current_cost - mean) / std_dev

IF z_score > 2.0:
  classification = "Anomaly"
ELSE IF z_score > 1.0:
  classification = "Elevated"
ELSE:
  classification = "Normal"
```

### 4. Team Attribution

**Tag-based mapping:**
```
IF resource has tag "Owner":
  team = LookupTeamByOwner(tag_value)
ELSE IF resource has tag "Service":
  team = LookupTeamByService(tag_value)
ELSE:
  team = "Unassigned"
```

**Pattern-based mapping** (27 predefined CXone teams):
- Matches resource IDs, names, tags against patterns
- Examples: `digital-engagement`, `wfm`, `bot-builder`, etc.

---

## AI Explanation Generation

### Prompt Engineering

The Lambda function constructs a detailed prompt including:
1. Cost spike summary (service, delta, percent change)
2. Top contributing resources
3. CloudTrail events during period
4. Historical trend context
5. Team attribution

**Example Prompt Structure:**
```
You are a cloud cost analyst. Analyze this AWS cost spike:

Service: Amazon EC2
Account: 123456789012
Cost Change: $1,245 → $2,490 (+$1,245, +100%)
Period: Jan 1-7 vs Jan 8-14

Top Resource: i-1234567890abcdef0
- Baseline: $500
- Current: $1,500
- Usage: 360 hours → 720 hours (doubled)

Related Events:
- RunInstances by user@example.com at 2026-01-08T10:00:00Z
- 5 new instances launched

Historical Context: This service normally costs $1,000-$1,500/week

Please provide:
1. A concise explanation of what caused this spike
2. 2-3 actionable recommendations
```

### AI Response Format

```json
{
  "summary": "Cost doubled due to launching 5 new EC2 instances...",
  "recommendations": [
    "Review if all 5 instances are still needed",
    "Consider using Reserved Instances for 20% savings",
    "Enable auto-scaling to reduce idle capacity"
  ],
  "sentiment": "concerning",
  "confidence": "high"
}
```

---

## Technology Stack

### Backend
- **Framework**: ASP.NET Core 8.0
- **Language**: C# 12
- **Database**: SQLite with Entity Framework Core
- **AWS SDK**: AWSSDK.Athena, AWSSDK.CloudTrail, AWSSDK.BedrockRuntime

### Frontend
- **Framework**: ASP.NET Core Razor Pages
- **UI**: Bootstrap 5 (responsive design)
- **JavaScript**: Vanilla JS for interactivity

### AWS Services
- **Athena**: SQL queries on CUR data
- **S3**: CUR data storage
- **CloudTrail**: Event tracking
- **Lambda**: Serverless AI explanation service
- **Bedrock**: AI model inference (Nova Lite)

### Development Tools
- **.NET 8 SDK**
- **Visual Studio 2022** or **VS Code**
- **AWS CLI**
- **Amazon.Lambda.Tools**

---

## Data Models

### RootCause (Main Analysis Record)

```csharp
public class RootCause
{
    public int Id { get; set; }
    public string Service { get; set; }           // e.g., "Amazon EC2"
    public string AccountId { get; set; }         // AWS account
    public string Region { get; set; }            // AWS region
    public decimal BaselineCost { get; set; }     // Baseline period cost
    public decimal CurrentCost { get; set; }      // Current period cost
    public decimal Delta { get; set; }            // Cost increase
    public double PercentChange { get; set; }     // Percentage increase
    
    // Resource attribution
    public string? TopContributorResource { get; set; }
    public string? ResourceType { get; set; }
    public decimal? ResourceDelta { get; set; }
    
    // Team/feature mapping
    public string? ResponsibleTeam { get; set; }
    public string? Feature { get; set; }
    
    // AI explanation
    public string? AiSummary { get; set; }
    public string? Recommendations { get; set; }
    
    // Trend analysis
    public string? TrendClassification { get; set; }  // Normal, Elevated, Anomaly
    public bool IsRecurring { get; set; }
    
    // Related data
    public List<CloudEvent> Events { get; set; }
    public List<ResourceCostDetail> ResourceDetails { get; set; }
    public CostTrendAnalysis? TrendAnalysis { get; set; }
    
    public DateTime AnalyzedAt { get; set; }
}
```

### CloudEvent (CloudTrail Event)

```csharp
public class CloudEvent
{
    public int Id { get; set; }
    public string EventName { get; set; }         // e.g., "RunInstances"
    public DateTime EventTime { get; set; }
    public string? Username { get; set; }         // IAM user/role
    public string? ResourceType { get; set; }     // e.g., "EC2 Instance"
    public string? EventCategory { get; set; }    // Create, Modify, Delete, Scale
    public int EventCount { get; set; }           // Aggregated count
}
```

### ResourceCostDetail (Resource Attribution)

```csharp
public class ResourceCostDetail
{
    public int Id { get; set; }
    public string ResourceId { get; set; }        // e.g., "i-1234567890abcdef0"
    public string ResourceType { get; set; }      // EC2, S3, RDS, etc.
    public decimal BaselineCost { get; set; }
    public decimal CurrentCost { get; set; }
    public decimal Delta { get; set; }
    public double PercentChange { get; set; }
    
    // Usage metrics
    public double? BaselineUsage { get; set; }
    public double? CurrentUsage { get; set; }
    public string? UsageUnit { get; set; }        // GB, hours, requests
    
    // Tags
    public Dictionary<string, string> Tags { get; set; }
}
```

---

## Configuration Options

### Analysis Settings

| Setting | Default | Description |
|---------|---------|-------------|
| `SpikePercentThreshold` | 20 | Minimum % increase to flag as spike |
| `MinSpikeAmount` | 10 | Minimum dollar increase ($) |
| `HistoricalDays` | 90 | Days of history for trend analysis |
| `AnomalyZScoreThreshold` | 2.0 | Statistical threshold for anomalies |

### AWS Settings

| Setting | Required | Description |
|---------|----------|-------------|
| `Aws:Region` | Yes | Primary AWS region |
| `Aws:AccessKey` | Yes | IAM access key |
| `Aws:SecretKey` | Yes | IAM secret key |
| `Aws:Athena:Database` | Yes | Athena database name |
| `Aws:Athena:CurTable` | Yes | CUR table name |
| `Aws:Athena:OutputLocation` | Yes | S3 path for query results |

### Integration Settings

| Setting | Required | Description |
|---------|----------|-------------|
| `LambdaService:ApiEndpoint` | Yes | Lambda function URL |
| `Teams:WebhookUrl` | No | MS Teams webhook for notifications |

---

## Use Cases

### 1. Daily Cost Monitoring
**Scenario**: Finance team wants daily alerts on unexpected costs

**Solution**:
- Schedule analysis to run every morning
- Compare yesterday vs last week
- Auto-send Teams notification if spikes detected

### 2. Post-Deployment Cost Verification
**Scenario**: DevOps team deploys new feature, wants to verify cost impact

**Solution**:
- Run analysis comparing pre-deployment (7 days) vs post-deployment (7 days)
- Identify which resources contribute to increase
- Attribute to deployment via CloudTrail events

### 3. Budget Investigation
**Scenario**: CFO sees unexpected $5K increase in AWS bill

**Solution**:
- Run analysis for billing month
- Platform identifies spike in EC2 costs
- Traces to specific instances launched by specific team
- Provides AI explanation suitable for executive briefing

### 4. Capacity Planning
**Scenario**: Engineering wants to understand cost trends

**Solution**:
- Review 90-day trend analysis
- Identify recurring patterns (weekly load cycles)
- Forecast future costs based on growth rate
- Plan for Reserved Instance purchases

### 5. Chargeback to Teams
**Scenario**: Finance needs to allocate AWS costs to business units

**Solution**:
- Use team attribution feature
- Map all resources to teams via tags
- Generate cost breakdown by team
- Identify "Unassigned" resources needing tags

---

## Security Considerations

### AWS Credentials
- Store in `appsettings.json` for development
- Use AWS Secrets Manager or environment variables in production
- Follow principle of least privilege for IAM permissions

### API Security
- No authentication in current version (internal tool)
- For production: Add JWT authentication
- Consider API Gateway with AWS Cognito

### Data Privacy
- Analysis data stored locally in SQLite
- No sensitive AWS data exposed in UI
- CloudTrail logs may contain PII - handle accordingly

---

## Performance Characteristics

### Analysis Time
- **Small account** (<1000 resources): 10-30 seconds
- **Medium account** (1000-10000 resources): 30-60 seconds
- **Large account** (>10000 resources): 1-3 minutes

**Bottlenecks:**
- Athena query execution time
- CloudTrail API rate limits
- Lambda cold starts

### Cost
- **Athena**: ~$5 per TB scanned (CUR data typically <1GB/month)
- **Lambda**: ~$0.01 per 1000 executions
- **Bedrock Nova Lite**: ~$0.06 per 1M input tokens, ~$0.24 per 1M output tokens
- **Typical analysis**: <$0.01 per run

---

## Future Enhancements

### Planned Features
1. **Multi-account support**: Consolidated view across AWS Organizations
2. **Cost forecasting**: Predict next month's costs based on trends
3. **Automated remediation**: One-click actions (stop instances, delete snapshots)
4. **Slack integration**: Alternative to Teams notifications
5. **Email reports**: Scheduled PDF reports for management
6. **Custom tag mappings**: UI for configuring team/feature mappings
7. **Cost allocation tags**: Support for AWS Cost Allocation Tags
8. **Budget alerts**: Integration with AWS Budgets
9. **Historical comparison**: Compare to same period last month/year

### Technical Improvements
1. **PostgreSQL support**: Replace SQLite for production
2. **Caching layer**: Redis for Athena query results
3. **Real-time streaming**: Process CUR data as it arrives
4. **Grafana dashboards**: Advanced visualization
5. **API versioning**: Support multiple API versions
6. **Docker containers**: Containerized deployment
7. **Kubernetes**: Scalable orchestration

---

## Comparison with AWS Native Tools

| Feature | This Platform | AWS Cost Explorer | AWS Cost Anomaly Detection |
|---------|---------------|-------------------|---------------------------|
| Cost spike detection | ✅ Configurable | ✅ Fixed | ✅ ML-based |
| Root cause identification | ✅ Automatic | ❌ Manual | ⚠️ Limited |
| Resource-level attribution | ✅ Yes | ⚠️ Partial | ❌ No |
| CloudTrail correlation | ✅ Yes | ❌ No | ❌ No |
| Team attribution | ✅ Tag-based | ⚠️ Manual | ❌ No |
| AI explanations | ✅ Bedrock | ❌ No | ❌ No |
| Historical trend analysis | ✅ 90 days | ✅ 12 months | ✅ Yes |
| Custom notifications | ✅ Teams, Webhook | ❌ No | ⚠️ SNS only |
| Open source | ✅ Yes | ❌ Proprietary | ❌ Proprietary |
| Cost | Free (AWS usage only) | Free | Free |

---

## Contributing and Customization

### Common Customizations

1. **Add new AWS services**: Update `AwsServiceMapper.cs`
2. **Add teams**: Modify `TeamFeatureMapper.cs`
3. **Change thresholds**: Edit `appsettings.json`
4. **Custom dashboards**: Add new Razor Pages
5. **Different AI models**: Update Lambda to use Claude, GPT, etc.

### Code Structure

```
AwsCostRootCause.Api/
├── Controllers/         # API endpoints
├── Services/           # Business logic
│   ├── Interfaces/     # Service contracts
│   └── Impl/          # Service implementations
├── Domain/            # Data models
├── Data/              # Database context
└── Program.cs         # Application startup

AwsCostRootCause.Dashboard/
├── Pages/             # Razor pages (UI)
├── wwwroot/           # Static assets (CSS, JS)
└── RootCauseApiClient.cs  # API client

AwsCostExplanationLambda/
├── Function.cs        # Lambda handler
└── Models/           # Request/response models
```

---

## Summary

The AWS Cost Root Cause Analysis Platform provides a comprehensive, automated solution for understanding AWS cost spikes. By combining AWS Cost and Usage Reports, CloudTrail events, resource tags, and AI-powered explanations, it delivers actionable insights that help teams optimize cloud spending and maintain budget control.

**Key Benefits:**
- ✅ **Automated detection** - No manual cost investigation
- ✅ **Root cause clarity** - Know exactly why costs increased
- ✅ **Team accountability** - Attribute costs to responsible teams
- ✅ **AI explanations** - Communicate findings to non-technical stakeholders
- ✅ **Actionable insights** - Get specific recommendations
- ✅ **Open source** - Customize for your needs
- ✅ **Cost-effective** - Minimal AWS charges (~$1-5/month)

**Perfect for:**
- FinOps teams managing cloud costs
- DevOps teams tracking infrastructure changes
- Finance teams allocating costs to business units
- Engineering leaders optimizing spending
- Multi-team organizations needing cost attribution
