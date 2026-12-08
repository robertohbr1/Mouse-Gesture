$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "MouseKeyb.csproj"

dotnet run --no-restore --project $project
