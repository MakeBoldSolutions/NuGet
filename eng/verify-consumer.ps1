#requires -Version 7.0
[CmdletBinding()]
param([string]$PackageDirectory = 'artifacts/packages')
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$feed = [IO.Path]::GetFullPath($PackageDirectory, $repoRoot)
$consumer = Join-Path $PSScriptRoot 'consumer/PackageConsumer.csproj'
$manifestHash = (Get-FileHash -LiteralPath (Join-Path $feed 'release-manifest.json') -Algorithm SHA256).Hash.Substring(0, 12)
$cache = Join-Path $repoRoot "artifacts/consumer-packages/$manifestHash"
$configDirectory = Join-Path $repoRoot "artifacts/consumer-config/$manifestHash"
New-Item -ItemType Directory -Path $configDirectory -Force | Out-Null
$configPath = Join-Path $configDirectory 'NuGet.Config'
$escapedFeed = [System.Security.SecurityElement]::Escape($feed)
$catalog = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'packages.json') -Raw | ConvertFrom-Json
$mappings = ($catalog.packages | ForEach-Object { '<package pattern="' + $_.id + '" />' }) -join ''
[xml]$config = @"
<configuration>
  <packageSources><clear /><add key="suite-artifacts" value="$escapedFeed" /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources>
  <packageSourceMapping><clear /><packageSource key="suite-artifacts">$mappings</packageSource><packageSource key="nuget.org"><package pattern="*" /></packageSource></packageSourceMapping>
</configuration>
"@
$config.Save($configPath)
Push-Location $repoRoot
try {
    # An isolated package cache ensures the consumer cannot reuse sibling source or stale local packages.
    & dotnet restore $consumer --configfile $configPath --packages $cache --no-http-cache
    if ($LASTEXITCODE -ne 0) { throw 'Package consumer restore failed.' }
    & dotnet build $consumer --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Package consumer build failed.' }
    foreach ($framework in @('net10.0', 'net11.0')) {
        & dotnet run --project $consumer --configuration Release --framework $framework --no-build --no-restore -- (Join-Path $feed 'release-manifest.json')
        if ($LASTEXITCODE -ne 0) { throw "Package consumer failed on $framework." }
    }
}
finally { Pop-Location }
