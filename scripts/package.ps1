#Requires -Version 7.0
[CmdletBinding()]
param([switch]$LiteOnly)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path -Parent $PSScriptRoot
$localSdk = Join-Path $root '.tools/dotnet/dotnet.exe'
$dotnet = if (Test-Path -LiteralPath $localSdk) { $localSdk } else { (Get-Command dotnet.exe).Source }
$version = '10.0.16'
$revision = '70751fcf866e05a69b085a8d9e233b5da81aef80'
$runtime = 'Microsoft.NETCore.App.Runtime.win-x64'
$desktop = 'Microsoft.WindowsDesktop.App.Runtime.win-x64'
$artifacts = Join-Path $root 'artifacts'
$build = Join-Path $artifacts ("package-" + [guid]::NewGuid().ToString("N"))
$verified = $false
$oldRoot = $env:DOTNET_ROOT_X64
$null = New-Item -ItemType Directory -Path $build

function Invoke-DotNetBuild {
    & $dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed with exit code $LASTEXITCODE" }
}

function New-MythLoaderPackage([bool]$portable) {
    $name = if ($portable) { 'MythLoader-win-x64' } else { 'MythLoader-win-x64-lite' }
    $publish = Join-Path $build $name
    $zip = Join-Path $build "$name.zip"
    $options = @('-p:PublishSingleFile=true', '-p:DebugType=none',
        '-p:Deterministic=true', '-p:ContinuousIntegrationBuild=true')
    if ($portable) { $options += '-p:IncludeNativeLibrariesForSelfExtract=true' }
    $contained = $portable.ToString().ToLowerInvariant()
    Invoke-DotNetBuild publish src/MythLoader.Cli -c Release -r win-x64 --self-contained $contained @options -o $publish

    # Check the publish graph for each variant before handling any output.
    $deps = Get-Content -Raw -LiteralPath 'src/MythLoader.Cli/bin/Release/net10.0-windows/win-x64/MythLoader.deps.json' |
        ConvertFrom-Json -AsHashtable
    $expected = @("MythLoader/$appVersion", "MythLoader.Core/$appVersion", "MythLoader.Desktop/$appVersion")
    if ($portable) { $expected += @("runtimepack.$runtime/$version", "runtimepack.$desktop/$version") }
    if (Compare-Object $expected @($deps.libraries.Keys)) { throw "Unexpected dependencies in $name. Review licenses." }
    if (Compare-Object @('MythLoader.exe') @(Get-ChildItem -LiteralPath $publish -File -Name)) {
        throw "Unexpected publish output in $name"
    }
    $assets = Get-Content -Raw -LiteralPath 'src/MythLoader.Cli/obj/project.assets.json' | ConvertFrom-Json -AsHashtable
    $packs = @{}
    foreach ($pack in @($runtime, $desktop)) {
        $base = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ "$pack/$version" } |
            Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if (!$base) { throw "Cannot locate the restored $pack pack." }
        $manifest = [xml](Get-Content -Raw -LiteralPath (Join-Path $base "$pack.nuspec"))
        if ($manifest.package.metadata.repository.commit -ne $revision) { throw "Check the notices for $pack." }
        $packs[$pack] = $base
    }

    # Build from a fixed list. Never glob the workspace or a user's profile.
    $members = [ordered]@{
        'MythLoader.exe' = Join-Path $publish 'MythLoader.exe'
        'LICENSE' = 'LICENSE'
        'START-HERE.md' = 'release/START-HERE.md'
        'CHANGELOG.md' = 'CHANGELOG.md'
        'sample-profile.json' = 'release/sample-profile.json'
        'LICENSE-REVIEW.md' = 'release/LICENSE-REVIEW.md'
        'notices/Runtime-MIT.txt' = Join-Path $packs[$runtime] 'LICENSE.TXT'
        'notices/Runtime-THIRD-PARTY-NOTICES.txt' = Join-Path $packs[$runtime] 'THIRD-PARTY-NOTICES.TXT'
    }
    if ($portable) {
        $members += [ordered]@{
            'notices/DotNet-Library-License.txt' = Join-Path (Split-Path -Parent $dotnet) 'LICENSE.txt'
            'notices/Desktop-MIT.txt' = Join-Path $packs[$desktop] 'LICENSE'
            'notices/wpf-THIRD-PARTY-NOTICES.txt' = 'release/notices/wpf-THIRD-PARTY-NOTICES.txt'
            'notices/winforms-THIRD-PARTY-NOTICES.txt' = 'release/notices/winforms-THIRD-PARTY-NOTICES.txt'
        }
    }
    $archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
    try {
        foreach ($member in $members.GetEnumerator()) {
            $file = Get-Item -LiteralPath $member.Value
            if ($file.Length -eq 0 -or $file.LinkType) { throw "Invalid package input $($member.Key)" }
            $entry = $archive.CreateEntry($member.Key)
            $entry.LastWriteTime = [DateTimeOffset]::new(2000, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
            $sourceStream = $file.OpenRead()
            try {
                $outputStream = $entry.Open()
                try { $sourceStream.CopyTo($outputStream) }
                finally { $outputStream.Dispose() }
            }
            finally { $sourceStream.Dispose() }
        }
    }
    finally { $archive.Dispose() }

    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        if (Compare-Object @($members.Keys) @($archive.Entries.FullName) -CaseSensitive) {
            throw 'The ZIP differs from the approved file list.'
        }
        foreach ($entry in $archive.Entries) {
            $stream = $entry.Open()
            try { $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
            finally { $stream.Dispose() }
            if ($hash -ne (Get-FileHash -LiteralPath $members[$entry.FullName] -Algorithm SHA256).Hash) {
                throw "ZIP verification failed for $($entry.FullName)"
            }
        }
    }
    finally { $archive.Dispose() }

    $check = Join-Path $build "verified-$name"
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $check)
    $binary = Get-Item -LiteralPath (Join-Path $check 'MythLoader.exe')
    if ($binary.VersionInfo.LegalCopyright -ne $props.Project.PropertyGroup.Copyright) { throw 'Missing copyright.' }
    if (!$portable -and $binary.Length -gt 5MB) { throw 'Unexpected runtime in the lightweight executable.' }
    $help = & (Join-Path $check 'MythLoader.exe') --help
    if ($LASTEXITCODE -ne 0 -or !($help -match 'diagnose')) { throw 'Extracted executable failed its smoke test.' }
    $reported = & (Join-Path $check 'MythLoader.exe') --version
    if ($LASTEXITCODE -ne 0 -or $reported -ne $appVersion) { throw 'Unexpected application version.' }

    Write-Output "Verified $($members.Count) files in $name.zip"
}

