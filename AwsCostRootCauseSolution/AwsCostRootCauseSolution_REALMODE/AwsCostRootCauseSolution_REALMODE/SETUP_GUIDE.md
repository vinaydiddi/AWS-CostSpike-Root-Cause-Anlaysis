# AWS Cost Root Cause Analysis - Setup Guide

This guide provides step-by-step instructions to configure and run the AWS Cost Root Cause Analysis application.

## Table of Contents

1. [Prerequisites](#prerequisites)
2. [AWS Infrastructure Setup](#aws-infrastructure-setup)
3. [Lambda Function Deployment](#lambda-function-deployment)
4. [Application Configuration](#application-configuration)
5. [Running the Application](#running-the-application)
6. [Verification and Testing](#verification-and-testing)
7. [Troubleshooting](#troubleshooting)

---

## Prerequisites

### Software Requirements

- **.NET 8.0 SDK** - [Download](https://dotnet.microsoft.com/download/dotnet/8.0)
- **AWS CLI** - [Installation Guide](https://aws.amazon.com/cli/)
- **Visual Studio 2022** or **VS Code** (recommended)
- **AWS Lambda Tools** (for Lambda deployment):
  ```powershell
  dotnet tool install -g Amazon.Lambda.Tools
  ```

### AWS Account Requirements

- Active AWS account with appropriate permissions
- AWS Cost and Usage Report (CUR) enabled and configured
- CloudTrail enabled for event tracking
- Access to Amazon Bedrock (for AI explanations)

### Required AWS Services

1. **Amazon Athena** - Query CUR data
2. **AWS CloudTrail** - Track API events
3. **Amazon S3** - Store CUR data and Athena results
4. **AWS Lambda** - Run AI explanation service
5. **Amazon Bedrock** - Generate cost explanations (Nova Lite model)

---

## AWS Infrastructure Setup

### Step 1: Enable AWS Cost and Usage Report (CUR)

1. **Navigate to AWS Billing Console**
   - Go to: https://console.aws.amazon.com/billing/
   - Select "Cost & Usage Reports" from the left menu

2. **Create a New Report**
   - Click "Create report"
   - **Report name**: `mycostreport` (or your preferred name)
   - **Include resource IDs**: ✅ Enable
   - **Data refresh settings**: ✅ Enable
   - **Time granularity**: Hourly
   - **Report versioning**: Overwrite existing report

3. **Configure S3 Delivery**
   - **S3 bucket**: Create or select bucket (e.g., `athena-gpt-cur`)
   - **Report path prefix**: `cost-and-usage-reports/`
   - **Compression**: Parquet (recommended for Athena)
   - **Enable report data integration**: ✅ Amazon Athena

4. **Wait for Data**
   - CUR data takes 24-48 hours to appear
   - Reports are delivered daily

### Step 2: Configure Amazon Athena

1. **Create Athena Database**
   - Open Athena Console
   - Run the following query:
   ```sql
   CREATE DATABASE IF NOT EXISTS cur_mycostreport_db;
   ```

2. **Create CUR Table**
   - The table is auto-created by AWS CUR integration
   - Default table name: `cost_and_usage_parquet`
   - Verify with: 
   ```sql
   SHOW TABLES IN cur_mycostreport_db;
   ```

3. **Configure Query Result Location**
   - Go to Athena Settings
   - Set output location: `s3://athena-gpt-cur/athena-results/`
   - Create the bucket if it doesn't exist

4. **Test Query**
   ```sql
   SELECT line_item_product_code, SUM(line_item_blended_cost) as cost
   FROM cur_mycostreport_db.cost_and_usage_parquet
   WHERE year='2026' AND month='01'
   GROUP BY line_item_product_code
   LIMIT 10;
   ```

### Step 3: Enable AWS CloudTrail

1. **Navigate to CloudTrail Console**
   - Go to: https://console.aws.amazon.com/cloudtrail/

2. **Create Trail (if not exists)**
   - **Trail name**: `default-trail`
   - **Storage location**: Create new S3 bucket
   - **Log file validation**: ✅ Enable
   - **SNS notification**: Optional

3. **Configure Event Selectors**
   - **Management events**: ✅ Read + Write
   - **Data events**: Optional (for S3/Lambda tracking)

4. **Enable for All Regions**
   - ✅ Apply trail to all regions

### Step 4: Enable Amazon Bedrock

1. **Navigate to Amazon Bedrock Console**
   - Region: **US East 1 (us-east-1)** (recommended for Nova)
   - Go to: https://console.aws.amazon.com/bedrock/

2. **Request Model Access**
   - Click "Model access" in left menu
   - Click "Manage model access"
   - Select: **Amazon Nova Lite** (`us.amazon.nova-lite-v1:0`)
   - Click "Request model access"
   - Wait for approval (usually instant)

3. **Verify Access**
   ```bash
   aws bedrock list-foundation-models --region us-east-1 --by-provider amazon
   ```

### Step 5: Create IAM User with Required Permissions

1. **Create IAM User**
   - Name: `aws-cost-analyzer`
   - Access type: ✅ Programmatic access

2. **Attach Policies**
   
   Create a custom policy with these permissions:
   
   ```json
   {
     "Version": "2012-10-17",
     "Statement": [
       {
         "Effect": "Allow",
         "Action": [
           "athena:StartQueryExecution",
           "athena:GetQueryExecution",
           "athena:GetQueryResults",
           "athena:StopQueryExecution",
           "glue:GetTable",
           "glue:GetDatabase"
         ],
         "Resource": "*"
       },
       {
         "Effect": "Allow",
         "Action": [
           "s3:GetObject",
           "s3:ListBucket",
           "s3:PutObject"
         ],
         "Resource": [
           "arn:aws:s3:::athena-gpt-cur/*",
           "arn:aws:s3:::athena-gpt-cur"
         ]
       },
       {
         "Effect": "Allow",
         "Action": [
           "cloudtrail:LookupEvents"
         ],
         "Resource": "*"
       }
     ]
   }
   ```

3. **Save Credentials**
   - Note down **Access Key ID** and **Secret Access Key**
   - You'll need these for application configuration

---

## Lambda Function Deployment

### Step 1: Navigate to Lambda Project

```powershell
cd c:\Users\vinayd\Downloads\AwsCostRootCauseSolution_REALMODE\AwsCostExplanationLambda
```

### Step 2: Build the Project

```powershell
dotnet build
```

### Step 3: Deploy to AWS Lambda

```powershell
dotnet lambda deploy-function AwsCostExplanationFunction --region us-east-1
```

**Configuration during deployment:**
- **Runtime**: .NET 8 (provided.al2023)
- **Architecture**: x86_64
- **Memory**: 512 MB (minimum)
- **Timeout**: 60 seconds
- **Handler**: AwsCostExplanationLambda::AwsCostExplanationLambda.Function::FunctionHandler

### Step 4: Configure Lambda IAM Role

1. **Go to Lambda Console**
   - Find function: `AwsCostExplanationFunction`

2. **Update Execution Role**
   - Go to "Configuration" → "Permissions"
   - Click on the role name
   - Add inline policy:

   ```json
   {
     "Version": "2012-10-17",
     "Statement": [
       {
         "Effect": "Allow",
         "Action": [
           "bedrock:InvokeModel"
         ],
         "Resource": [
           "arn:aws:bedrock:us-east-1::foundation-model/us.amazon.nova-lite-v1:0"
         ]
       }
     ]
   }
   ```

### Step 5: Create Function URL

```bash
aws lambda create-function-url-config \
  --function-name AwsCostExplanationFunction \
  --auth-type NONE \
  --cors AllowOrigins="*",AllowMethods="POST",AllowHeaders="*" \
  --region us-east-1
```

**Save the Function URL** - Example: `https://b6euv7oc34.execute-api.us-east-1.amazonaws.com/Prod/explain`

### Step 6: Test Lambda Function

```powershell
aws lambda invoke --function-name AwsCostExplanationFunction --payload '{"body": "{\"rootCause\": {\"service\": \"EC2\", \"delta\": 100}}"}' --region us-east-1 response.json
cat response.json
```

---

## Application Configuration

### Step 1: Configure API Application

Navigate to the API project:
```powershell
cd c:\Users\vinayd\Downloads\AwsCostRootCauseSolution_REALMODE\AwsCostRootCause.Api
```

Edit `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "Default": "Data Source=aws_rootcause.db"
  },
  "Aws": {
    "Region": "ap-south-1",
    "AccessKey": "YOUR_AWS_ACCESS_KEY_ID",
    "SecretKey": "YOUR_AWS_SECRET_ACCESS_KEY",
    "Athena": {
      "WorkGroup": "primary",
      "OutputLocation": "s3://athena-gpt-cur/athena-results/",
      "Database": "cur_mycostreport_db",
      "CurTable": "cost_and_usage_parquet"
    }
  },
  "LambdaService": {
    "ApiEndpoint": "YOUR_LAMBDA_FUNCTION_URL"
  },
  "Teams": {
    "WebhookUrl": "YOUR_TEAMS_WEBHOOK_URL_OR_EMPTY"
  },
  "Analysis": {
    "SpikePercentThreshold": 20,
    "MinSpikeAmount": 10
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

**Configuration Parameters:**

| Parameter | Description | Example |
|-----------|-------------|---------|
| `Aws:Region` | AWS region for your CUR data | `ap-south-1` or `us-east-1` |
| `Aws:AccessKey` | IAM user access key | `AKIA...` |
| `Aws:SecretKey` | IAM user secret key | Keep secure |
| `Aws:Athena:Database` | Athena database name | `cur_mycostreport_db` |
| `Aws:Athena:CurTable` | CUR table name | `cost_and_usage_parquet` |
| `Aws:Athena:OutputLocation` | S3 path for query results | `s3://bucket/path/` |
| `LambdaService:ApiEndpoint` | Lambda function URL | From Step 5 above |
| `Teams:WebhookUrl` | MS Teams webhook (optional) | Leave empty if not using |
| `Analysis:SpikePercentThreshold` | Spike detection % threshold | `20` (20% increase) |
| `Analysis:MinSpikeAmount` | Minimum spike amount ($) | `10` ($10 minimum) |

### Step 2: Configure Dashboard Application

Navigate to Dashboard project:
```powershell
cd c:\Users\vinayd\Downloads\AwsCostRootCauseSolution_REALMODE\AwsCostRootCause.Dashboard
```

Edit `appsettings.json`:

```json
{
  "RootCauseApi": {
    "BaseUrl": "http://localhost:5000/"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

**Note**: The Dashboard connects to the API, so ensure the `BaseUrl` matches where the API will run.

### Step 3: Initialize Database

The application uses SQLite for storing analysis results.

```powershell
cd c:\Users\vinayd\Downloads\AwsCostRootCauseSolution_REALMODE\AwsCostRootCause.Api
dotnet ef database update
```

**If `dotnet ef` is not installed:**
```powershell
dotnet tool install --global dotnet-ef
```

The database file `aws_rootcause.db` will be created automatically in the API project folder.

---

## Running the Application

### Option 1: Run from VS Code (Recommended)

1. **Open Workspace in VS Code**
   ```powershell
   code c:\Users\vinayd\Downloads\AwsCostRootCauseSolution_REALMODE
   ```

2. **Run API Project**
   - Press `Ctrl + Shift + P`
   - Select "Tasks: Run Task"
   - Choose "Run AwsCostRootCause.Api"
   - API will start on `http://localhost:5000`

3. **Run Dashboard Project** (in another terminal)
   - Press `Ctrl + Shift + P`
   - Select "Tasks: Run Task"
   - Choose "Run AwsCostRootCause.Dashboard"
   - Dashboard will start on `http://localhost:5001`

### Option 2: Run from Terminal

**Terminal 1 - API:**
```powershell
cd c:\Users\vinayd\Downloads\AwsCostRootCauseSolution_REALMODE\AwsCostRootCause.Api
dotnet run
```

**Terminal 2 - Dashboard:**
```powershell
cd c:\Users\vinayd\Downloads\AwsCostRootCauseSolution_REALMODE\AwsCostRootCause.Dashboard
dotnet run
```

### Option 3: Run in Visual Studio

1. Open `AwsCostRootCauseSolution.sln`
2. Set startup projects:
   - Right-click solution → "Configure Startup Projects"
   - Select "Multiple startup projects"
   - Set both `AwsCostRootCause.Api` and `AwsCostRootCause.Dashboard` to "Start"
3. Press `F5` to run

---

## Verification and Testing

### Step 1: Verify API is Running

Open browser or use curl:

```powershell
curl http://localhost:5000/api/analysis/all
```

Expected response: `[]` (empty array initially)

### Step 2: Access Dashboard

1. Open browser: `http://localhost:5001`
2. You should see the Cost Analysis Dashboard homepage

### Step 3: Test AWS Connection

Run the test script:

```powershell
cd c:\Users\vinayd\Downloads\AwsCostRootCauseSolution_REALMODE
.\test-aws-connection.ps1
```

This script verifies:
- AWS credentials are valid
- Athena database is accessible
- CUR table exists and has data
- CloudTrail is accessible

### Step 4: Run Your First Analysis

**From Dashboard:**
1. Navigate to home page
2. Select date range (last 14 days recommended)
3. Click "Run Analysis"
4. Wait for results (30-60 seconds)

**From API (using curl/Postman):**

```powershell
$body = @{
    baselineFrom = "2026-01-01"
    baselineTo = "2026-01-07"
    currentFrom = "2026-01-08"
    currentTo = "2026-01-10"
} | ConvertTo-Json

Invoke-RestMethod -Uri "http://localhost:5000/api/analysis/run" -Method Post -Body $body -ContentType "application/json"
```

### Step 5: View Results

**Dashboard:**
- View detected cost spikes
- Click "View Details" to see root cause analysis

**API:**
```powershell
curl http://localhost:5000/api/analysis/all
```

---

## Troubleshooting

### Issue: "Access Denied" errors from AWS

**Solution:**
- Verify IAM user has required permissions
- Check AWS credentials in `appsettings.json`
- Ensure S3 bucket policies allow access
- Test with AWS CLI: `aws s3 ls s3://athena-gpt-cur/`

### Issue: No CUR data available

**Solution:**
- Wait 24-48 hours after enabling CUR
- Verify CUR is configured correctly in Billing Console
- Check S3 bucket has data: `aws s3 ls s3://athena-gpt-cur/cost-and-usage-reports/`
- Run test query in Athena Console

### Issue: Lambda function returns errors

**Solution:**
- Check Lambda CloudWatch logs
- Verify Bedrock model access in us-east-1
- Increase Lambda timeout to 60 seconds
- Ensure IAM role has `bedrock:InvokeModel` permission

### Issue: "Database update failed"

**Solution:**
```powershell
cd AwsCostRootCause.Api
Remove-Item aws_rootcause.db -ErrorAction SilentlyContinue
dotnet ef database update
```

### Issue: Dashboard can't connect to API

**Solution:**
- Verify API is running: `curl http://localhost:5000/api/analysis/all`
- Check `appsettings.json` in Dashboard has correct `BaseUrl`
- Ensure firewall isn't blocking ports 5000/5001

### Issue: Athena query timeouts

**Solution:**
- Check Athena query history in AWS Console
- Verify query result location is accessible
- Increase query timeout in code if needed
- Optimize CUR table partitions

### Enable Debug Logging

Edit `appsettings.json`:
```json
"Logging": {
  "LogLevel": {
    "Default": "Debug",
    "Microsoft.AspNetCore": "Information"
  }
}
```

---

## Next Steps

1. **Configure Microsoft Teams Notifications** (optional)
   - Create incoming webhook in Teams
   - Add webhook URL to `appsettings.json`

2. **Customize Analysis Thresholds**
   - Adjust `SpikePercentThreshold` and `MinSpikeAmount`
   - Default: 20% increase and $10 minimum

3. **Schedule Automated Analysis**
   - Set up cron job or Windows Task Scheduler
   - Call API endpoint daily/weekly

4. **Production Deployment**
   - Deploy to AWS ECS, EC2, or App Service
   - Use AWS Secrets Manager for credentials
   - Enable HTTPS
   - Set up CloudWatch monitoring

5. **Multi-Account Setup**
   - Configure AWS Organizations CUR
   - Update Athena queries for multi-account data

---

## Support and Resources

- **AWS Cost and Usage Report**: https://docs.aws.amazon.com/cur/
- **Amazon Athena**: https://docs.aws.amazon.com/athena/
- **Amazon Bedrock**: https://docs.aws.amazon.com/bedrock/
- **.NET 8 Documentation**: https://docs.microsoft.com/dotnet/

For issues and questions, check the CloudWatch logs and application debug output.
