$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "MouseKeyb.csproj"
$profile = Join-Path $root "Properties\PublishProfiles\Release-win-x64.pubxml"

Write-Host "=== Publicando MouseKeyb (win-x64 Single-File) ===" -ForegroundColor Cyan
dotnet publish --no-restore $project -c Release -p:PublishProfile=$profile
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Publicação concluída em bin/Release/net10.0-windows/win-x64/publish/" -ForegroundColor Green
