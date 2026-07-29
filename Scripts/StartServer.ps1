param(
    [string]$Config = "appsettings.json"
)

$ErrorActionPreference = "Continue"

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$ProjectDir = $ScriptDir
$BinDir = Join-Path $ProjectDir "bin\Debug\net8.0"
$LogFile = Join-Path $ScriptDir "server.log"
$ErrorLogFile = Join-Path $ScriptDir "server_error.log"

if (-not (Test-Path $BinDir)) {
    Write-Host "[INFO] Building project..."
    dotnet build -c Debug
}

Write-Host "[INFO] Copying appsettings.json to bin directory..."
Copy-Item -Path (Join-Path $ProjectDir $Config) -Destination $BinDir -Force -ErrorAction SilentlyContinue
Copy-Item -Path (Join-Path $ProjectDir "appsettings.json") -Destination $BinDir -Force

$env:ASPNETCORE_ENVIRONMENT = "Development"

Write-Host "[INFO] Starting FastApi NetCore server..."
Write-Host "[INFO] Log file: $LogFile"
Write-Host "[INFO] Press Ctrl+C to stop server"

$Job = Start-Job -ScriptBlock {
    param($BinDir, $LogFile, $ErrorLogFile, $env)
    
    Set-Location $BinDir
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    
    $process = Start-Process -FilePath "dotnet" -ArgumentList "exec", "FastApi NetCore.dll" -WorkingDirectory $BinDir -PassThru -NoNewWindow -RedirectStandardOutput $LogFile -RedirectStandardError $ErrorLogFile
    
    $process | Wait-Process -Timeout 300
    
    return $process.ExitCode
} -ArgumentList $BinDir, $LogFile, $ErrorLogFile, $env:ASPNETCORE_ENVIRONMENT

Write-Host "[INFO] Server started in background (Job ID: $($Job.Id))"
Write-Host "[INFO] Waiting 3 seconds for server to initialize..."
Start-Sleep -Seconds 3

if (Test-Path $LogFile) {
    Write-Host "`n========== SERVER OUTPUT =========="
    Get-Content $LogFile | Select-Object -First 50
    Write-Host "==================================`n"
}

Write-Host "[INFO] Server is running. You can test the endpoints now."
Write-Host "[INFO] WebSocket endpoint: ws://localhost:8080/ws/echo"
Write-Host "[INFO] SSE endpoint: http://localhost:8080/sse/events"
Write-Host "`nTo stop server: Stop-Job -Id $($Job.Id) ; Remove-Job -Id $($Job.Id)"
