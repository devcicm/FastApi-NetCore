param(
    [string]$ApiBaseUrl = "http://localhost:15100",
    [string]$CpanelUrl = "http://localhost:15100",
    [string]$Username = "admin@cpanel.local",
    [string]$Password = "admin123",

    [int]$RPS = 100,
    [int]$Duration = 60,
    [int]$PayloadSize = 4096,
    [string[]]$Endpoints = @("/cpanel/api/ingest", "/cpanel/api/health"),
    [string[]]$TenantIds = @("tenant_001", "tenant_002", "tenant_003"),
    [int]$BypassDurationMinutes = 10,
    [switch]$WatchMetrics,
    [string]$OutputFile = ""
)

$ErrorActionPreference = "Stop"

function Write-ColorOutput {
    param([string]$Message, [string]$Color = "White")
    $colors = @{
        "Red" = [ConsoleColor]::Red
        "Green" = [ConsoleColor]::Green
        "Yellow" = [ConsoleColor]::Yellow
        "Cyan" = [ConsoleColor]::Cyan
        "White" = [ConsoleColor]::White
    }
    Write-Host $Message -ForegroundColor $colors[$Color]
}

Write-ColorOutput "========================================" "Cyan"
Write-ColorOutput "   Shadow Traffic Test - FastApi CPanel" "Cyan"
Write-ColorOutput "========================================" "Cyan"
Write-ColorOutput ""

$testId = [guid]::NewGuid().ToString("N")
$startTime = Get-Date
$results = @{
    testId = $testId
    startTime = $startTime.ToString("o")
    configuration = @{
        targetRPS = $RPS
        actualRPS = 0
        payloadSize = $PayloadSize
        endpoints = $Endpoints
        tenants = $TenantIds
        duration = $Duration
    }
    results = @{
        totalRequests = 0
        successfulRequests = 0
        failedRequests = 0
        errorRate = 0
        avgLatencyMs = 0
        p50LatencyMs = 0
        p95LatencyMs = 0
        p99LatencyMs = 0
        totalBytesIn = 0
        totalBytesOut = 0
    }
    rateLimitBypass = @{
        wasActivated = $false
        activatedAt = $null
        autoResetAt = $null
    }
}

Write-ColorOutput "[1/6] Logging in..." "Yellow"
$loginBody = @{
    email = $Username
    password = $Password
} | ConvertTo-Json

try {
    $loginResponse = Invoke-RestMethod -Uri "$CpanelUrl/cpanel/api/auth/login" `
        -Method POST `
        -ContentType "application/json" `
        -Body $loginBody `
        -TimeoutSec 10

    if ($loginResponse.token) {
        $token = $loginResponse.token
        Write-ColorOutput "      Login successful" "Green"
    } else {
        throw "No token received"
    }
} catch {
    Write-ColorOutput "      Login failed: $_" "Red"
    exit 1
}

$headers = @{
    "Authorization" = "Bearer $token"
    "Content-Type" = "application/json"
}

Write-ColorOutput "[2/6] Enabling rate limit bypass..." "Yellow"
$bypassBody = @{
    bypass = $true
    durationMinutes = $BypassDurationMinutes
} | ConvertTo-Json

try {
    $bypassResponse = Invoke-RestMethod -Uri "$CpanelUrl/cpanel/api/traffic/config" `
        -Method PUT `
        -Headers $headers `
        -ContentType "application/json" `
        -Body $bypassBody `
        -TimeoutSec 10

    if ($bypassResponse.success) {
        $results.rateLimitBypass.wasActivated = $true
        $results.rateLimitBypass.activatedAt = (Get-Date).ToString("o")
        $results.rateLimitBypass.autoResetAt = (Get-Date).AddMinutes($BypassDurationMinutes).ToString("o")
        Write-ColorOutput "      Rate limit bypass enabled for $BypassDurationMinutes minutes" "Green"
    }
} catch {
    Write-ColorOutput "      Warning: Could not enable bypass (may already be disabled): $_" "Yellow"
}

$latencies = [System.Collections.ArrayList]::new()
$bytesInTotal = 0
$bytesOutTotal = 0
$successCount = 0
$failCount = 0
$requestCount = 0
$startTestTime = Get-Date
$delayMs = [Math]::Max(1, [Math]::Floor(1000 / $RPS))

Write-ColorOutput "[3/6] Starting traffic test..." "Yellow"
Write-ColorOutput "      Target: $RPS RPS for $Duration seconds" "White"
Write-ColorOutput "      Endpoints: $($Endpoints -join ', ')" "White"
Write-ColorOutput "      Tenants: $($TenantIds -join ', ')" "White"
Write-ColorOutput ""

if ($WatchMetrics) {
    Write-ColorOutput "      Streaming metrics in real-time (Ctrl+C to stop)..." "Cyan"
    $metricsJob = Start-Job -ScriptBlock {
        param($CpanelUrl, $headers, $token)
        $localHeaders = @{
            "Authorization" = "Bearer $token"
        }
        try {
            $response = Invoke-WebRequest -Uri "$CpanelUrl/cpanel/api/metrics/realtime" `
                -Method GET `
                -Headers $localHeaders `
                -ContentType "text/event-stream" `
                -TimeoutSec 30 `
                -UseBasicParsing

            $reader = [System.IO.StreamReader]::new($response.Content)
            while (-not $reader.EndOfStream) {
                $line = $reader.ReadLine()
                if ($line -match "^data:\s*(.+)") {
                    $json = $Matches[1] | ConvertFrom-Json
                    Write-Host "      [METRICS] RPS: $($json.requestsPerSecond) | Total: $($json.totalRequests) | Latency: $($json.averageLatencyMs)ms" -ForegroundColor Cyan
                }
            }
        } catch {
        }
    } -ArgumentList $CpanelUrl, $headers, $token
}

