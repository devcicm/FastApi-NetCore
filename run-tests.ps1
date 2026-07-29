param(
    [int]$WaitSeconds = 8
)

$ErrorActionPreference = "Continue"

$ProjectDir = "C:\Users\Carlos Ivan\source\repos\FastApi NetCore"
$BinDir = Join-Path $ProjectDir "bin\Debug\net8.0"
$ServerPort = 15099
$ServerIp = "127.0.0.1"
$BaseUrl = "http://${ServerIp}:${ServerPort}"

Write-Host "======================================" -ForegroundColor Magenta
Write-Host "   FastApi NetCore Test Runner       " -ForegroundColor Magenta
Write-Host "======================================" -ForegroundColor Magenta

$env:ASPNETCORE_ENVIRONMENT = "Development"

Write-Host "`n[1/4] Building project..." -ForegroundColor Cyan
dotnet build -c Debug

Write-Host "`n[2/4] Copying appsettings.json..."
Copy-Item -Path (Join-Path $ProjectDir "appsettings.json") -Destination $BinDir -Force

Write-Host "`n[3/4] Starting server on port $ServerPort..."
$serverJob = Start-Job -ScriptBlock {
    param($ProjectDir, $BinDir)

    Set-Location $BinDir
    $env:ASPNETCORE_ENVIRONMENT = "Development"

    & dotnet run --project "$ProjectDir\FastApi NetCore.csproj" 2>&1
} -ArgumentList $ProjectDir, $BinDir

Write-Host "Waiting $WaitSeconds seconds for server to initialize..."
Start-Sleep -Seconds $WaitSeconds

Write-Host "`n[4/4] Testing endpoints...`n" -ForegroundColor Cyan

$httpSuccess = $false
$wsSuccess = $false
$sseSuccess = $false

Write-Host "========================================" -ForegroundColor Yellow
Write-Host "       TESTING HTTP (GET /hello)" -ForegroundColor Yellow
Write-Host "========================================" -ForegroundColor Yellow

try {
    $headers = @{
        "User-Agent" = "TestClient/1.0"
    }
    $helloRequest = Invoke-WebRequest -Uri "$BaseUrl/hello" -Method GET -TimeoutSec 5 -Headers $headers
    Write-Host "[HTTP GET /hello] Status: $($helloRequest.StatusCode)" -ForegroundColor Green
    Write-Host "[HTTP GET /hello] Content: $($helloRequest.Content.Substring(0, [Math]::Min(200, $helloRequest.Content.Length)))"
    $httpSuccess = $true
} catch {
    Write-Host "[HTTP GET /hello] Error: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host "`n========================================" -ForegroundColor Yellow
Write-Host "       TESTING WEBSOCKET (ws://${ServerIp}:${ServerPort}/ws/echo)" -ForegroundColor Yellow
Write-Host "========================================" -ForegroundColor Yellow

try {
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    $ct = [Threading.CancellationToken]::None
    $wsUri = [System.Uri]::new("ws://${ServerIp}:${ServerPort}/ws/echo")

    Write-Host "[WS] Connecting to $wsUri..."
    $connectTask = $socket.ConnectAsync($wsUri, $ct)
    $completed = $connectTask.Wait(10000)

    if ($completed -and $socket.State -eq 'Open') {
        Write-Host "[WS] Connected! State: $($socket.State)" -ForegroundColor Green

        $message = "Hello FastApi!"
        $bytes = [Text.Encoding]::UTF8.GetBytes($message)
        $segment = [ArraySegment[byte]]::new($bytes)
        $socket.SendAsync($segment, 'Text', $true, $ct).Wait(5000)
        Write-Host "[WS] Sent: $message"

        $buffer = [byte[]]::new(8192)
        $segment = [ArraySegment[byte]]::new($buffer)
        $receiveTask = $socket.ReceiveAsync($segment, $ct)
        if ($receiveTask.Wait(10000)) {
            $response = [Text.Encoding]::UTF8.GetString($buffer, 0, $receiveTask.Result.Count)
            Write-Host "[WS] Received: $response" -ForegroundColor Green
            $wsSuccess = $true
        } else {
            Write-Host "[WS] Receive timeout" -ForegroundColor Yellow
        }

        $socket.CloseAsync('NormalClosure', "Done", $ct).Wait(5000)
    } else {
        Write-Host "[WS] Connection failed. State: $($socket.State)" -ForegroundColor Red
    }
    $socket.Dispose()
}
catch {
    Write-Host "[WS] Error: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host "`n========================================" -ForegroundColor Yellow
Write-Host "       TESTING SSE (${BaseUrl}/sse/events)" -ForegroundColor Yellow
Write-Host "========================================" -ForegroundColor Yellow

try {
    $headers = @{ "User-Agent" = "TestClient/1.0" }
    $sseRequest = Invoke-WebRequest -Uri "${BaseUrl}/sse/events" -Method GET -TimeoutSec 10 -Headers $headers
    Write-Host "[SSE] Status: $($sseRequest.StatusCode)" -ForegroundColor Green
    Write-Host "[SSE] Content-Type: $($sseRequest.Headers.'Content-Type')"
    if ($sseRequest.Content) {
        Write-Host "[SSE] Content (first 300 chars):"
        Write-Host $sseRequest.Content.Substring(0, [Math]::Min(300, $sseRequest.Content.Length)) -ForegroundColor Yellow
    }
    $sseSuccess = $true
}
catch {
    Write-Host "[SSE] Error: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host "`n========================================" -ForegroundColor Magenta
Write-Host "              TEST SUMMARY              " -ForegroundColor Magenta
Write-Host "========================================" -ForegroundColor Magenta
Write-Host "HTTP GET /hello: $(if ($httpSuccess) { 'PASS' } else { 'FAIL' })" -ForegroundColor $(if ($httpSuccess) { 'Green' } else { 'Red' })
Write-Host "WebSocket:       $(if ($wsSuccess) { 'PASS' } else { 'FAIL' })" -ForegroundColor $(if ($wsSuccess) { 'Green' } else { 'Red' })
Write-Host "SSE:            $(if ($sseSuccess) { 'PASS' } else { 'FAIL' })" -ForegroundColor $(if ($sseSuccess) { 'Green' } else { 'Red' })
Write-Host "========================================`n" -ForegroundColor Magenta

Write-Host "Stopping server job..."
Stop-Job -Job $serverJob -ErrorAction SilentlyContinue
Remove-Job -Job $serverJob -Force -ErrorAction SilentlyContinue

if ($httpSuccess) {
    Write-Host "HTTP endpoint PASSED!" -ForegroundColor Green
    if ($wsSuccess -and $sseSuccess) {
        Write-Host "All tests PASSED!" -ForegroundColor Green
        exit 0
    } else {
        Write-Host "Some streaming tests FAILED (but HTTP worked)" -ForegroundColor Yellow
        exit 1
    }
} else {
    Write-Host "HTTP test FAILED" -ForegroundColor Red
    exit 1
}
