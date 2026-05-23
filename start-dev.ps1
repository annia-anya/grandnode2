# Start GrandNode development environment
# Usage: .\start-dev.ps1 [-SkipMongo] [-SkipVue]
param(
    [switch]$SkipMongo,
    [switch]$SkipVue
)

$Root = $PSScriptRoot

# Refresh PATH so dotnet is available in the current session
$env:PATH = [System.Environment]::GetEnvironmentVariable("PATH", "Machine") + ";" + [System.Environment]::GetEnvironmentVariable("PATH", "User")

# Start MongoDB
if (-not $SkipMongo) {
    Write-Host "Starting MongoDB..." -ForegroundColor Cyan
    podman compose up -d mongodb
}

# Start Vue dev server in a new window
if (-not $SkipVue) {
    Write-Host "Starting Vue app..." -ForegroundColor Cyan
    $vueApp = Join-Path $Root "src\Web\Grand.Web\vueapp"
    Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$vueApp'; npm install --silent; npm run serve"
}

# Start .NET app
Write-Host "Starting .NET app at https://localhost:5001 ..." -ForegroundColor Cyan
$webProject = Join-Path $Root "src\Web\Grand.Web"
Set-Location $webProject
dotnet run --launch-profile Kestrel
