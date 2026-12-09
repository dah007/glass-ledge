<#
.SYNOPSIS
    Retakes the GlassLedge screenshots from the real app.

.DESCRIPTION
    Builds the solution, then runs ScreenshotTests (tests\GlassLedge.E2E), which launches GlassLedge on a
    sample desktop (four folder panes, Search box and Clock), opens each menu and window, and saves the
    pictures to screenshots\. The ones the website uses are copied to docs\assets\.

    It drives the real mouse and keyboard and presses Win+D first. Leave the PC alone for the minute or so
    it takes. Your own GlassLedge settings aren't touched: the run uses a throwaway settings folder.

    Not taken here: installer-startup.png (the installer, not the app).

.EXAMPLE
    .\build\take-screenshots.ps1
#>
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
Push-Location $repo
try {
    dotnet build GlassLedge.slnx -c $Configuration
    if ($LASTEXITCODE -ne 0) { throw "Build failed." }

    $env:GLASSLEDGE_SCREENSHOTS = '1'
    try {
        dotnet test tests\GlassLedge.E2E\GlassLedge.E2E.csproj -c $Configuration --no-build `
            --filter "Category=Screenshots" --logger "console;verbosity=normal"
        if ($LASTEXITCODE -ne 0) { throw "Some screenshots weren't taken; see the list above. The rest were saved." }
    }
    finally {
        Remove-Item Env:\GLASSLEDGE_SCREENSHOTS -ErrorAction SilentlyContinue
    }

    Write-Host "Screenshots saved to $repo\screenshots (website copies in docs\assets)." -ForegroundColor Green
}
finally {
    Pop-Location
}
