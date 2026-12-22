#Requires -Version 7.0
[CmdletBinding()]
param()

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
$publish = Join-Path $build 'publish'
$zip = Join-Path $build 'MythLoader-win-x64.zip'
$digest = $null
$null = New-Item -ItemType Directory -Path $build

function Invoke-DotNetBuild {
    & $dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed with exit code $LASTEXITCODE" }
}

Push-Location -LiteralPath $root
try {
    Invoke-DotNetBuild test MythLoader.slnx -c Release -warnaserror
    $options = @('-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:DebugType=none', '-p:Deterministic=true', '-p:ContinuousIntegrationBuild=true')
    Invoke-DotNetBuild publish src/MythLoader.Cli -c Release -r win-x64 --self-contained true @options -o $publish

    # Refuse new dependencies until their license files have been reviewed.
    $deps = Get-Content -Raw -LiteralPath 'src/MythLoader.Cli/bin/Release/net10.0-windows/win-x64/MythLoader.deps.json' |
        ConvertFrom-Json -AsHashtable
    $appVersion = ([xml](Get-Content -Raw -LiteralPath 'src/Directory.Build.props')).Project.PropertyGroup.Version
    $expected = @("MythLoader/$appVersion", "MythLoader.Core/$appVersion", "MythLoader.Desktop/$appVersion",
        "runtimepack.$runtime/$version", "runtimepack.$desktop/$version")
    if (Compare-Object $expected @($deps.libraries.Keys)) { throw 'Unexpected runtime graph. Review licenses.' }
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
        'START-HERE.md' = 'release/START-HERE.md'
        'CHANGELOG.md' = 'CHANGELOG.md'
        'sample-profile.json' = 'release/sample-profile.json'
        'LICENSE-REVIEW.md' = 'release/LICENSE-REVIEW.md'
        'notices/DotNet-Library-License.txt' = Join-Path (Split-Path -Parent $dotnet) 'LICENSE.txt'
        'notices/Runtime-MIT.txt' = Join-Path $packs[$runtime] 'LICENSE.TXT'
        'notices/Runtime-THIRD-PARTY-NOTICES.txt' = Join-Path $packs[$runtime] 'THIRD-PARTY-NOTICES.TXT'
        'notices/Desktop-MIT.txt' = Join-Path $packs[$desktop] 'LICENSE'
        'notices/wpf-THIRD-PARTY-NOTICES.txt' = 'release/notices/wpf-THIRD-PARTY-NOTICES.txt'
        'notices/winforms-THIRD-PARTY-NOTICES.txt' = 'release/notices/winforms-THIRD-PARTY-NOTICES.txt'
    }
    $archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
    try {
        foreach ($member in $members.GetEnumerator()) {
            $file = Get-Item -LiteralPath $member.Value
            if ($file.Length -eq 0 -or $file.LinkType) { throw "Invalid package input $($member.Key)" }
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $member.Key)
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

    $check = Join-Path $build 'verified'
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $check)
    $help = & (Join-Path $check 'MythLoader.exe') --help
    if ($LASTEXITCODE -ne 0 -or !($help -match 'diagnose')) { throw 'Extracted executable failed its smoke test.' }
    $reported = & (Join-Path $check 'MythLoader.exe') --version
    if ($LASTEXITCODE -ne 0 -or $reported -ne $appVersion) { throw 'Unexpected application version.' }

    $destination = Join-Path $artifacts 'MythLoader-win-x64.zip'
    Copy-Item -LiteralPath $zip -Destination $destination -Force
    $digest = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$destination.sha256" -Value "$digest  MythLoader-win-x64.zip" -Encoding ascii
    Write-Output "Verified $($members.Count) files in $destination"
    Write-Output "SHA-256 $digest"
}
finally {
    Pop-Location
    # Only clean the unique build directory created here. Keep a failed build for inspection.
    if ($digest -and (Split-Path -Parent $build) -eq $artifacts -and
        (Split-Path -Leaf $build) -match '^package-[0-9a-f]{32}$' -and
        (Resolve-Path -LiteralPath $build).ProviderPath -eq $build -and
        !(Get-Item -LiteralPath $build).LinkType) {
        Remove-Item -LiteralPath $build -Recurse -Force
    }
}
