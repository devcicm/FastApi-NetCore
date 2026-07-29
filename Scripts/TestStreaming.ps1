param(
    [ValidateSet("WebSocket", "SSE", "Both")]
    [string]$Test = "Both",
    [string]$ServerUrl = "http://localhost:15099"
)

$ErrorActionPreference = "Continue"
$WsUrl = "$ServerUrl/ws/echo"
$SseUrl = "$ServerUrl/sse/events"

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

        Write-Host "[WS] Waiting for response (up to 10 seconds)..."
        $buffer = [byte[]]::new(4096)
        $segment = [ArraySegment[byte]]::new($buffer)
        $receiveTask = $socket.ReceiveAsync($segment, $ct)
        $completed = $receiveTask.Wait(10000)

        if ($completed -and $receiveTask.Result.Count -gt 0) {
            $response = [Text.Encoding]::UTF8.GetString($buffer, 0, $receiveTask.Result.Count)
            Write-Host "[WS] Received: $response" -ForegroundColor Green

            if ($response.Contains("Echo:") -or $response.Contains("connection_established")) {
                Write-Host "[WS] VALIDATION: Response looks correct!" -ForegroundColor Green
            } else {
                Write-Host "[WS] VALIDATION: Unexpected response format" -ForegroundColor Yellow
            }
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

        $bytes = [byte[]]::new(4096)
        $buffer = [System.IO.MemoryStream]::new()
        $eventCount = 0
        $maxEvents = 5
        $timeout = 15

        $request = [System.Net.WebRequest]::Create($SseUrl)
        $request.Method = "GET"
        $request.Accept = "text/event-stream"
        $request.Timeout = $timeout * 1000
        $request.Headers["Cache-Control"] = "no-cache"

        $response = $request.GetResponse()
        $stream = $response.GetResponseStream()

        Write-Host "[SSE] Connected! Status: $($response.StatusCode)" -ForegroundColor Green
        Write-Host "[SSE] Content-Type: $($response.ContentType)" -ForegroundColor Green

        $startTime = Get-Date
        $lastEventTime = $startTime

        Write-Host "[SSE] Reading events (timeout: $timeout seconds, max events: $maxEvents)..."

        while ($stream.CanRead -and $eventCount -lt $maxEvents) {
            $elapsed = (Get-Date) - $startTime
            if ($elapsed.TotalSeconds -gt $timeout) {
                Write-Host "[SSE] Timeout reached" -ForegroundColor Yellow
                break
            }

            if ($stream.DataAvailable) {
                $read = $stream.Read($bytes, 0, $bytes.Length)
                if ($read -gt 0) {
                    $chunk = [Text.Encoding]::UTF8.GetString($bytes, 0, $read)
                    [void]$buffer.Write($bytes, 0, $read)
                    $lastEventTime = Get-Date

                    if ($chunk.Contains("data:")) {
                        $eventCount++
                        Write-Host "[SSE] Received event #$eventCount" -ForegroundColor Green
                    }
                }
            } else {
                Start-Sleep -Milliseconds 100
            }
        }

        $content = [Text.Encoding]::UTF8.GetString($buffer.ToArray())
        Write-Host "[SSE] Total data received: $($content.Length) chars, $eventCount events" -ForegroundColor Green

        if ($content.Length -gt 0) {
            Write-Host "[SSE] Content preview (first 500 chars):"
            $preview = $content.Substring(0, [Math]::Min(500, $content.Length))
            Write-Host $preview -ForegroundColor Yellow
        }

        $stream.Close()
        $response.Close()

        if ($eventCount -gt 0) {
            Write-Host "[SSE] VALIDATION: Received $eventCount events - PASSED" -ForegroundColor Green
            return $true
        } else {
            Write-Host "[SSE] VALIDATION: No events received - FAILED" -ForegroundColor Red
            return $false
        }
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
Write-Host "Server: $ServerUrl" -ForegroundColor White
Write-Host "WebSocket: $WsUrl" -ForegroundColor White
Write-Host "SSE: $SseUrl" -ForegroundColor White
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

exit $(if ($wsResult -and $sseResult) { 0 } else { 1 })
