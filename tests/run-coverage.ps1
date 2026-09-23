param(
    [string]$Configuration = "Debug",
    [int]$MinLineCoverage = 55,
    [switch]$SkipThresholds = $false
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot

$outDir = Join-Path $RepoRoot "tests/CoverageResults"
if (Test-Path -LiteralPath $outDir) { Remove-Item -Recurse -Force $outDir }
New-Item -ItemType Directory -Path $outDir | Out-Null

$testProjects = @(
    "tests/CleverSys.Domain.Tests/CleverSys.Domain.Tests.csproj",
    "tests/CleverSys.ComponentTests/CleverSys.ComponentTests.csproj",
    "tests/CleverSys.IntegrationTests/CleverSys.IntegrationTests.csproj",
    "tests/CleverSys.ArchitectureTests/CleverSys.ArchitectureTests.csproj"
)

$resultsFiles = @()
foreach ($proj in $testProjects) {
    $name = [IO.Path]::GetFileNameWithoutExtension($proj)
    $projOut = Join-Path $outDir $name
    Write-Host "=== Collecting coverage: $name ===" -ForegroundColor Cyan
    dotnet test (Join-Path $RepoRoot $proj) `
        -c $Configuration `
        --collect:"XPlat Code Coverage" `
        --results-directory $projOut
    if ($LASTEXITCODE -ne 0) { throw "Tests failed for $name" }

    $cobertura = Get-ChildItem -Path $projOut -Recurse -Filter "coverage.cobertura.xml" | Select-Object -First 1
    if ($cobertura) { $resultsFiles += $cobertura.FullName }
}

if ($resultsFiles.Count -eq 0) {
    throw "No coverage results produced. Ensure coverlet.collector is referenced in each test project."
}

Write-Host "`n=== Merging coverage ===" -ForegroundColor Cyan
$mergeTarget = Join-Path $outDir "merged/coverage.cobertura.xml"
& reportgenerator `
    "-reports:$($resultsFiles -join ";")" `
    "-targetdir:$outDir/report" `
    "-reporttypes:Html;Cobertura" `
    "-assemblyfilters:-xunit*;-FluentAssertions*;-Moq*;+CleverSys*" `
    "-classfilters:-*TestFixture*;-*Tests*;-*Migrations*"

if ($LASTEXITCODE -ne 0) { throw "ReportGenerator failed" }

$mergedDir = Split-Path -Parent $mergeTarget
if (-not (Test-Path -LiteralPath $mergedDir)) { New-Item -ItemType Directory -Path $mergedDir | Out-Null }
Copy-Item (Join-Path $outDir "report/Cobertura.xml") $mergeTarget -Force

Write-Host "`n=== Coverage summary ===" -ForegroundColor Cyan
[xml]$xml = Get-Content -Raw $mergeTarget
$totalLines = [math]::Round([double]$xml.coverage.'line-rate' * 100, 1)
$totalBranch = [math]::Round([double]$xml.coverage.'branch-rate' * 100, 1)
Write-Host ("Line coverage : {0}%" -f $totalLines)
Write-Host ("Branch coverage: {0}%" -f $totalBranch)

if (-not $SkipThresholds) {
    if ($totalLines -lt $MinLineCoverage) {
        throw "Line coverage $totalLines% is below the minimum $MinLineCoverage%"
    }
    Write-Host ("Coverage thresholds PASSED (min $MinLineCoverage%).") -ForegroundColor Green
}
else {
    Write-Host "Threshold check skipped (-SkipThresholds)." -ForegroundColor Yellow
}