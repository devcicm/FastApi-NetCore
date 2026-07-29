$body = @{email='admin@cpanel.local';password='admin123'} | ConvertTo-Json
$login = Invoke-RestMethod -Uri 'http://localhost:15100/cpanel/api/auth/login' -Method POST -ContentType 'application/json' -Body $body -TimeoutSec 5
$token = $login.token
Write-Host "Token obtained: $($token.Substring(0, [Math]::Min(20, $token.Length)))..."

$ingestBody = @{
    batchId = [guid]::NewGuid().ToString("N")
    source = "test"
    dataPoints = @(
        @{
            metric = "test.metric"
            value = 123.45
            tags = @{ host = "test"; instance = 1 }
            timestamp = (Get-Date).ToString("o")
        }
    )
} | ConvertTo-Json

Write-Host "Sending ingest request..."
try {
    $r = Invoke-RestMethod -Uri "http://localhost:15100/cpanel/api/ingest/tenant_001" -Method POST -Headers @{"Authorization"="Bearer $token"} -ContentType 'application/json' -Body $ingestBody -TimeoutSec 5
    Write-Host "SUCCESS: $($r | ConvertTo-Json)"
} catch {
    Write-Host "ERROR: $($_.Exception.Message)"
    Write-Host "Response: $($_.Exception.Response)"
}
