# Test AWS Connection and CUR Setup
Write-Host "Testing AWS Connection..." -ForegroundColor Cyan

# Test 1: Check if API is running
Write-Host "`n1. Testing API availability..." -ForegroundColor Yellow
try {
    $response = Invoke-WebRequest -Uri "http://localhost:5000/api/analysis/latest?count=1" -Method GET -ErrorAction Stop
    Write-Host "✅ API is running" -ForegroundColor Green
} catch {
    Write-Host "❌ API is not running. Start it first!" -ForegroundColor Red
    exit
}

# Test 2: Run quick analysis on real AWS data
Write-Host "`n2. Running analysis on real AWS data..." -ForegroundColor Yellow
Write-Host "   This will query your AWS Athena CUR database..." -ForegroundColor Gray

try {
    $analysisResponse = Invoke-WebRequest -Uri "http://localhost:5000/api/analysis/run-quick" -Method POST -TimeoutSec 120
    $result = $analysisResponse.Content | ConvertFrom-Json
    
    if ($result.Count -eq 0) {
        Write-Host "⚠️  No cost spikes detected in the last 7 days" -ForegroundColor Yellow
        Write-Host "   This could mean:" -ForegroundColor Gray
        Write-Host "   - Your costs are stable (good!)" -ForegroundColor Gray
        Write-Host "   - Thresholds are too high (check appsettings.json)" -ForegroundColor Gray
        Write-Host "   - CUR data is not available for this period" -ForegroundColor Gray
    } else {
        Write-Host "✅ Analysis completed successfully!" -ForegroundColor Green
        Write-Host "   Found $($result.Count) cost spike(s)" -ForegroundColor Green
        
        foreach ($spike in $result) {
            Write-Host "`n   📊 $($spike.service)" -ForegroundColor Cyan
            Write-Host "      Account: $($spike.accountId)" -ForegroundColor Gray
            Write-Host "      Delta: ₹$($spike.delta) ($($spike.percentChange * 100)%)" -ForegroundColor Gray
            Write-Host "      Team: $($spike.likelyOwnerTeam ?? 'Unknown')" -ForegroundColor Gray
        }
        
        Write-Host "`n✅ Dashboard updated! View at: http://localhost:5001" -ForegroundColor Green
    }
} catch {
    Write-Host "❌ Analysis failed!" -ForegroundColor Red
    Write-Host "   Error: $($_.Exception.Message)" -ForegroundColor Red
    
    if ($_.Exception.Message -like "*Athena*") {
        Write-Host "`n   Possible issues:" -ForegroundColor Yellow
        Write-Host "   - CUR database not set up correctly" -ForegroundColor Gray
        Write-Host "   - AWS credentials invalid" -ForegroundColor Gray
        Write-Host "   - Athena permissions missing" -ForegroundColor Gray
        Write-Host "   - CUR table doesn't exist or has no data" -ForegroundColor Gray
    }
}

Write-Host "`n" -ForegroundColor Gray
