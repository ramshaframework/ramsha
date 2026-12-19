param(
    [Parameter(Position = 0)]
    [string]$Scope = "all",

    [string]$Configuration = "Release",

    [string]$Filter = ""
)

$ErrorActionPreference = "Stop"
$testsRoot = Split-Path -Parent $MyInvocation.MyCommand.Path

switch ($Scope.ToLowerInvariant()) {
    "all" {
        $paths = @("framework", "modules", "integration") | ForEach-Object { Join-Path $testsRoot $_ }
        $projects = Get-ChildItem -Path $paths -Filter *.csproj -Recurse | Sort-Object FullName
    }
    "framework" {
        $projects = Get-ChildItem -Path (Join-Path $testsRoot "framework") -Filter *.csproj -Recurse | Sort-Object FullName
    }
    "modules" {
        $projects = Get-ChildItem -Path (Join-Path $testsRoot "modules") -Filter *.csproj -Recurse | Sort-Object FullName
    }
    "integration" {
        $projects = Get-ChildItem -Path (Join-Path $testsRoot "integration") -Filter *.csproj -Recurse | Sort-Object FullName
    }
    "legacy" {
        $projects = @(Get-Item (Join-Path $testsRoot "Ramsha.Tests/Ramsha.Tests.csproj"))
    }
    default {
        if (Test-Path $Scope) {
            $projects = @(Get-Item $Scope)
        }
        else {
            $paths = @("framework", "modules", "integration") | ForEach-Object { Join-Path $testsRoot $_ }
            $projects = Get-ChildItem -Path $paths -Filter *.csproj -Recurse |
                Where-Object { $_.BaseName -like "*$Scope*" } |
                Sort-Object FullName
        }
    }
}

if (-not $projects -or $projects.Count -eq 0) {
    Write-Error "No test projects matched scope '$Scope'."
    exit 1
}

$failed = @()
$passed = @()

foreach ($project in $projects) {
    Write-Host ""
    Write-Host "=== Testing $($project.BaseName) ($Configuration) ===" -ForegroundColor Cyan

    $dotnetArgs = @("test", $project.FullName, "--configuration", $Configuration)
    if (-not [string]::IsNullOrWhiteSpace($Filter)) {
        $dotnetArgs += @("--filter", $Filter)
    }

    & dotnet @dotnetArgs
    if ($LASTEXITCODE -ne 0) {
        $failed += $project.BaseName
    }
    else {
        $passed += $project.BaseName
    }
}

Write-Host ""
Write-Host "========================================" -ForegroundColor Gray
Write-Host "Summary: $($passed.Count) passed, $($failed.Count) failed (total $($projects.Count))"
if ($failed.Count -gt 0) {
    Write-Host "Failed projects: $($failed -join ', ')" -ForegroundColor Red
    exit 1
}
Write-Host "All selected test projects passed." -ForegroundColor Green
