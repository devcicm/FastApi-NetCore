# CPanel E2E Test Runner
# This script starts the API server and CPanel, runs tests, and stops the servers

param(
    [string]$ApiPort = "15099",
    [string]$CpanelPort = "15100",
    [int]$WaitSeconds = 5
)

$ErrorActionPreference = "Stop"

Write-Host "=== CPanel E2E Test Runner ===" -ForegroundColor Cyan
Write-Host ""

# Check if ports are available
$apiInUse = Test-NetConnection -ComputerName localhost -Port $ApiPort -WarningAction SilentlyContinue | Select-Object -ExpandProperty TcpTestSucceeded
$cpanelInUse = Test-NetConnection -ComputerName localhost -Port $CpanelPort -WarningAction SilentlyContinue | Select-Object -ExpandProperty TcpTestSucceeded

if ($apiInUse) {
    Write-Host "[INFO] API server already running on port $ApiPort" -ForegroundColor Yellow
} else {
    Write-Host "[INFO] Starting API server on port $ApiPort..." -ForegroundColor Yellow
    Start-Process -FilePath "dotnet" -ArgumentList "run", "--project", "FastApi NetCore.csproj" -WindowStyle Hidden
    Start-Sleep -Seconds 3
}

if ($cpanelInUse) {
    Write-Host "[INFO] CPanel already running on port $CpanelPort" -ForegroundColor Yellow
} else {
    Write-Host "[INFO] CPanel will start automatically with the API" -ForegroundColor Yellow
}

Write-Host "[INFO] Waiting $WaitSeconds seconds for servers to initialize..." -ForegroundColor Yellow
Start-Sleep -Seconds $WaitSeconds

# Check if Node.js is available
try {
    $nodeVersion = node --version 2>$null
    if ($nodeVersion) {
        Write-Host "[INFO] Node.js detected: $nodeVersion" -ForegroundColor Green

        # Check if playwright is installed
        $playwrightInstalled = Test-Path "node_modules\playwright" -ErrorAction SilentlyContinue
        if (-not $playwrightInstalled) {
            Write-Host "[INFO] Installing playwright..." -ForegroundColor Yellow
            npm install playwright
            npx playwright install chromium
        }

        Write-Host "[INFO] Running E2E tests..." -ForegroundColor Green
        node Tests/cpanel-tests.js
    }
} catch {
    Write-Host "[WARN] Node.js not found, skipping automated tests" -ForegroundColor Yellow
    Write-Host "[INFO] To run tests manually:" -ForegroundColor Cyan
    Write-Host "  1. Start the API: dotnet run --project FastApi NetCore.csproj" -ForegroundColor White
    Write-Host "  2. Open browser to http://localhost:$CpanelPort/cpanel/" -ForegroundColor White
    Write-Host "  3. Login with: admin@cpanel.local / admin123" -ForegroundColor White
}

Write-Host ""
Write-Host "=== Test Runner Complete ===" -ForegroundColor Cyan
