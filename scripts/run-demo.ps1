<#
.SYNOPSIS
    One-command local build, test, and launch script for reviewers.
#>
param(
    [switch]$SkipTests,
    [string]$Url = "http://localhost:5000"
)

$ErrorActionPreference = "Stop"

Write-Host "=== Tunas Ridean Dynamics 365 Service Queue - Local Demo Launcher ===" -ForegroundColor Cyan

if (-not $SkipTests) {
    Write-Host "[1/2] Building solution & running automated tests..." -ForegroundColor Yellow
    dotnet test TunasRidean.ServiceQueue.sln -c Release --nologo --verbosity minimal
    if ($LASTEXITCODE -ne 0) { throw "Tests failed!" }
}

Write-Host "[2/2] Starting Local Dynamics 365 Runtime Host at $Url ..." -ForegroundColor Green
Write-Host "  Portal        : $Url"
Write-Host "  Security Gate : $Url/security-mobile.html"
Write-Host "  SA Console    : $Url/sa-console.html"
Write-Host "  Monitor TV #1 : $Url/tv-monitor.html?screen=1"
Write-Host "  Admin & KPI   : $Url/admin-dashboard.html"
Write-Host "  Health Check  : $Url/health"
Write-Host "  Swagger API   : $Url/swagger"

dotnet run --project src/TunasRidean.ServiceQueue.Host/TunasRidean.ServiceQueue.Host.csproj --urls $Url
