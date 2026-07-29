$token = Invoke-RestMethod -Uri 'http://localhost:15100/cpanel/api/auth/login' -Method POST -ContentType 'application/json' -Body (@{email='admin@cpanel.local';password='admin123'} | ConvertTo-Json) | Select-Object -ExpandProperty token

Write-Host "Token obtained: $token"

$bypass = Invoke-RestMethod -Uri 'http://localhost:15100/cpanel/api/traffic/config' -Method PUT -Headers @{'Authorization'="Bearer $token"} -ContentType 'application/json' -Body (@{bypass=$true;durationMinutes=10} | ConvertTo-Json)

Write-Host "Bypass enabled"

for($i=0; $i -lt 10; $i++) {
    $body = @{
        batchId = [guid]::NewGuid().ToString("N")
        source = 'traffic_test'
        dataPoints = @(
            @{
                metric = "cpu_usage"
                value = Get-Random -Minimum 10 -Maximum 90
                timestamp = (Get-Date).ToString("o")
            }
        )
    }
    try {
        $result = Invoke-RestMethod -Uri "http://localhost:15100/cpanel/api/ingest/tenant_001" -Method POST -ContentType 'application/json' -Body ($body | ConvertTo-Json) -TimeoutSec 5
        Write-Host "Request $i : $($result.success) - Batch: $($result.batchId)"
    } catch {
        Write-Host "Request $i FAILED: $_"
    }
}

Write-Host "Test completed"
