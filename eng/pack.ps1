#requires -Version 7.0
[CmdletBinding()]
param([string]$OutputDirectory = 'artifacts/packages')

$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$outputPath = [IO.Path]::GetFullPath($OutputDirectory, $repoRoot)
$catalog = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'packages.json') -Raw | ConvertFrom-Json
New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
Push-Location $repoRoot
try {
    foreach ($package in $catalog.packages) {
        & dotnet pack $package.project --configuration Release --no-build --no-restore --output $outputPath
        if ($LASTEXITCODE -ne 0) { throw "Packing $($package.id) failed." }
    }
    & python (Join-Path $PSScriptRoot 'verify-packages.py') $outputPath
    if ($LASTEXITCODE -ne 0) { throw 'Package verification failed.' }
}
finally { Pop-Location }
