<#
.SYNOPSIS
    Power Platform ALM script: Build net462 Plugins, Pack Dataverse Solution, and Deploy via pac CLI.
.EXAMPLE
    .\scripts\deploy-d365.ps1 -EnvironmentUrl "https://org.crm5.dynamics.com" -PackageType Unmanaged
#>
param(
    [Parameter(Mandatory = $false)]
    [string]$EnvironmentUrl,

    [ValidateSet("Unmanaged", "Managed")]
    [string]$PackageType = "Unmanaged",

    [switch]$PackOnly
)

$ErrorActionPreference = "Stop"

Write-Host "=== Tunas Ridean Dynamics 365 ALM Pipeline ===" -ForegroundColor Cyan

Write-Host "[1/4] Building Strong-Name Signed Dataverse Plugins (net462)..." -ForegroundColor Yellow
dotnet build src/TunasRidean.ServiceQueue.Plugins/TunasRidean.ServiceQueue.Plugins.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw "Plugin build failed!" }

Write-Host "[2/4] Syncing WebResources into unpacked Dataverse Solution..." -ForegroundColor Yellow
$wrSrc = "src/TunasRidean.ServiceQueue.WebResources"
$wrDst = "d365-solution/src/WebResources/tr_"
Copy-Item "$wrSrc/css/tr_theme.css" "$wrDst/css/tr_theme.css" -Force
Copy-Item "$wrSrc/js/tr_dataverse_client.js" "$wrDst/js/tr_dataverse_client.js" -Force
Copy-Item "$wrSrc/js/tr_servicequeue_form.js" "$wrDst/js/tr_servicequeue_form.js" -Force
Copy-Item "$wrSrc/index.html" "$wrDst/html/index.html" -Force
Copy-Item "$wrSrc/security-mobile.html" "$wrDst/html/security_mobile.html" -Force
Copy-Item "$wrSrc/sa-console.html" "$wrDst/html/sa_console.html" -Force
Copy-Item "$wrSrc/tv-monitor.html" "$wrDst/html/tv_monitor.html" -Force
Copy-Item "$wrSrc/admin-dashboard.html" "$wrDst/html/admin_dashboard.html" -Force

Write-Host "[3/4] Packing Dataverse Solution (Unmanaged & Managed ZIP)..." -ForegroundColor Yellow
pac solution pack --zipfile "d365-solution/dist/TunasRideanServiceQueue.zip" --folder "d365-solution/src" --packagetype Both --clobber
if ($LASTEXITCODE -ne 0) { throw "pac solution pack failed!" }

if ($PackOnly -or [string]::IsNullOrWhiteSpace($EnvironmentUrl)) {
    Write-Host "Pack complete. Pass -EnvironmentUrl to import into Dynamics 365." -ForegroundColor Green
    exit 0
}

$zipPath = if ($PackageType -eq "Managed") { "d365-solution/dist/TunasRideanServiceQueue_managed.zip" } else { "d365-solution/dist/TunasRideanServiceQueue.zip" }
Write-Host "[4/4] Authenticating & Importing $zipPath into $EnvironmentUrl ..." -ForegroundColor Yellow
pac auth create --environment $EnvironmentUrl
pac solution import --path $zipPath --activate-plugins --force-overwrite
pac solution publish

Write-Host "Deployment to $EnvironmentUrl completed successfully!" -ForegroundColor Green
