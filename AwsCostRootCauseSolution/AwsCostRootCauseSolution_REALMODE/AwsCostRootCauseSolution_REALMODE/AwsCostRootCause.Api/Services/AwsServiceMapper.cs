using System.Collections.Generic;
using System.Linq;

namespace AwsCostRootCause.Api.Services;

/// <summary>
/// Maps between AWS service names from different sources (CloudTrail, CUR, etc.)
/// </summary>
public static class AwsServiceMapper
{
    // Maps CloudTrail event source to standardized service name
    private static readonly Dictionary<string, string> CloudTrailToStandard = new(StringComparer.OrdinalIgnoreCase)
    {
        // Compute
        { "lambda.amazonaws.com", "Lambda" },
        { "ec2.amazonaws.com", "EC2" },
        { "ecs.amazonaws.com", "ECS" },
        { "eks.amazonaws.com", "EKS" },
        { "elasticbeanstalk.amazonaws.com", "Elastic Beanstalk" },
        { "batch.amazonaws.com", "Batch" },
        { "lightsail.amazonaws.com", "Lightsail" },
        { "apprunner.amazonaws.com", "App Runner" },
        
        // Storage
        { "s3.amazonaws.com", "S3" },
        { "ebs.amazonaws.com", "EBS" },
        { "efs.amazonaws.com", "EFS" },
        { "fsx.amazonaws.com", "FSx" },
        { "backup.amazonaws.com", "Backup" },
        { "storagegateway.amazonaws.com", "Storage Gateway" },
        
        // Database
        { "rds.amazonaws.com", "RDS" },
        { "dynamodb.amazonaws.com", "DynamoDB" },
        { "elasticache.amazonaws.com", "ElastiCache" },
        { "redshift.amazonaws.com", "Redshift" },
        { "neptune.amazonaws.com", "Neptune" },
        { "documentdb.amazonaws.com", "DocumentDB" },
        { "keyspaces.amazonaws.com", "Keyspaces" },
        { "timestream.amazonaws.com", "Timestream" },
        { "memorydb.amazonaws.com", "MemoryDB" },
        
        // Networking
        { "elasticloadbalancing.amazonaws.com", "ELB" },
        { "cloudfront.amazonaws.com", "CloudFront" },
        { "route53.amazonaws.com", "Route 53" },
        { "apigateway.amazonaws.com", "API Gateway" },
        { "directconnect.amazonaws.com", "Direct Connect" },
        { "vpc.amazonaws.com", "VPC" },
        { "transitgateway.amazonaws.com", "Transit Gateway" },
        { "globalaccelerator.amazonaws.com", "Global Accelerator" },
        
        // Analytics & Big Data
        { "athena.amazonaws.com", "Athena" },
        { "glue.amazonaws.com", "Glue" },
        { "kinesis.amazonaws.com", "Kinesis" },
        { "emr.amazonaws.com", "EMR" },
        { "quicksight.amazonaws.com", "QuickSight" },
        { "opensearch.amazonaws.com", "OpenSearch" },
        { "msk.amazonaws.com", "MSK" },
        { "datazone.amazonaws.com", "DataZone" },
        
        // ML & AI
        { "sagemaker.amazonaws.com", "SageMaker" },
        { "bedrock.amazonaws.com", "Bedrock" },
        { "rekognition.amazonaws.com", "Rekognition" },
        { "textract.amazonaws.com", "Textract" },
        { "comprehend.amazonaws.com", "Comprehend" },
        { "translate.amazonaws.com", "Translate" },
        { "polly.amazonaws.com", "Polly" },
        { "transcribe.amazonaws.com", "Transcribe" },
        
        // Messaging & Integration
        { "sqs.amazonaws.com", "SQS" },
        { "sns.amazonaws.com", "SNS" },
        { "eventbridge.amazonaws.com", "EventBridge" },
        { "stepfunctions.amazonaws.com", "Step Functions" },
        { "mq.amazonaws.com", "MQ" },
        
        // Monitoring & Management
        { "cloudwatch.amazonaws.com", "CloudWatch" },
        { "cloudtrail.amazonaws.com", "CloudTrail" },
        { "xray.amazonaws.com", "X-Ray" },
        { "config.amazonaws.com", "Config" },
        { "systems-manager.amazonaws.com", "Systems Manager" },
        
        // Security & Identity
        { "iam.amazonaws.com", "IAM" },
        { "kms.amazonaws.com", "KMS" },
        { "secretsmanager.amazonaws.com", "Secrets Manager" },
        { "waf.amazonaws.com", "WAF" },
        { "shield.amazonaws.com", "Shield" },
        { "guardduty.amazonaws.com", "GuardDuty" },
        { "macie.amazonaws.com", "Macie" },
        
        // DevOps & Developer Tools
        { "codebuild.amazonaws.com", "CodeBuild" },
        { "codedeploy.amazonaws.com", "CodeDeploy" },
        { "codepipeline.amazonaws.com", "CodePipeline" },
        { "codecommit.amazonaws.com", "CodeCommit" },
        
        // Containers & Orchestration
        { "ecr.amazonaws.com", "ECR" },
        
        // Others
        { "workspaces.amazonaws.com", "WorkSpaces" },
        { "appstream.amazonaws.com", "AppStream" },
        { "connect.amazonaws.com", "Connect" }
    };

