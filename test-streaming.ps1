param(
    [ValidateSet("WebSocket", "SSE", "Both")]
    [string]$Test = "Both"
)

$ErrorActionPreference = "Continue"
$BaseUrl = "http://localhost:8080"
$WsUrl = "ws://localhost:8080/ws/echo"
$SseUrl = "http://localhost:8080/sse/events"

function Test-WebSocket {
    Write-Host "`n========== TESTING WEBSOCKET ==========" -ForegroundColor Cyan
    
    try {
        $socket = New-Object System.Net.WebSockets.ClientWebSocket
        $ct = [Threading.CancellationToken]::None
        
        Write-Host "[WS] Connecting to $WsUrl..."
        $connectTask = $socket.ConnectAsync($WsUrl, $ct)
        $timeout = 10
        $completed = $connectTask.Wait($timeout * 1000)
        
        if (-not $completed -or $socket.State -ne 'Open') {
            Write-Host "[WS] ERROR: Could not connect. State: $($socket.State)" -ForegroundColor Red
            return $false
        }
        
        Write-Host "[WS] Connected! State: $($socket.State)" -ForegroundColor Green
        
        Write-Host "[WS] Sending message: 'Hello WebSocket Server!'"
        $message = "Hello WebSocket Server!"
        $bytes = [Text.Encoding]::UTF8.GetBytes($message)
        $segment = [ArraySegment[byte]]::new($bytes)
        $sendTask = $socket.SendAsync($segment, 'Text', $true, $ct)
        $sendTask.Wait(5000)
        Write-Host "[WS] Message sent." -ForegroundColor Green
        
        Write-Host "[WS] Waiting for response..."
        $buffer = [byte[]]::new(4096)
        $segment = [ArraySegment[byte]]::new($buffer)
        $receiveTask = $socket.ReceiveAsync($segment, $ct)
        $completed = $receiveTask.Wait(10000)
        
        if ($completed -and $receiveTask.Result.Count -gt 0) {
            $response = [Text.Encoding]::UTF8.GetString($buffer, 0, $receiveTask.Result.Count)
            Write-Host "[WS] Received: $response" -ForegroundColor Green
        } else {
            Write-Host "[WS] No response received within timeout" -ForegroundColor Yellow
        }
        
        Write-Host "[WS] Closing connection..."
        $closeTask = $socket.CloseAsync('NormalClosure', "Test complete", $ct)
        $closeTask.Wait(5000)
        
        Write-Host "[WS] Connection closed." -ForegroundColor Green
        return $true
    }
    catch {
        Write-Host "[WS] ERROR: $($_.Exception.Message)" -ForegroundColor Red
        return $false
    }
}

function Test-SSE {
    Write-Host "`n========== TESTING SSE ==========" -ForegroundColor Cyan
    
    try {
        Write-Host "[SSE] Connecting to $SseUrl..."
        
        $response = Invoke-WebRequest -Uri $SseUrl -Method GET -TimeoutSec 10 -ErrorAction SilentlyContinue
        
        if ($response) {
            Write-Host "[SSE] Connected! Status: $($response.StatusCode)" -ForegroundColor Green
            Write-Host "[SSE] Content-Type: $($response.Headers.'Content-Type')"
            
            if ($response.Content) {
                Write-Host "[SSE] Response content (first 500 chars):"
                Write-Host $response.Content.Substring(0, [Math]::Min(500, $response.Content.Length)) -ForegroundColor Yellow
            }
            
            return $true
        }
        
        Write-Host "[SSE] ERROR: No response received" -ForegroundColor Red
        return $false
    }
    catch {
        Write-Host "[SSE] ERROR: $($_.Exception.Message)" -ForegroundColor Red
        return $false
    }
}

Write-Host "======================================" -ForegroundColor Magenta
Write-Host "   FastApi NetCore Streaming Tests    " -ForegroundColor Magenta
Write-Host "======================================" -ForegroundColor Magenta
Write-Host ""

$wsResult = $false
$sseResult = $false

if ($Test -eq "WebSocket" -or $Test -eq "Both") {
    $wsResult = Test-WebSocket
}

if ($Test -eq "SSE" -or $Test -eq "Both") {
    $sseResult = Test-SSE
}

Write-Host "`n========== TEST SUMMARY ==========" -ForegroundColor Magenta
Write-Host "WebSocket Test: $(if ($wsResult) { 'PASSED' } else { 'FAILED' })" -ForegroundColor $(if ($wsResult) { 'Green' } else { 'Red' })
Write-Host "SSE Test: $(if ($sseResult) { 'PASSED' } else { 'FAILED' })" -ForegroundColor $(if ($sseResult) { 'Green' } else { 'Red' })
Write-Host "==================================`n"
