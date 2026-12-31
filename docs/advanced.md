# MythLoader advanced guide

[Player guide](../README.md) · [Startup diagnostics](diagnostics.md) · [Build and test](#build-and-test)

Open PowerShell in the folder containing `MythLoader.exe` for the commands below. For [build and packaging commands](#build-and-test), use the repository root.

## Run Lite without installing .NET system-wide

Download both Windows x64 ZIPs from [Microsoft's .NET 10 downloads](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Under **Binaries**, choose **x64** for **.NET Runtime** and **.NET Desktop Runtime** at the same 10.0.x version. Extract both into a single `dotnet` folder beside `MythLoader.exe`. You should see `dotnet\dotnet.exe` and both runtimes under `dotnet\shared`.

Open a new PowerShell window in the Lite folder and run these commands each time you start the editor.

~~~powershell
$env:DOTNET_ROOT_X64 = (Resolve-Path .\dotnet).Path
.\MythLoader.exe
~~~

This setting applies to that PowerShell session and its child processes. Desktop shortcuts opened from Explorer won't inherit it. For one-click shortcuts, use the [Desktop Runtime installer](../README.md#install-mythloader-lite). When using the ZIPs, update both runtimes manually.

## Launch methods in the beta 2 preview

The [public beta 1](../README.md) launches Xbox PC. The beta 2 preview adds **Steam** and **Manual**. The editor suggests an installed store when it detects just one, or Manual if both or neither are detected. Check the suggested method and the player folder separately. Existing profiles keep their saved choice. Create a new profile and shortcut for Steam or Manual if you still use beta 1.

- **Steam** sends one `steam://run/1934680` request through Windows after preloading. Open Steam and sign in first. A successful request cannot confirm that the game opened.
- **Manual** keeps the files open for 1–180 seconds. Click **Preload & wait**, then open Retold yourself at **Start Retold now**. The countdown begins immediately after preparation.

## Follow the launch

The progress window first shows the amount read and the number of completed files. Once Windows accepts the launch request, the countdown shows how long the files will stay open. Complete Xbox sign-in if prompted.

![The progress window during a simulated launch with 42 files held open](screenshots/progress.png)

**Cancel** stops preparation. If the launch request has already been sent, Retold may still open. **Release files** ends the hold early and leaves Retold alone. The shortcut exits when the hold ends. The editor stays available after a launch from the main window.

The screenshot shows a simulated launch.

### Will my shortcuts pick up profile changes?

Yes. Pick a saved profile, edit and save it. The existing shortcut keeps its original label and follows the same profile ID. Use **+ New** for a separate profile. Recreate shortcuts after moving the executable. Existing links are never overwritten.

### Does the countdown mean the game reached the menu?

No. It measures the hold after Windows accepts the request or Manual signals readiness. If startup fails, keep the current game log private before another attempt. Preloading cannot repair a broken asset. See [startup diagnostics](diagnostics.md) for the optional comparison modes.

### Where are my settings and version?

The header and `MythLoader.exe --version` show the application version. Profiles, machine paths and `language.txt` live under `%LOCALAPPDATA%\MythLoader`. The command line and technical diagnostics use English.

## Profile storage and commands

Run `profiles` to find the GUID for a saved profile. Replace the placeholder before running the next commands. The last command runs the saved launch method.

Version 1 JSON profiles in `%LOCALAPPDATA%\MythLoader\profiles` contain an ID, name, launch target (`xbox-pc` in beta 1, also `steam` or `manual` in beta 2), hold time and ordered, source-qualified identifiers. Machine-specific folders are stored separately in `%LOCALAPPDATA%\MythLoader\locations` under the same ID. A shortcut passes only `--profile <id>`. Profiles cannot specify executables, command lines or launch scripts. See the [sample profile](../release/sample-profile.json).

~~~powershell
$loader = '.\MythLoader.exe'
& $loader profiles
$id = 'REPLACE-WITH-PRINTED-PROFILE-GUID'
& $loader test-profile $id
& $loader launch-profile $id
~~~

`test-profile` reads and releases the current files without launching. `launch-profile` uses the same saved selection and duration as the desktop shortcut, printing warnings to the console without an interactive prompt. All launches recheck activation. Assisted launches rediscover the selected manifests and files. Missing files, duplicate selections and conflicting paths stop preparation.

## Launch with installed mods on Xbox PC

The standalone `launch` command defaults to Xbox PC. For beta 2, use `--target steam` or `--target manual` after all mod identifiers and before `--hold-seconds`. For example, `& $loader launch $mods $id --target manual --hold-seconds 180 | Out-Host` waits for you to open the game.

Choose the intended profile's own `mods` directory, which contains `myth-mod-status.json`. Replace the example profile and identifier below. MythLoader does not choose a profile or switch Xbox accounts.

~~~powershell
$loader = '.\MythLoader.exe'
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
- `launch` checks all selected activations and the game processes (`AoMRT` and, in beta 2, `AoMRT_s`) before preparation and again after reading. By default it sends one Windows activation request for the registered Xbox PC entry while all files are open. The hold runs during startup. The command refuses an already running game and never launches a different copy or retries.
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
$loader = '.\MythLoader.exe'
& $loader dry-run $mod
& $loader preload-only $mod --hold-seconds 0
& $loader preload-only $mod --hold-seconds 90
~~~

- `dry-run` reads the additive XML and lists file sizes and paths in declaration order. It never reads payloads.
- `preload-only` reads every planned file through EOF using one 128 KiB buffer, rewinds each stream and keeps it open with read, write and delete sharing. The ready message includes the file count, bytes read and requested hold time.
- The hold defaults to 90 seconds. Use a whole number from 0 through 180. Zero still performs an assisted read and immediately releases the files. Press Ctrl+C to cancel.
- Commands use exit code 0 for success, 1 for a failed check or operation, 2 for invalid usage and 130 for cancellation. [Startup diagnostics](diagnostics.md) also use 3 for inconclusive evidence.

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

Run `pwsh -NoProfile -File ./scripts/package.ps1 -LiteOnly` on Windows with PowerShell 7 and the .NET 10 SDK (tested with 10.0.405). It runs the Release tests, publishes the framework-dependent executable, verifies the reviewed runtime versions and source revision, checks the ZIP entries and hashes, then runs the extracted executable with `--help` and `--version`. A runtime change requires reviewing the license inventory and updating the script.

The unsigned Lite ZIP and matching `.sha256` file go under `artifacts/<version>/`. Omit `-LiteOnly` to also build the local self-contained package.

| Package | Windows x64 runtime | Availability |
| --- | --- | --- |
| `MythLoader-win-x64-lite.zip` | .NET 10 Desktop Runtime from Microsoft | Public beta and local builds |
| `MythLoader-win-x64.zip` (Portable) | Included | Local builds only, pending redistribution review |

The [MIT license](../LICENSE) applies to MythLoader. See the [setup guide](../release/START-HERE.md), [sample profile](../release/sample-profile.json) and [third-party inventory](../release/LICENSE-REVIEW.md).
