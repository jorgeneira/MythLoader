# MythLoader for Age of Mythology: Retold

**Does Age of Mythology: Retold crash on startup with mods enabled?** If you see an **Assertion Error** in `TMModelSystem.cpp` at **line 373** or `Failed to load TMModel` in `MythLog.txt`, MythLoader may help. This experimental launcher preloads custom models and animations and keeps the files open while Retold starts.

Windows x64 · Xbox PC / Steam / Manual · English / Español · [MIT license](LICENSE) · [Change history](CHANGELOG.md)

[Download MythLoader Lite v0.1.0-beta.2](https://github.com/jorgeneira/MythLoader/releases/download/v0.1.0-beta.2/MythLoader-win-x64-lite.zip) · [SHA-256](https://github.com/jorgeneira/MythLoader/releases/download/v0.1.0-beta.2/MythLoader-win-x64-lite.zip.sha256) · [Release notes](https://github.com/jorgeneira/MythLoader/releases/tag/v0.1.0-beta.2)

[Check the error](#assertion-error-in-tmmodelsystemcpp-line-373) · [Install Lite](#install-mythloader-lite) · [Start the game](#get-started) · [FAQ](#faq)

## Assertion Error in TMModelSystem.cpp (line 373)

![Age of Mythology: Retold startup dialog showing Assertion Error in TMModelSystem.cpp at line 373 before the main menu](docs/screenshots/retold-assertion-error-tmmodelsystem-373.png)

> An application error has occurred.
>
> One or more TMM Model System files failed to load. A Mod is likely the cause of the issue. Please check mythlog.txt to view which files failed to load.

Before restarting Retold, save a private copy of `%USERPROFILE%\Games\Age of Mythology Retold\temp\Logs\MythLog.txt`. Search for `Failed to load TMModel`. The path can help you identify the affected mod. This entry came from the launch shown above.

~~~text
PreGame  26659:  Failed to load TMModel: shared\units\myth\aevor\aevor_body
~~~

## How MythLoader helps

If the path points to an enabled mod with custom models, try launching through MythLoader with a **90-second hold**. It leaves your game files, mods, load order, subscriptions and cloud settings untouched. Preloading cannot repair missing or damaged files.

In [nine Xbox PC tests on one computer](docs/diagnostics.md#startup-test-results), Retold reached the menu on all three launches with the files held open. The other six stopped at line 373. Results on other PCs may vary. Automatic Steam launch still needs verification on a Steam installation. You can also use **Manual** to open the game yourself.

## Install MythLoader Lite

1. On [Microsoft’s .NET 10 download page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), choose the Windows **x64** installer under **.NET Desktop Runtime**. Skip this step if you already have it. [See the ZIP alternative](docs/advanced.md#run-lite-without-installing-net-system-wide).
2. Download the [Lite ZIP and its SHA-256 file](https://github.com/jorgeneira/MythLoader/releases/tag/v0.1.0-beta.2). This beta is unsigned. In PowerShell, run the command below in your download folder and compare the hash with the `.sha256` file.

   ~~~powershell
   Get-FileHash .\MythLoader-win-x64-lite.zip -Algorithm SHA256
   ~~~

3. If the hashes match, extract the entire ZIP to a folder you intend to keep.

## Get started

1. Leave your mods enabled in Retold and close the game.
2. Open `MythLoader.exe`. Choose **English** or **Español** and check the suggested player folder. If needed, use **Choose folder** to select the `mods` folder containing `myth-mod-status.json`.
3. Select your active model mods and click **Test preload**. Resolve any errors before continuing.
4. Choose **Xbox PC**, **Steam** or **Manual** under **Launch method**. Name the profile, set the hold to **90 seconds** and click **Save profile**.
5. For **Xbox PC** or **Steam**, click **Start Retold** once and check your launcher for prompts. For **Manual**, click **Preload & wait** and open the game yourself when **Start Retold now** appears.

Leave the countdown running while Retold loads. **Test preload** only checks readability and closes the files immediately. Use **Create desktop shortcut** for future launches.

Upgrading from beta 1? Existing profiles keep Xbox PC. Use **+ New** for a separate Steam or Manual profile. Recreate shortcuts if you moved the executable.

![MythLoader profile editor with three active example mods](docs/screenshots/profiles.png)

[View the editor in Spanish](docs/screenshots/profiles-es.png) · [See the launch countdown](docs/advanced.md#follow-the-launch) · [Quick setup guide](release/START-HERE.md)

## FAQ

**Why is a mod missing or marked for review?** Check the player folder and click **Refresh**. MythLoader looks for local and subscribed mods with an [additive model manifest](docs/advanced.md#supported-input-and-limits). Missing entries in a saved profile appear in a separate warning. Hover over the warning for details, then restore the mods or save a revised selection.

**Does unchecking a mod disable it?** No. It only skips preloading. Change which mods are active in Retold’s mod manager.

**What if Retold still crashes?** Save the new `MythLog.txt` before restarting. Check that the affected mod is enabled, selected and passes **Test preload**. If the same file keeps failing, share the game build, mod version, relevant error line and hold time with the mod author. Keep full logs private.

**What about line 428?** `Failed to load TMAnimation` points to an animation. MythLoader preloads animations too, but the tests only reproduced the model error at line 373.

## Further reading

[Startup diagnostics](docs/diagnostics.md) · [Profiles and commands](docs/advanced.md#profile-storage-and-commands) · [Build and test](docs/advanced.md#build-and-test) · [Third-party licenses](release/LICENSE-REVIEW.md)

MythLoader is an independent project unaffiliated with the game’s developers.
