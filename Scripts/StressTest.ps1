param(
    [int]$RPS = 1000,
    [int]$Duration = 300
)

$ErrorActionPreference = "Continue"

Write-Host "========================================"
Write-Host "   STRESS TEST - $RPS RPS x $($Duration/60) MIN"
Write-Host "========================================"
Write-Host ""

$testId = [guid]::NewGuid().ToString("N")
$startTime = Get-Date

$loginBody = @{email='admin@cpanel.local';password='admin123'} | ConvertTo-Json
$loginResponse = Invoke-RestMethod -Uri "http://localhost:15100/cpanel/api/auth/login" -Method POST -ContentType "application/json" -Body $loginBody -TimeoutSec 10
$token = $loginResponse.token

Write-Host "Login OK - Starting stress test..." -ForegroundColor Green
Write-Host ""

$latencies = [System.Collections.ArrayList]::new()
$successCount = 0
$failCount = 0
$requestCount = 0
$startTestTime = Get-Date
$delayMs = [Math]::Max(1, [Math]::Floor(1000 / $RPS))
$random = New-Object System.Random
$endTestTime = $startTestTime.AddSeconds($Duration)
$lastReportTime = $startTestTime

while ((Get-Date) -lt $endTestTime) {
    $tenantId = @("tenant_001", "tenant_002", "tenant_003")[$random.Next(3)]

    $body = @{
        batchId = [guid]::NewGuid().ToString("N")
        source = "stress_test"
        dataPoints = @(
            @{
                metric = "cpu"
                value = $random.NextDouble() * 100
                timestamp = (Get-Date).ToString("o")
            }
        )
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
    }
    $requestCount++

    $now = Get-Date
    if (($now - $lastReportTime).TotalSeconds -ge 10) {
        $elapsed = [Math]::Round(($now - $startTestTime).TotalSeconds)
        $progress = [Math]::Min(100, [Math]::Floor($elapsed / $Duration * 100))
        Write-Host "[$elapsed s | $progress%] Requests: $requestCount (OK: $successCount, FAIL: $failCount)" -ForegroundColor Cyan
        $lastReportTime = $now
    }

    Start-Sleep -Milliseconds $delayMs
}

$endTime = Get-Date
$actualDuration = ($endTime - $startTestTime).TotalSeconds
$actualRPS = [Math]::Round($requestCount / $actualDuration, 2)
$sortedLatencies = $latencies | Sort-Object
$avgLatency = if ($latencies.Count -gt 0) { [Math]::Round(($latencies | Measure-Object -Average).Average, 2) } else { 0 }
$p50Index = if ($sortedLatencies.Count -gt 0) { [Math]::Floor($sortedLatencies.Count * 0.5) } else { 0 }
$p95Index = if ($sortedLatencies.Count -gt 0) { [Math]::Floor($sortedLatencies.Count * 0.95) } else { 0 }
$p99Index = if ($sortedLatencies.Count -gt 0) { [Math]::Floor($sortedLatencies.Count * 0.99) } else { 0 }
$p50Latency = if ($sortedLatencies.Count -gt 0) { [Math]::Round($sortedLatencies[$p50Index], 2) } else { 0 }
$p95Latency = if ($sortedLatencies.Count -gt 0) { [Math]::Round($sortedLatencies[$p95Index], 2) } else { 0 }
$p99Latency = if ($sortedLatencies.Count -gt 0) { [Math]::Round($sortedLatencies[$p99Index], 2) } else { 0 }
$errorRate = if ($requestCount -gt 0) { [Math]::Round($failCount / $requestCount * 100, 2) } else { 0 }

Write-Host ""
Write-Host "========================================"
Write-Host "              FINAL RESULTS"
Write-Host "========================================"
Write-Host ""
Write-Host "Test ID:      $testId"
Write-Host "Duration:     $([Math]::Round($actualDuration, 2)) seconds"
Write-Host "Target RPS:   $RPS"
Write-Host "Actual RPS:   $actualRPS"
Write-Host ""
Write-Host "Total:        $requestCount"
Write-Host "Successful:   $successCount" -ForegroundColor Green
Write-Host "Failed:       $failCount" -ForegroundColor $(if ($failCount -gt 0) { "Red" } else { "Green" })
Write-Host "Error Rate:  $errorRate%"
Write-Host ""
Write-Host "Latency:"
Write-Host "  Average:     $avgLatency ms"
Write-Host "  P50:         $p50Latency ms"
Write-Host "  P95:         $p95Latency ms"
Write-Host "  P99:         $p99Latency ms"
Write-Host "========================================"
Write-Host "Stress test completed!" -ForegroundColor Green

$results = @{
    testId = $testId
    startTime = $startTime.ToString("o")
    endTime = $endTime.ToString("o")
    duration = [Math]::Round($actualDuration, 2)
    configuration = @{
        targetRPS = $RPS
        actualRPS = $actualRPS
    }
    results = @{
        totalRequests = $requestCount
        successfulRequests = $successCount
        failedRequests = $failCount
        errorRate = $errorRate
        avgLatencyMs = $avgLatency
        p50LatencyMs = $p50Latency
        p95LatencyMs = $p95Latency
        p99LatencyMs = $p99Latency
    }
}

$results | ConvertTo-Json -Depth 5
