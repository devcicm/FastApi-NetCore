param(
    [int]$RPS = 100,
    [int]$Duration = 10
)

$ErrorActionPreference = "Continue"

Write-Host "========================================"
Write-Host "   Shadow Traffic Test - FastApi CPanel"
Write-Host "========================================"
Write-Host ""

$testId = [guid]::NewGuid().ToString("N")
$startTime = Get-Date

Write-Host "[1/4] Logging in..."
$loginBody = @{
    email = "admin@cpanel.local"
    password = "admin123"
} | ConvertTo-Json

$loginResponse = Invoke-RestMethod -Uri "http://localhost:15100/cpanel/api/auth/login" -Method POST -ContentType "application/json" -Body $loginBody -TimeoutSec 10
$token = $loginResponse.token
Write-Host "      Login successful" -ForegroundColor Green

Write-Host "[2/4] Starting traffic test..."
Write-Host "      Target: $RPS RPS for $Duration seconds" -ForegroundColor White
Write-Host ""

$latencies = [System.Collections.ArrayList]::new()
$successCount = 0
$failCount = 0
$requestCount = 0
$startTestTime = Get-Date
$delayMs = [Math]::Max(1, [Math]::Floor(1000 / $RPS))
$random = New-Object System.Random

$endTestTime = $startTestTime.AddSeconds($Duration)

while ((Get-Date) -lt $endTestTime) {
    $tenantId = @("tenant_001", "tenant_002", "tenant_003")[$random.Next(3)]

    $body = @{
        batchId = [guid]::NewGuid().ToString("N")
        source = "traffic_test"
        dataPoints = @()
    }

    $numPoints = [Math]::Max(1, [Math]::Floor(50 / $random.Next(1, 5)))
    for ($i = 0; $i -lt $numPoints; $i++) {
        $body.dataPoints += @{
            metric = "test_metric_$($random.Next(1, 100))"
            value = $random.NextDouble() * 100
            timestamp = (Get-Date).ToString("o")
        }
    }

    $requestStart = Get-Date

    try {
        $response = Invoke-RestMethod -Uri "http://localhost:15100/cpanel/api/ingest/$tenantId" -Method POST -Headers @{"Authorization"="Bearer $token"} -ContentType "application/json" -Body ($body | ConvertTo-Json) -TimeoutSec 5 -ErrorAction Stop
        $requestEnd = Get-Date
        $latencyMs = ($requestEnd - $requestStart).TotalMilliseconds
        [void]$latencies.Add($latencyMs)
        $successCount++
    } catch {
        $requestEnd = Get-Date
        $latencyMs = ($requestEnd - $requestStart).TotalMilliseconds
        [void]$latencies.Add($latencyMs)
        $failCount++
        if ($failCount -le 5) {
            Write-Host "      ERROR $($failCount): $($_.Exception.Message)" -ForegroundColor Red
        }
    }

    $requestCount++

    if ($requestCount % 50 -eq 0) {
        Write-Host "      Progress: Requests: $requestCount (OK: $successCount, FAIL: $failCount)" -ForegroundColor Cyan
    }

    Start-Sleep -Milliseconds $delayMs
}

Write-Host ""
Write-Host "[3/4] Calculating results..."

$endTime = Get-Date
$actualDuration = ($endTime - $startTestTime).TotalSeconds
$actualRPS = [Math]::Round($requestCount / $actualDuration, 2)

$avgLatency = 0
$p50Latency = 0
$p95Latency = 0
$p99Latency = 0

if ($latencies.Count -gt 0) {
    $sortedLatencies = $latencies | Sort-Object
    $avgLatency = [Math]::Round(($latencies | Measure-Object -Average).Average, 2)
    $p50Index = [Math]::Floor($sortedLatencies.Count * 0.5)
    $p95Index = [Math]::Floor($sortedLatencies.Count * 0.95)
    $p99Index = [Math]::Floor($sortedLatencies.Count * 0.99)
    $p50Latency = [Math]::Round($sortedLatencies[$p50Index], 2)
    $p95Latency = [Math]::Round($sortedLatencies[$p95Index], 2)
    $p99Latency = [Math]::Round($sortedLatencies[$p99Index], 2)
}

$errorRate = if ($requestCount -gt 0) { [Math]::Round($failCount / $requestCount * 100, 2) } else { 0 }

Write-Host "[4/4] Results:"
Write-Host ""
Write-Host "========================================"
Write-Host "              TEST RESULTS"
Write-Host "========================================"
Write-Host ""
Write-Host "Test ID:      $testId"
Write-Host "Duration:     $([Math]::Round($actualDuration, 2)) seconds"
Write-Host ""
Write-Host "Configuration:"
Write-Host "  Target RPS:  $RPS"
Write-Host "  Actual RPS:  $actualRPS"
Write-Host ""
Write-Host "Requests:"
Write-Host "  Total:       $requestCount"
Write-Host "  Successful:  $successCount" -ForegroundColor $(if ($successCount -gt 0) { "Green" } else { "Red" })
Write-Host "  Failed:      $failCount" -ForegroundColor $(if ($failCount -gt 0) { "Red" } else { "Green" })
Write-Host "  Error Rate:  $errorRate%"
Write-Host ""
Write-Host "Latency:"
Write-Host "  Average:     $avgLatency ms"
Write-Host "  P50:         $p50Latency ms"
Write-Host "  P95:         $p95Latency ms"
Write-Host "  P99:         $p99Latency ms"
Write-Host ""
Write-Host "========================================"
Write-Host "Test completed!" -ForegroundColor Green