    // Maps CUR product names to standardized service name
    private static readonly Dictionary<string, string> CurToStandard = new(StringComparer.OrdinalIgnoreCase)
    {
        // Compute
        { "AWS Lambda", "Lambda" },
        { "Amazon Elastic Compute Cloud", "EC2" },
        { "Amazon EC2 Container Service", "ECS" },
        { "Amazon Elastic Container Service", "ECS" },
        { "Amazon Elastic Container Service for Kubernetes", "EKS" },
        { "Amazon Elastic Kubernetes Service", "EKS" },
        { "AWS Elastic Beanstalk", "Elastic Beanstalk" },
        { "AWS Batch", "Batch" },
        { "Amazon Lightsail", "Lightsail" },
        { "AWS App Runner", "App Runner" },
        
        // Storage
        { "Amazon Simple Storage Service", "S3" },
        { "Amazon Elastic Block Store", "EBS" },
        { "Amazon Elastic File System", "EFS" },
        { "Amazon FSx", "FSx" },
        { "AWS Backup", "Backup" },
        { "AWS Storage Gateway", "Storage Gateway" },
        
        // Database
        { "Amazon Relational Database Service", "RDS" },
        { "Amazon DynamoDB", "DynamoDB" },
        { "Amazon ElastiCache", "ElastiCache" },
        { "Amazon Redshift", "Redshift" },
        { "Amazon Neptune", "Neptune" },
        { "Amazon DocumentDB", "DocumentDB" },
        { "Amazon Keyspaces", "Keyspaces" },
        { "Amazon Timestream", "Timestream" },
        { "Amazon MemoryDB for Redis", "MemoryDB" },
        
        // Networking
        { "Amazon Elastic Load Balancing", "ELB" },
        { "Elastic Load Balancing", "ELB" },
        { "Amazon CloudFront", "CloudFront" },
        { "Amazon Route 53", "Route 53" },
        { "Amazon API Gateway", "API Gateway" },
        { "AWS Direct Connect", "Direct Connect" },
        { "Amazon Virtual Private Cloud", "VPC" },
        { "AWS Transit Gateway", "Transit Gateway" },
        { "AWS Global Accelerator", "Global Accelerator" },
        { "AWS Data Transfer", "Data Transfer" },
        
        // Analytics & Big Data
        { "Amazon Athena", "Athena" },
        { "AWS Glue", "Glue" },
        { "Amazon Kinesis", "Kinesis" },
        { "Amazon EMR", "EMR" },
        { "Amazon Elastic MapReduce", "EMR" },
        { "Amazon QuickSight", "QuickSight" },
        { "Amazon OpenSearch Service", "OpenSearch" },
        { "Amazon Managed Streaming for Apache Kafka", "MSK" },
        { "Amazon DataZone", "DataZone" },
        
        // ML & AI
        { "Amazon SageMaker", "SageMaker" },
        { "Amazon Bedrock", "Bedrock" },
        { "Amazon Rekognition", "Rekognition" },
        { "Amazon Textract", "Textract" },
        { "Amazon Comprehend", "Comprehend" },
        { "Amazon Translate", "Translate" },
        { "Amazon Polly", "Polly" },
        { "Amazon Transcribe", "Transcribe" },
        
        // Messaging & Integration
        { "Amazon Simple Queue Service", "SQS" },
        { "Amazon Simple Notification Service", "SNS" },
        { "Amazon EventBridge", "EventBridge" },
        { "AWS Step Functions", "Step Functions" },
        { "Amazon MQ", "MQ" },
        
        // Monitoring & Management
        { "Amazon CloudWatch", "CloudWatch" },
        { "AWS CloudTrail", "CloudTrail" },
        { "AWS X-Ray", "X-Ray" },
        { "AWS Config", "Config" },
        { "AWS Systems Manager", "Systems Manager" },
        
        // Security & Identity
        { "AWS Identity and Access Management", "IAM" },
        { "AWS Key Management Service", "KMS" },
        { "AWS Secrets Manager", "Secrets Manager" },
        { "AWS WAF", "WAF" },
        { "AWS Shield", "Shield" },
        { "Amazon GuardDuty", "GuardDuty" },
        { "Amazon Macie", "Macie" },
        
        // DevOps & Developer Tools
        { "AWS CodeBuild", "CodeBuild" },
        { "AWS CodeDeploy", "CodeDeploy" },
        { "AWS CodePipeline", "CodePipeline" },
        { "AWS CodeCommit", "CodeCommit" },
        
        // Containers & Orchestration
        { "Amazon EC2 Container Registry", "ECR" },
        { "Amazon Elastic Container Registry", "ECR" },
        
        // Others
        { "Amazon WorkSpaces", "WorkSpaces" },
        { "Amazon AppStream", "AppStream" },
        { "Amazon Connect", "Connect" },
        { "AWS Support", "Support" },
        { "AWS Tax", "Tax" }
    };

