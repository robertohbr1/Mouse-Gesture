$root = Split-Path -Parent $PSScriptRoot
$testProject = Join-Path $root "MouseKeyb.Tests\MouseKeyb.Tests.csproj"

Write-Host "=== Executando testes unitários do MouseKeyb ===" -ForegroundColor Cyan
dotnet test --no-restore $testProject --verbosity normal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Todos os testes passaram!" -ForegroundColor Green
