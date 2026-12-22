# MythLoader v0.1.0-beta.1

An experimental launcher for Age of Mythology: Retold on **Windows x64 with Xbox PC**. Save a set of installed model mods, test the file reads and launch from a desktop shortcut. The editor is available in English and Spanish.

## Getting started

1. Install the [Windows x64 .NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) for the lightweight build. Download `MythLoader-win-x64-lite.zip` and its matching `.sha256` file.
2. Run `Get-FileHash .\MythLoader-win-x64-lite.zip -Algorithm SHA256` and compare the value with the checksum before extracting. The preview is unsigned.
3. Enable your mods inside Retold, close the game, extract the entire ZIP and open `MythLoader.exe`.
4. Check the player’s mods folder and select the active model mods. Choose **Test preload**. Start with a 90-second hold, save your profile and create a shortcut.

## What the beta covers

- Reads selected models and animations from installed additive manifests. Supports local and subscribed mods.
- Shows read progress and a countdown once Windows accepts the launch request. The timer does not indicate when the game reaches the menu.
- Leaves activation, priorities, subscriptions, manifests and cloud choices to Retold.
- Includes optional command-line diagnostics. A diagnostic may reproduce a startup failure.

## Known limits and feedback

On one PC with Xbox PC build 100.19.18883.0 and three subscribed model mods, the first three 90-second held launches reached the main menu. Three ordinary launches and three launches that released the same files before starting Retold stopped at a model error (373). Testing stopped for the two failing modes after the same failure repeated twice. Earlier editor checks showed all three models together.

Two further 90-second held launches, one from each extracted build, reached the menu. All 11 attempts shared one Windows session. Timing and cache state were uncontrolled. This small comparison cannot predict your success rate. Cold starts, Steam and other computers still need testing. A preload cannot repair invalid mod files. If a model or animation assertion appears, stop the attempt. Avoid ignoring the assertion or repeatedly retrying.

For a useful issue report, include the MythLoader and Retold versions, platform, number of selected mods, hold time, whether this was the first run after a reboot, and the observed result. Include line 373 or 428 if visible. Keep personal paths, account details, raw logs, crash dumps and game assets private.

MythLoader is an independent MIT-licensed utility. Third-party terms are listed in the archive. No game or mod content is included.
