$token = Invoke-RestMethod -Uri 'http://localhost:15100/cpanel/api/auth/login' -Method POST -ContentType 'application/json' -Body (@{email='admin@cpanel.local';password='admin123'} | ConvertTo-Json) | Select-Object -ExpandProperty token

$config = Invoke-RestMethod -Uri 'http://localhost:15100/cpanel/api/traffic/config' -Method GET -Headers @{'Authorization'="Bearer $token"}

Write-Host "Rate Limit Bypassed: $($config.rateLimitBypassed)"

$metrics = Invoke-RestMethod -Uri 'http://localhost:15100/cpanel/api/metrics/realtime' -Method GET -Headers @{'Authorization'="Bearer $token"} -TimeoutSec 3

Write-Host "Metrics snapshot received"
Write-Host "Total Requests: $($metrics.totalRequests)"
Write-Host "Requests Per Second: $($metrics.requestsPerSecond)"
