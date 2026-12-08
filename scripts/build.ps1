$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "MouseKeyb.csproj"

Write-Host "=== Compilando MouseKeyb (Debug e Release) ===" -ForegroundColor Cyan

Write-Host "[1/2] Debug..." -ForegroundColor Yellow
dotnet build --no-restore $project -c Debug
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "[2/2] Release..." -ForegroundColor Yellow
dotnet build --no-restore $project -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Compilação finalizada com sucesso!" -ForegroundColor Green