$endTestTime = $startTestTime.AddSeconds($Duration)
$random = New-Object System.Random

while ((Get-Date) -lt $endTestTime) {
    $endpoint = $Endpoints[$random.Next($Endpoints.Count)]
    $tenantId = $TenantIds[$random.Next($TenantIds.Count)]

    $body = @{
        batchId = [guid]::NewGuid().ToString("N")
        source = "traffic_test"
        dataPoints = @()
    }

    $numPoints = [Math]::Max(1, [Math]::Floor($PayloadSize / 100))
    for ($i = 0; $i -lt $numPoints; $i++) {
        $body.dataPoints += @{
            metric = "test_metric_$($random.Next(1, 100))"
            value = $random.NextDouble() * 100
            tags = @{ host = "test_host"; instance = $random.Next(1, 10) }
            timestamp = (Get-Date).ToString("o")
        }
    }

    $requestStart = Get-Date
    $bytesIn = [System.Text.Encoding]::UTF8.GetByteCount(($body | ConvertTo-Json -Compress))

    try {
        if ($endpoint -eq "/api/health") {
            $response = Invoke-RestMethod -Uri "$ApiBaseUrl$endpoint" `
                -Method GET `
                -Headers $headers `
                -TimeoutSec 5
            $bytesOut = [System.Text.Encoding]::UTF8.GetByteCount(($response | ConvertTo-Json -Compress))
        } else {
            $response = Invoke-RestMethod -Uri "$ApiBaseUrl$endpoint/$tenantId" `
                -Method POST `
                -Headers $headers `
                -Body ($body | ConvertTo-Json -Compress) `
                -TimeoutSec 5
            $bytesOut = [System.Text.Encoding]::UTF8.GetByteCount(($response | ConvertTo-Json -Compress))
        }

        $requestEnd = Get-Date
        $latencyMs = ($requestEnd - $requestStart).TotalMilliseconds

        [void]$latencies.Add($latencyMs)
        $bytesInTotal += $bytesIn
        $bytesOutTotal += $bytesOut
        $successCount++
        $requestCount++
    } catch {
        $requestEnd = Get-Date
        $latencyMs = ($requestEnd - $requestStart).TotalMilliseconds
        [void]$latencies.Add($latencyMs)
        $failCount++
        $requestCount++
    }

    $progress = [Math]::Min(100, [Math]::Floor(((Get-Date) - $startTestTime).TotalSeconds / $Duration * 100))
    if ($requestCount % 10 -eq 0) {
        Write-Progress -Activity "Traffic Test" -Status "Running... $progress%" -PercentComplete $progress
    }

    Start-Sleep -Milliseconds $delayMs
}

Write-Progress -Activity "Traffic Test" -Completed

if ($WatchMetrics -and $metricsJob) {
    Stop-Job $metricsJob -ErrorAction SilentlyContinue
    Remove-Job $metricsJob -Force -ErrorAction SilentlyContinue
}

Write-ColorOutput ""
Write-ColorOutput "[4/6] Calculating results..." "Yellow"

$endTime = Get-Date
$actualDuration = ($endTime - $startTestTime).TotalSeconds
$results.startTime = $startTime.ToString("o")
$results.endTime = $endTime.ToString("o")
$results.configuration.actualRPS = [Math]::Round($requestCount / $actualDuration, 2)

if ($latencies.Count -gt 0) {
    $sortedLatencies = $latencies | Sort-Object
    $results.results.avgLatencyMs = [Math]::Round(($latencies | Measure-Object -Average).Average, 2)
    $results.results.p50LatencyMs = [Math]::Round($sortedLatencies[[Math]::Floor($sortedLatencies.Count * 0.5)], 2)
    $results.results.p95LatencyMs = [Math]::Round($sortedLatencies[[Math]::Floor($sortedLatencies.Count * 0.95)], 2)
    $results.results.p99LatencyMs = [Math]::Round($sortedLatencies[[Math]::Floor($sortedLatencies.Count * 0.99)], 2)
}

$results.results.totalRequests = $requestCount
$results.results.successfulRequests = $successCount
$results.results.failedRequests = $failCount
$results.results.errorRate = [Math]::Round($failCount / $requestCount, 4)
$results.results.totalBytesIn = $bytesInTotal
$results.results.totalBytesOut = $bytesOutTotal

Write-ColorOutput "[5/6] Disabling rate limit bypass..." "Yellow"
try {
    $disableBody = @{
        bypass = $false
    } | ConvertTo-Json

    Invoke-RestMethod -Uri "$CpanelUrl/cpanel/api/traffic/config" `
        -Method PUT `
        -Headers $headers `
        -ContentType "application/json" `
        -Body $disableBody `
        -TimeoutSec 10 | Out-Null

    Write-ColorOutput "      Rate limit bypass disabled" "Green"
} catch {
    Write-ColorOutput "      Warning: Could not disable bypass: $_" "Yellow"
}

Write-ColorOutput "[6/6] Generating report..." "Yellow"
Write-ColorOutput ""
Write-ColorOutput "========================================" "Cyan"
Write-ColorOutput "              TEST RESULTS" "Cyan"
Write-ColorOutput "========================================" "Cyan"
Write-ColorOutput ""
Write-ColorOutput "Test ID:      $($results.testId)" "White"
Write-ColorOutput "Duration:     $([Math]::Round($actualDuration, 2)) seconds" "White"
Write-ColorOutput ""
Write-ColorOutput "Configuration:" "Yellow"
Write-ColorOutput "  Target RPS:  $($results.configuration.targetRPS)" "White"
Write-ColorOutput "  Actual RPS:  $($results.configuration.actualRPS)" "White"
Write-ColorOutput "  Payload:     $($results.configuration.payloadSize) bytes" "White"
Write-ColorOutput ""
Write-ColorOutput "Requests:" "Yellow"
Write-ColorOutput "  Total:       $($results.results.totalRequests)" "White"
Write-ColorOutput "  Successful:  $($results.results.successfulRequests)" "Green"
Write-ColorOutput "  Failed:      $($results.results.failedRequests)" $(if ($failCount -gt 0) { "Red" } else { "Green" })
Write-ColorOutput "  Error Rate:  $([Math]::Round($results.results.errorRate * 100, 2))%" "White"
Write-ColorOutput ""
Write-ColorOutput "Latency:" "Yellow"
Write-ColorOutput "  Average:     $($results.results.avgLatencyMs) ms" "White"
Write-ColorOutput "  P50:         $($results.results.p50LatencyMs) ms" "White"
Write-ColorOutput "  P95:         $($results.results.p95LatencyMs) ms" "White"
Write-ColorOutput "  P99:         $($results.results.p99LatencyMs) ms" "White"
Write-ColorOutput ""
Write-ColorOutput "Data Transfer:" "Yellow"
Write-ColorOutput "  Bytes In:    $([Math]::Round($results.results.totalBytesIn / 1MB, 2)) MB" "White"
Write-ColorOutput "  Bytes Out:   $([Math]::Round($results.results.totalBytesOut / 1MB, 2)) MB" "White"
Write-ColorOutput ""

if (-not [string]::IsNullOrEmpty($OutputFile)) {
    $outputPath = $OutputFile
    if (-not ([System.IO.Path]::IsPathRooted($outputPath))) {
        $outputPath = Join-Path $PWD $outputPath
    }

    $results | ConvertTo-Json -Depth 10 | Set-Content -Path $outputPath -Encoding UTF8
    Write-ColorOutput "Results saved to: $outputPath" "Green"
}

Write-ColorOutput ""
Write-ColorOutput "Test completed successfully!" "Green"
Write-ColorOutput ""

return $results
