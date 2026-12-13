#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$DemoSiteSource, [string]$PackageDirectory = 'artifacts/packages')
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$sourceRoot = [IO.Path]::GetFullPath($DemoSiteSource)
$feed = [IO.Path]::GetFullPath($PackageDirectory, $repoRoot)
$manifestPath = Join-Path $feed 'release-manifest.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$manifestHash = (Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash.Substring(0, 12)
$demoCommit = & git -c "safe.directory=$($sourceRoot.Replace('\','/'))" -C $sourceRoot rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'DemoSiteSource must be the existing DemoSite Git checkout.' }
$runId = [guid]::NewGuid().ToString('N').Substring(0,8)
$destination = Join-Path $repoRoot "artifacts/demo-consumer/$($demoCommit.Substring(0,7))-$manifestHash-$runId"
if (Test-Path -LiteralPath $destination) { throw "Choose a fresh artifact set or preserve/rename the previous verification directory: $destination" }
New-Item -ItemType Directory -Path $destination | Out-Null
$paths = & git -c "safe.directory=$($sourceRoot.Replace('\','/'))" -C $sourceRoot ls-files
if ($LASTEXITCODE -ne 0) { throw 'Could not enumerate tracked DemoSite source.' }
foreach ($relative in $paths) {
    if ($relative.StartsWith('eng/packages/')) { continue }
    $target = [IO.Path]::GetFullPath((Join-Path $destination $relative))
    $within = [IO.Path]::GetRelativePath($destination, $target)
    if ($within.StartsWith('..') -or [IO.Path]::IsPathRooted($within)) { throw 'Source path leaves the isolated verification directory.' }
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($target)) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $sourceRoot $relative) -Destination $target
}
$ids = @($manifest.packages | ForEach-Object { $_.id })
$changes = [System.Collections.Generic.List[object]]::new()
foreach ($project in Get-ChildItem -LiteralPath $destination -Recurse -File -Filter '*.csproj') {
    [xml]$xml = Get-Content -LiteralPath $project.FullName -Raw
    foreach ($reference in $xml.SelectNodes('//PackageReference')) {
        $id = $reference.GetAttribute('Include')
        $previous = $reference.GetAttribute('Version')
        if ($id -in $ids) { $reference.SetAttribute('Version', $manifest.version) }
        elseif (($id.StartsWith('Microsoft.Extensions.') -or $id -in @('System.Diagnostics.DiagnosticSource','System.Text.Json')) -and $previous.StartsWith('10.')) {
            # All DemoSite projects target net11.0; old direct 10.x pins otherwise downgrade suite dependencies.
            $reference.SetAttribute('Version', '11.0.1')
        }
        if ($reference.GetAttribute('Version') -ne $previous) {
            $changes.Add([ordered]@{ project=[IO.Path]::GetRelativePath($destination,$project.FullName); package=$id; previous=$previous; candidate=$reference.GetAttribute('Version') })
        }
    }
    $xml.Save($project.FullName)
}
# Prevent the outer NuGet repository's central management from flowing into the isolated application.
[IO.File]::WriteAllText((Join-Path $destination 'Directory.Packages.props'), '<Project><PropertyGroup><ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally></PropertyGroup></Project>')
$escapedFeed = [System.Security.SecurityElement]::Escape($feed)
$mappings = ($ids | ForEach-Object { '<package pattern="' + $_ + '" />' }) -join ''
[xml]$config = @"
<configuration>
  <packageSources><clear /><add key="suite-artifacts" value="$escapedFeed" /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources>
  <packageSourceMapping><clear /><packageSource key="suite-artifacts">$mappings</packageSource><packageSource key="nuget.org"><package pattern="*" /></packageSource></packageSourceMapping>
</configuration>
"@
$configPath = Join-Path $destination 'NuGet.Config'
$config.Save($configPath)
$changes | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $destination 'adoption-changes.json')
$cache = Join-Path $repoRoot "artifacts/consumer-packages/$manifestHash"
Push-Location $destination
try {
    & npm ci --prefix DemoSite.Web
    if ($LASTEXITCODE -ne 0) { throw 'DemoSite frontend dependency installation failed.' }
    & dotnet restore DemoSite.slnx --configfile $configPath --packages $cache --no-http-cache
    if ($LASTEXITCODE -ne 0) { throw 'DemoSite artifact-feed restore failed.' }
    & dotnet build DemoSite.slnx --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'DemoSite build failed against the suite artifacts.' }
    & dotnet test DemoSite.slnx --configuration Release --no-build --no-restore --logger trx --results-directory artifacts/tests
    if ($LASTEXITCODE -ne 0) { throw 'DemoSite tests failed against the suite artifacts.' }
    [ordered]@{ demoSourceCommit=$demoCommit; suiteVersion=$manifest.version; packageManifestSha256=$manifestHash; isolatedDirectory=$destination; status='passed' } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $destination 'verification.json')
    Write-Host "DemoSite package integration passed in $destination"
}
finally { Pop-Location }
