param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root "ExplorerBridge\ExplorerBridge.csproj"
$output = Join-Path $root "artifacts\ExplorerBridge-$Configuration-$Runtime"
$selfContainedValue = if ($SelfContained.IsPresent) { "true" } else { "false" }

$publishArgs = @(
    "publish",
    $project,
    "--configuration",
    $Configuration,
    "--runtime",
    $Runtime,
    "--self-contained",
    $selfContainedValue,
    "--output",
    $output,
    "--nologo"
)

Write-Host "Publishing ExplorerBridge to $output"
& dotnet @publishArgs

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host ""
Write-Host "Done. Start ExplorerBridge from:"
Write-Host (Join-Path $output "ExplorerBridge.exe")
