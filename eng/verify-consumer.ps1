#requires -Version 7.0
[CmdletBinding()]
param([string]$PackageDirectory = 'artifacts/packages')
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$feed = [IO.Path]::GetFullPath($PackageDirectory, $repoRoot)
$consumer = Join-Path $PSScriptRoot 'consumer/PackageConsumer.csproj'
$manifestHash = (Get-FileHash -LiteralPath (Join-Path $feed 'release-manifest.json') -Algorithm SHA256).Hash.Substring(0, 12)
$cache = Join-Path $repoRoot "artifacts/consumer-packages/$manifestHash"
Push-Location $repoRoot
try {
    # An isolated package cache ensures the consumer cannot reuse sibling source or stale local packages.
    & dotnet restore $consumer --source $feed --source https://api.nuget.org/v3/index.json --packages $cache --no-http-cache
    if ($LASTEXITCODE -ne 0) { throw 'Package consumer restore failed.' }
    & dotnet build $consumer --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Package consumer build failed.' }
    foreach ($framework in @('net10.0', 'net11.0')) {
        & dotnet run --project $consumer --configuration Release --framework $framework --no-build --no-restore
        if ($LASTEXITCODE -ne 0) { throw "Package consumer failed on $framework." }
    }
}
finally { Pop-Location }
