#requires -Version 7.0
[CmdletBinding()]
param([switch]$SkipInstall)
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$artifactsRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot 'artifacts'))
$apiRoot = [IO.Path]::GetFullPath((Join-Path $artifactsRoot 'docs-api'))
if ([IO.Path]::GetDirectoryName($apiRoot) -ne $artifactsRoot -or [IO.Path]::GetFileName($apiRoot) -ne 'docs-api') {
    throw 'API documentation output must remain in this repository artifacts directory.'
}
if (Test-Path -LiteralPath $apiRoot) {
    if ((Get-Item -LiteralPath $apiRoot -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Do not clean output through a reparse point.' }
    Remove-Item -LiteralPath $apiRoot -Recurse -Force
}
Push-Location $repoRoot
try {
    if (-not $SkipInstall) {
        & npm ci --prefix ui/ApiTestSpark
        if ($LASTEXITCODE -ne 0) { throw 'API workbench dependencies failed.' }
        & npm ci --prefix docs/site
        if ($LASTEXITCODE -ne 0) { throw 'Documentation dependencies failed.' }
    }
    & npm audit --prefix docs/site --audit-level=low
    if ($LASTEXITCODE -ne 0) { throw 'Documentation dependency audit failed.' }
    & dotnet run --project eng/DocsApi/DocsApi.csproj --configuration Release -- $repoRoot $apiRoot
    if ($LASTEXITCODE -ne 0) { throw 'Documentation examples/API generation failed.' }
    & npm run build --prefix docs/site
    if ($LASTEXITCODE -ne 0) { throw 'Static documentation verification failed.' }
}
finally { Pop-Location }
