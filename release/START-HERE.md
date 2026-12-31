# MythLoader Lite v0.1.0-beta.2 · Windows x64

Private test build for Age of Mythology: Retold. Automatic launch through Steam still needs testing on a Steam installation. Please keep this build private while we test it.

## Set up

1. Install the **.NET Desktop Runtime 10** for Windows **x64** from [Microsoft](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) if needed. If Lite beta 1 already runs, you have the runtime.
2. Extract the entire ZIP into a separate folder and run `MythLoader.exe`. Check **v0.1.0-beta.2** in the header. Choose English or Español.
3. Keep the same mods enabled in Retold as in your previous test. Close the game completely before each attempt. Keep Steam open and signed in for the Steam tests.
4. Use **+ New** for a separate test profile. Check the suggested folder. **Choose folder** should point to `Games\Age of Mythology Retold\<player>\mods` containing `myth-mod-status.json`. Select all active model mods. The list filters for `intermediate/modelcache/modelManifest_mods.xml`. Selection only controls preloading.
5. Optionally use **Test preload** to check readability. This releases the files immediately and leaves Retold closed.

## Try these separately

1. **Steam button** · Select **Steam** under **Launch method**. Name the profile “Steam test”, set **180** seconds, then **Save profile**. Click **Start Retold** once. Leave the countdown running. Check Steam for prompts. Let MythLoader make the launch request.
2. **Steam shortcut** · If the button worked, close Retold and wait for the hold to end. Choose **Create desktop shortcut** on the saved Steam profile. Open that new shortcut once. Check that the same mods load and Retold starts once.
3. **Manual** · With Retold closed, select **Manual** and keep the same mods and **180** seconds. Click **Preload & wait**. When you see **Start Retold now**, open Retold yourself in Steam. Leave the countdown running. You can do this without saving over the Steam profile.

If you use Xbox PC, select **Xbox PC** and complete Xbox sign-in if prompted. Automatic launches allow 0–180 seconds. Manual requires 1–180. **Release files** ends the hold early and leaves the game running. A Steam or Windows request may still complete after cancellation or a timeout. Check before trying again.

## What to report

For each attempt, share the launch method, game build, mod names or count, hold time, whether the game opened once, and whether you reached the menu before the timer expired. Mention any unexpected default launch method or missing model mod. If an assertion appears, record its file and line, avoid **Ignore**, and stop that attempt. Keep full logs, account IDs and personal paths private.

## Profiles and limits

Both versions share `%LOCALAPPDATA%\MythLoader`. Existing beta 1 profiles stay on Xbox PC. For Steam or Manual create a new profile in beta 2. Beta 1 cannot load those launch methods. Shortcuts point to the executable that created them. Recreate shortcuts if you move the executable.

Missing, inactive or ambiguous mods and conflicting assets can block preparation. Preloading cannot repair damaged assets. MythLoader never changes your mods or load order. This build is unsigned and has no updater. See CHANGELOG.md and LICENSE-REVIEW.md for details.
