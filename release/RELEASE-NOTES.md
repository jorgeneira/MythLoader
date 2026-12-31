# MythLoader Lite v0.1.0-beta.2

If Age of Mythology: Retold crashes on startup with custom models and reports `TMModelSystem.cpp` at line 373, MythLoader can preload the model and animation files and keep them open while the game starts. This beta adds two ways to start Retold alongside Xbox PC.

## What changed

- **Steam** requests a launch through your Steam client after preloading. Sign in first. Automatic Steam launch still needs verification on a Steam installation.
- **Manual** lets you start the game yourself. Choose **Preload & wait**, then launch Retold when **Start Retold now** appears. Try this if your launcher needs extra steps.
- **Refresh** now shows only installed model mods. Missing entries stay in the saved profile and appear in a separate warning. Reinstall them and refresh, or confirm a revised selection.
- Existing Xbox profiles keep their launch method. New profiles suggest Manual if both stores or neither store are detected.

## Install or upgrade

1. Install the [Windows x64 .NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) if needed. If Lite beta 1 runs on your PC, you already have it.
2. Download `MythLoader-win-x64-lite.zip` below. This beta is unsigned. In PowerShell, run `Get-FileHash .\MythLoader-win-x64-lite.zip -Algorithm SHA256` and compare the result with the checksum below.
3. Extract the ZIP. Enable your mods in Retold, close the game, then open `MythLoader.exe`. Check the player folder, select your active model mods and choose a launch method. Start with a **90-second hold** and save your profile.
4. For Xbox PC or Steam, click **Start Retold** once. For Manual, use **Preload & wait**. Leave the countdown running while Retold loads. Recreate shortcuts if you moved the executable.

## SHA-256

~~~text
06565e2f77a78821922778ec92935035c6c29e60b265e4e2bcd77d29cbbc790d  MythLoader-win-x64-lite.zip
~~~

## Testing and feedback

All 136 automated tests passed. The tests simulate game launches. [Earlier Xbox PC results](https://github.com/jorgeneira/MythLoader/blob/v0.1.0-beta.2/docs/diagnostics.md#startup-test-results) cover one PC. The countdown measures how long files stay open. Preloading cannot repair missing or damaged assets.

[Report an issue](https://github.com/jorgeneira/MythLoader/issues) with your game build, launch method, mod count, hold time and whether Retold reached the menu. Include the assertion file and line if shown. Keep full logs, personal paths and account IDs private.
