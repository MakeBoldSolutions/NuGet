#requires -Version 7.0
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
Push-Location $repoRoot
try {
    & python -m unittest discover -s eng/tests
    if ($LASTEXITCODE -ne 0) { throw 'Publishing guard tests failed.' }
    & python (Join-Path $PSScriptRoot 'package_branding.py') --check
    if ($LASTEXITCODE -ne 0) { throw 'Package README branding differs from the catalog.' }
    & npm ci --prefix eng/themes
    if ($LASTEXITCODE -ne 0) { throw 'Theme build dependencies failed to install.' }
    & npm run check --prefix eng/themes
    if ($LASTEXITCODE -ne 0) { throw 'Bundled themes differ from a fresh build.' }
    & npm ci --prefix ui/ApiTestSpark
    if ($LASTEXITCODE -ne 0) { throw 'npm ci failed.' }
    & npm audit --prefix ui/ApiTestSpark --audit-level=high
    if ($LASTEXITCODE -ne 0) { throw 'npm audit failed.' }
    & npm run verify --prefix ui/ApiTestSpark
    if ($LASTEXITCODE -ne 0) { throw 'Frontend verification failed.' }
    & dotnet restore MakeBoldSolutions.NuGet.slnx --configfile NuGet.Config
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
    & dotnet build MakeBoldSolutions.NuGet.slnx --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    & dotnet test MakeBoldSolutions.NuGet.slnx --configuration Release --no-build --no-restore --logger trx --results-directory artifacts/tests
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    & (Join-Path $PSScriptRoot 'pack.ps1')
    & (Join-Path $PSScriptRoot 'verify-consumer.ps1')
}
finally { Pop-Location }
