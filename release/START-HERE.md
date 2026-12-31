# MythLoader Lite v0.1.0-beta.2 · Windows x64

MythLoader keeps custom model and animation files open while Age of Mythology: Retold starts. Try it if enabled mods trigger an assertion in `TMModelSystem.cpp` at line 373. It cannot repair missing or damaged files.

## Set up

1. Install the **.NET Desktop Runtime 10** for Windows **x64** from [Microsoft](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) if needed. If Lite beta 1 already runs, you have the runtime.
2. Enable your mods in Retold, then close the game. Extract the entire ZIP into a folder you intend to keep and open `MythLoader.exe`. Choose English or Español.
3. Check the suggested folder. Use **Choose folder** to select the player's `Games\Age of Mythology Retold\<player>\mods` folder containing `myth-mod-status.json`.
4. Select your active model mods. **Test preload** reads and releases their files with Retold closed. Resolve any errors before continuing.
5. Choose a **Launch method** below. Name the profile, start with **90 seconds** and click **Save profile**. You can increase the hold to 180 seconds if startup takes longer.

## Start Retold

- **Xbox PC** · Click **Start Retold** once. Complete Xbox sign-in if prompted.
- **Steam** · Open Steam and sign in first. Click **Start Retold** once and check Steam for prompts. Automatic Steam launch still needs verification on a Steam installation. If the game stays closed, check for pending requests before trying Manual.
- **Manual** · Click **Preload & wait**. When you see **Start Retold now**, open Retold yourself through your usual launcher. Manual requires a hold of at least one second.

Leave the countdown running while the game loads. The timer shows how long the files will stay open. **Release files** ends the hold early and leaves the game running. A launch request may still complete after a timeout or cancellation.

## Profiles and upgrades

Saved profiles live under `%LOCALAPPDATA%\MythLoader`. Beta 1 profiles keep Xbox PC. Use **+ New** for a separate Steam or Manual profile if you still use beta 1. Choose **Create desktop shortcut** after saving. Shortcuts point to the executable that created them, so recreate them if you move the app.

**Refresh** lists installed mods with model manifests. Missing profile entries appear in a separate warning. Restore the mods and refresh, or save a revised selection and confirm the change. MythLoader leaves your mods and load order untouched.

## Troubleshooting

If an assertion appears, record its file and line and stop that attempt. Avoid **Ignore**. In a [bug report](https://github.com/jorgeneira/MythLoader/issues), include the game build, launch method, selected mod count, hold time and whether you reached the menu. Keep full logs, account IDs and personal paths private.

This beta is unsigned and has no updater. See CHANGELOG.md and LICENSE-REVIEW.md for details.
