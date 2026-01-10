using Amazon;
using Amazon.Athena;
using Amazon.CloudTrail;
using AwsCostRootCause.Api.Data;
using AwsCostRootCause.Api.Services;
using AwsCostRootCause.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));

// AWS clients
builder.Services.AddSingleton<IAmazonAthena>(_ =>
{
    var awsSection = builder.Configuration.GetSection("Aws");
    var accessKey = awsSection["AccessKey"];
    var secretKey = awsSection["SecretKey"];
    var regionName = awsSection["Region"] ?? "ap-south-1";
    var region = RegionEndpoint.GetBySystemName(regionName);
    var credentials = new Amazon.Runtime.BasicAWSCredentials(accessKey, secretKey);
    return new AmazonAthenaClient(credentials, region);
});

builder.Services.AddSingleton<IAmazonCloudTrail>(_ =>
{
    var awsSection = builder.Configuration.GetSection("Aws");
    var accessKey = awsSection["AccessKey"];
    var secretKey = awsSection["SecretKey"];
    var regionName = awsSection["Region"] ?? "ap-south-1";
    var region = RegionEndpoint.GetBySystemName(regionName);
    var credentials = new Amazon.Runtime.BasicAWSCredentials(accessKey, secretKey);
    return new AmazonCloudTrailClient(credentials, region);
});

// HttpClient for Lambda explanation service
builder.Services.AddHttpClient();

// Core services
builder.Services.AddScoped<ICostDataProvider, AthenaCurCostDataProvider>();
builder.Services.AddScoped<IEventsDataProvider, CloudTrailEventsProvider>();
builder.Services.AddScoped<IRootCauseAnalyzer, RootCauseAnalyzer>();
builder.Services.AddScoped<IAiExplanationService, LambdaExplanationService>();
builder.Services.AddScoped<IRootCauseRepository, RootCauseRepository>();
builder.Services.AddSingleton<ITeamFeatureMapper, TeamFeatureMapper>();

// Enhanced services for resource-level attribution and trend analysis
builder.Services.AddScoped<IResourceCostProvider, AthenaResourceCostProvider>();
builder.Services.AddScoped<ICostTrendAnalyzer, CostTrendAnalyzer>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

//app.UseHttpsRedirection();
app.MapControllers();
app.Run();

public partial class Program { }
