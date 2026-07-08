param(
    [string]$Configuration = "Release",
    [string]$OutputDir = "./artifacts/nuget",
    [switch]$CleanOutput
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $repoRoot

try {
    if ($CleanOutput -and (Test-Path $OutputDir)) {
        Remove-Item -Path $OutputDir -Recurse -Force
    }

    New-Item -Path $OutputDir -ItemType Directory -Force | Out-Null

    $packProjects = @(
        "OpenTail.TUI.csproj"
    )

    foreach ($project in $packProjects) {
        Write-Host "Packing $project..." -ForegroundColor Cyan
        dotnet pack $project -c $Configuration -o $OutputDir
    }

    Write-Host "Done. Packages are in $OutputDir" -ForegroundColor Green
}
finally {
    Pop-Location
}

if ([Environment]::UserInteractive -and -not $env:CI) { Pause }
