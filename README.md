# MythLoader

**Preload custom models and animations before starting Age of Mythology: Retold.** Choose installed mods once, save a profile and launch it from a desktop shortcut.

Windows x64 · Xbox PC · English / Español · [MIT license](LICENSE) · [Change history](CHANGELOG.md)

[Download MythLoader Lite v0.1.0-beta.1](https://github.com/jorgeneira/MythLoader/releases/download/v0.1.0-beta.1/MythLoader-win-x64-lite.zip) · [SHA-256](https://github.com/jorgeneira/MythLoader/releases/download/v0.1.0-beta.1/MythLoader-win-x64-lite.zip.sha256) · [Release notes](https://github.com/jorgeneira/MythLoader/releases/tag/v0.1.0-beta.1)

![The profile editor with three active example mods and one inactive mod](docs/screenshots/profiles.png)

[View the editor in Spanish](docs/screenshots/profiles-es.png) · [Quick setup](release/START-HERE.md) · [FAQ](#faq) · [Command line](#profile-storage-and-commands) · [Build and test](#build-and-test)

## What to expect

MythLoader reads the model and animation files listed in each selected mod’s additive manifest. It keeps those files open while Windows starts Retold. It leaves the game files, manifests, subscriptions, priorities, activation and cloud settings untouched.

This is an **experimental preview**. Three subscribed mods appeared together in the editor during a local Xbox PC test. The effect on startup reliability is still unknown. Steam and other PCs have yet to be verified. This project is independent of the game’s developers.

## Get started

**Lite is the only download for this beta.** Install the [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) from Microsoft if you don't already have it. Choose **.NET Desktop Runtime → Windows → Installers → x64**. You can also [run Lite without installing .NET system-wide](#can-i-run-lite-without-installing-net-system-wide).

1. Enable your mods in Retold and close the game. Download the Lite ZIP above. In PowerShell, run `Get-FileHash .\MythLoader-win-x64-lite.zip -Algorithm SHA256` in the download folder. Check that the hash matches the linked SHA-256 file, then extract the entire ZIP to a folder you intend to keep.
2. Open `MythLoader.exe`. Choose **English** or **Español** in the header. The initial choice follows the Windows UI language, with English as the fallback. MythLoader remembers your choice on this PC.
3. Verify the suggested player folder. If necessary, click **Choose folder** and select the player's `mods` directory containing `myth-mod-status.json`.
4. Select the active model mods. Click **Test preload** to read and release the files with Retold closed. Review any errors before proceeding.
5. Name the profile, start with **90 seconds** and click **Save profile**. Choose **Create desktop shortcut** or launch the selection immediately with **Start Retold**.

## Follow the launch

The progress window first shows the amount read and the number of completed files. Once Windows accepts the launch request, the countdown shows how long the files will stay open. Complete Xbox sign-in if prompted.

![The progress window during a simulated launch with 42 files held open](docs/screenshots/progress.png)

**Cancel** stops preparation. If the launch request has already been sent, Retold may still open. **Release files** ends the hold early and leaves Retold alone. The shortcut exits when the hold ends. The editor stays available after a manual launch.

The screenshots show the actual desktop interface with synthetic mods, an example path and a simulated launch.

## FAQ

### Can I run Lite without installing .NET system-wide?

Yes. Download both Windows x64 ZIPs from [Microsoft's .NET 10 downloads](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Under **Binaries**, choose **x64** for **.NET Runtime** and **.NET Desktop Runtime** at the same 10.0.x version. Extract both into a single `dotnet` folder beside `MythLoader.exe`. You should see `dotnet\dotnet.exe` and both runtimes under `dotnet\shared`.

Open a new PowerShell window in the Lite folder and run these commands each time you start the editor.

~~~powershell
$env:DOTNET_ROOT_X64 = (Resolve-Path .\dotnet).Path
.\MythLoader.exe
~~~

This setting applies to that PowerShell session and its child processes. Desktop shortcuts opened from Explorer won't inherit it. For one-click shortcuts, use the Desktop Runtime installer above. When using the ZIPs, update both runtimes manually.

### Can I test my selection without starting the game?

Yes. **Test preload** reads the files and closes them immediately. A successful test confirms that MythLoader could read the files. It cannot establish whether Retold will load them correctly.

### Why does Retold load a mod I unchecked?

The selection only controls preloading. Retold loads all enabled mods. Change activation in Retold’s mod manager. Include active model mods in your profile to avoid leaving their files out of the preload.

### Why is a mod missing or marked for review?

Check the player folder and click **Refresh**. MythLoader lists installed local and subscribed mods with model manifests. It expects an additive `modelManifest_mods.xml`. Hover over the entry for technical details. Restore missing files through the mod’s normal installation process or remove the stale selection and save the profile again.

### Will my shortcuts pick up profile changes?

Yes. Pick a saved profile, edit and save it. The existing shortcut keeps its original label and follows the same profile ID. Use **+ New** for a separate profile. Recreate shortcuts after moving the executable. Existing links are never overwritten.

### Does the countdown mean the game reached the menu?

No. It measures the hold after Windows accepts the request. If startup fails, keep the current game log private before another attempt. Preloading cannot repair a broken asset. See [startup diagnostics](#startup-diagnostics) for the optional comparison modes.

### Where are my settings and version?

The header and `MythLoader.exe --version` show the application version. Profiles, machine paths and `language.txt` live under `%LOCALAPPDATA%\MythLoader`. The command line and technical diagnostics use English.

## Profile storage and commands

Version 1 JSON profiles in `%LOCALAPPDATA%\MythLoader\profiles` contain an ID, name, fixed `xbox-pc` target, hold time and ordered, source-qualified identifiers. Machine-specific folders are stored separately in `%LOCALAPPDATA%\MythLoader\locations` under the same ID. A shortcut passes only `--profile <id>`. Profiles cannot specify executables, command lines or launch scripts.

~~~powershell
$loader = '.\artifacts\win-x64\MythLoader.exe'
& $loader profiles
$id = 'REPLACE-WITH-PRINTED-PROFILE-GUID'
& $loader test-profile $id
& $loader launch-profile $id
~~~

`test-profile` reads and releases the current files without launching. `launch-profile` uses the same saved selection and duration as the desktop shortcut, printing warnings to the console without an interactive prompt. All launches recheck activation. Assisted launches rediscover the selected manifests and files. Missing files, duplicate selections and conflicting paths stop preparation.

## Startup diagnostics

Use a saved profile with the game closed. Choose one mode per attempt. A diagnostic can reproduce a startup assertion. Keep the same installed versions, enabled mods, priority order and Xbox PC entry throughout a comparison.

~~~powershell
& $loader profiles
$id = 'REPLACE-WITH-PRINTED-PROFILE-GUID'
$mode = 'baseline' # baseline, release or held
& $loader diagnose $id $mode
~~~

| Mode | Files read by MythLoader before activation | When files close |
| --- | --- | --- |
| `baseline` | Activation metadata and previous log only | No mod payloads opened |
| `release` | All selected manifest entries | Before the Windows request |
| `held` | Same as release | After the request and the profile hold |

Even a zero-second held launch keeps files open through activation. For an unassisted comparison, avoid previewing or testing the payloads beforehand. Record whether Windows was restarted between attempts. Uptime and estimated boot time help identify restarts. File cache state remains unknown. Separate cold starts, repeated starts and inconclusive results.

The command prints a JSON summary to standard output. It checks the current player's Windows user log at `%USERPROFILE%\Games\Age of Mythology Retold\temp\Logs\MythLog.txt` after the hold, polling until two minutes from the start of the attempt if needed. Only a fresh opening timestamp is accepted. Menu milliseconds use the game's clock.

- `menu_observed` (exit 0) requires the menu marker, a game version and matching installed and logged CRCs for every selection. Verify the menu visually and check the models in the editor separately.
- `failed` (exit 1) indicates a logged model, animation or assertion failure. Record any dialog separately, including TMModelSystem.cpp line 373 (model) or 428 (animation). A dialog can appear without a logged assertion.
- `inconclusive` (exit 3) covers insufficient evidence, including a stale or missing log, a log over 8 MiB or a menu with unverifiable selected CRCs.

Preserve any needed logs privately before the next attempt. Do not ignore assertions to count a menu arrival. Close the game fully before changing mode. The command never retries or closes the game.

## Launch with installed mods on Xbox PC

Run from the repository root after building the executable. Choose the intended profile's own `mods` directory, which contains `myth-mod-status.json`. Replace the example profile and identifier below. MythLoader does not choose a profile or switch Xbox accounts.

~~~powershell
$loader = '.\artifacts\win-x64\MythLoader.exe'
$mods = Join-Path $HOME 'Games\Age of Mythology Retold\YOUR_PROFILE\mods'
& $loader list-mods $mods
$id = 'subscribed/123456_Example Mod'  # or 'local/Example Mod'
& $loader check-mod $mods $id
if ($LASTEXITCODE -eq 0) {
    & $loader launch $mods $id --hold-seconds 90
}
~~~

- `list-mods` lists folder identifiers, including mods without model assets. Copy the complete identifier including its source and any workshop ID. Both slash styles work.
- `check-mod` checks activation only. An active result requires a matching folder and one enabled status entry. An inactive mod is disabled. Unknown means the folder or status is missing, unreadable, unsupported or ambiguous. Both inactive and unknown stop launch. Review the selected profile and in-game mod manager if the result is unexpected.
- `launch` checks all selected activations and the AoMRT process before preparation and again after reading. It sends one Windows activation request for the registered Xbox PC entry while all files are open. The hold runs during startup. The command refuses an already running game and never launches a different copy or retries.
- Complete Xbox sign-in if prompted. A successful command means Windows accepted the request and the hold completed. It does not verify sign-in or arrival at the menu. If the activation request itself takes longer than 30 seconds, MythLoader releases its files and reports a timeout. Windows may still open the game after a timeout or cancellation. Check before launching again.

Activation is read from an array or a `Mods` array in a JSON object, with a limit of 8 MiB and 10,000 records. Each row needs a boolean `Enabled` or `IsEnabled`. A qualified `Path` takes precedence over titles. Without a qualified path, only an unambiguous exact folder name is accepted. Matching ignores case. Use the offline commands below for a manifest preview or a read without starting the game.

### Multiple selections

Pass all desired identifiers in read order. Other enabled mods remain active even if omitted from the preload. Use the full identifiers reported by `list-mods` for the chosen profile.

~~~powershell
$ids = @('subscribed/123456_Example Mod', 'local/Another Mod')
& $loader launch $mods @ids --hold-seconds 90
~~~

MythLoader accepts up to 64 installations and preserves declaration order within each one. It checks for duplicate installations and conflicting relative paths across all selected manifests before reading any payload. A conflict stops the launch. The 4,096-file and 16 GiB limits apply to the combined selection. No manifests are merged or written.

## Offline commands

Use the folder containing the mod's own `intermediate` directory. These commands do not require activation.

~~~powershell
$mod = 'C:\Mods\Example Mod'
$loader = '.\artifacts\win-x64\MythLoader.exe'
& $loader dry-run $mod
& $loader preload-only $mod --hold-seconds 0
& $loader preload-only $mod --hold-seconds 90
~~~

- `dry-run` reads the additive XML and lists file sizes and paths in declaration order. It never reads payloads.
- `preload-only` reads every planned file through EOF using one 128 KiB buffer, rewinds each stream and keeps it open with read, write and delete sharing. The ready message includes the file count, bytes read and requested hold time.
- The hold defaults to 90 seconds. Use a whole number from 0 through 180. Zero still performs an assisted read and immediately releases the files. Press Ctrl+C to cancel.
- Commands use exit code 0 for success, 1 for a failed check or operation, 2 for invalid usage and 130 for cancellation. Diagnostics also use 3 for inconclusive evidence.

## Supported input and limits

The only manifest read is `intermediate/modelcache/modelManifest_mods.xml`. It must contain a nonempty `<modelCache>` with simple `<file mergeMode="add">` entries. Each path is relative to that cache. Both slash styles are accepted. Only declared .tmm and .tma files participate. Companion .tmm.data files, game/art mirrors, undeclared files and the base index are excluded.

Discovery stops at the first error. DTDs, absolute paths, traversal, device names, duplicate entries, missing files and ambiguous case matches are rejected. Use a local drive and ordinary directories and files. Reparse points, including junctions and symbolic links within the mod, are rejected even when the target is inside the cache. The reader verifies the final path of each opened handle before reading.

The current limits are 8 MiB of XML, 4,096 entries, 16 GiB of payloads, 100,000 directory entries scanned and 32 path components per entry. The mod root and each relative path are limited to 1,024 characters each. Preload preparation has a two-minute cancellation deadline, checked between synchronous filesystem operations and during asynchronous reads. The hold starts after preparation. Avoid editing a mod during a run. Readiness confirms completed reads only and cannot establish game compatibility or detect every concurrent edit.

## Build and test

Use Windows and the .NET 10 SDK. The first restore needs NuGet access for the test runner and test dependencies. Tests use temporary synthetic mods and a fake game launcher. Junction tests use Windows PowerShell. Shortcut tests create temporary Windows Shell links and exercise the WPF startup flow with a fake launcher. No game installation, player profile, toolkit, converter or private data is required.

~~~powershell
$dotnet = if (Test-Path .\.tools\dotnet\dotnet.exe) { '.\.tools\dotnet\dotnet.exe' } else { 'dotnet' }
& $dotnet test -c Release
& $dotnet run --project src/MythLoader.Cli -- --help
& $dotnet publish src/MythLoader.Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o artifacts/win-x64
~~~

The last command creates a local executable with the runtime included. It does not upload anything.

For integration, call `Preloader.DryRun` for a preview and `Preloader.PreloadAsync` for offline reads. For installed mods, pass a platform-specific `IGameLauncher` to `GameLaunch` and call `StartAsync`. The adapter should return when the launch request is accepted. The preloader retains streams through that request and the subsequent hold interval.

## Local Windows package

Run `pwsh -NoProfile -File ./scripts/package.ps1` on Windows with PowerShell 7 and the .NET 10 SDK (tested with 10.0.405). It runs the Release tests, publishes self-contained and framework-dependent executables in separate directories, verifies the reviewed runtime versions and source revision, checks the ZIP entries and hashes, then runs the extracted executable with `--help` and `--version`. A runtime change requires reviewing the license inventory and updating the script.

The script produces two unsigned builds and their matching `.sha256` files under `artifacts`.

| Package | Windows x64 runtime | Availability |
| --- | --- | --- |
| `MythLoader-win-x64-lite.zip` | .NET 10 Desktop Runtime from Microsoft | Public beta and local builds |
| `MythLoader-win-x64.zip` (Portable) | Included | Local builds only, pending redistribution review |

The [MIT license](LICENSE) applies to MythLoader. See the [setup guide](release/START-HERE.md), [sample profile](release/sample-profile.json) and [third-party inventory](release/LICENSE-REVIEW.md).