    /// <summary>
    /// Normalize CloudTrail event source to standard service name
    /// </summary>
    public static string NormalizeCloudTrailService(string eventSource)
    {
        if (string.IsNullOrWhiteSpace(eventSource))
            return "Unknown";

        // Direct lookup
        if (CloudTrailToStandard.TryGetValue(eventSource, out var standardName))
            return standardName;

        // Partial match (e.g., "lambda" in "lambda.amazonaws.com")
        foreach (var kvp in CloudTrailToStandard)
        {
            if (eventSource.Contains(kvp.Key.Split('.')[0], StringComparison.OrdinalIgnoreCase))
                return kvp.Value;
        }

        return "Unknown";
    }

    /// <summary>
    /// Normalize CUR product name to standard service name
    /// </summary>
    public static string NormalizeCurService(string productName)
    {
        if (string.IsNullOrWhiteSpace(productName))
            return "Unknown";

        // Direct lookup
        if (CurToStandard.TryGetValue(productName, out var standardName))
            return standardName;

        // Partial match
        foreach (var kvp in CurToStandard)
        {
            if (productName.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
                return kvp.Value;
        }

        return productName; // Return original if no match
    }

    /// <summary>
    /// Check if two service names match (handling variations)
    /// </summary>
    public static bool ServicesMatch(string service1, string service2)
    {
        if (string.IsNullOrWhiteSpace(service1) || string.IsNullOrWhiteSpace(service2))
            return false;

        // Normalize both and compare
        var normalized1 = NormalizeCurService(service1);
        var normalized2 = NormalizeCurService(service2);

        return normalized1.Equals(normalized2, StringComparison.OrdinalIgnoreCase);
    }
}