Push-Location -LiteralPath $root
try {
    $env:DOTNET_ROOT_X64 = Split-Path -Parent $dotnet
    $props = [xml](Get-Content -Raw -LiteralPath 'src/Directory.Build.props')
    $appVersion = $props.Project.PropertyGroup.Version
    Invoke-DotNetBuild test MythLoader.slnx -c Release -warnaserror
    $names = @('MythLoader-win-x64-lite.zip')
    if ($LiteOnly) {
        # Fetch the reviewed license texts on a clean machine without publishing Portable.
        Invoke-DotNetBuild restore src/MythLoader.Cli -r win-x64 '-p:SelfContained=true'
    } else {
        New-MythLoaderPackage $true
        $names += 'MythLoader-win-x64.zip'
    }
    New-MythLoaderPackage $false
    $outputDir = Join-Path $artifacts $appVersion
    $null = New-Item -ItemType Directory -Path $outputDir -Force
    foreach ($name in $names) {
        $destination = Join-Path $outputDir $name
        $source = Join-Path $build $name
        $digest = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant()
        Copy-Item -LiteralPath $source -Destination $destination -Force
        if ((Get-FileHash -LiteralPath $destination).Hash -ne $digest) { throw "Copy failed for $name" }
        Set-Content -LiteralPath "$destination.sha256" -Value "$digest  $name" -Encoding ascii
        Write-Output "$digest  $name"
    }
    $verified = $true
}
finally {
    Pop-Location
    $env:DOTNET_ROOT_X64 = $oldRoot
    # Only clean the unique build directory created here. Keep a failed build for inspection.
    if ($verified -and (Split-Path -Parent $build) -eq $artifacts -and
        (Split-Path -Leaf $build) -match '^package-[0-9a-f]{32}$' -and
        (Resolve-Path -LiteralPath $build).ProviderPath -eq $build -and
        !(Get-Item -LiteralPath $build).LinkType) {
        Remove-Item -LiteralPath $build -Recurse -Force
    }
}
