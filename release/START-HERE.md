# MythLoader for Windows x64

This local preview uses the Xbox PC entry for Age of Mythology: Retold. The game must already be installed. Steam and other machines have not been verified.

1. Extract the whole ZIP into a stable folder. No separate .NET SDK, modding toolkit or installer is needed.
2. Enable the intended mods in Retold, then close the game. Open `MythLoader.exe`.
3. Check the suggested player folder. If needed, use **Elegir carpeta** to select the player's `mods` directory containing `myth-mod-status.json`.
4. Select the active model mods you want to preload. Review the counts. **Probar precarga** reads and releases the declared files without opening Retold.
5. Enter a name and a hold time from 0 to 180 seconds. Start with 90. Choose **Guardar perfil**, then **Crear acceso en el escritorio**. Use **+ Nuevo** to create a different profile.
6. Open the shortcut or choose **Iniciar Retold**. Complete Xbox sign-in if prompted. The hold runs during startup. MythLoader exits after a shortcut launch finishes its hold.

The executable can move. Recreate shortcuts if its location changes. Profiles and machine paths are stored separately under `%LOCALAPPDATA%\MythLoader`. The included sample JSON is a synthetic format example. Use the editor to create a profile for your own installations.

## If startup fails

- An inactive, missing or ambiguous mod blocks the request. Verify the folder and in-game activation. A conflicting asset path requires a different selection or corrected mods.
- Selecting fewer mods does not disable any in Retold. Include all active model mods where possible. Never install a replacement manifest for this utility.
- If a model or animation assertion appears, keep a private copy of the current MythLog before another launch. Avoid Ignore. Preloading cannot repair invalid or missing assets.
- A sign-in delay or Windows activation timeout can leave a request in progress. Check whether the game opens before trying again.

Run `MythLoader.exe --help` in PowerShell for CLI options. Diagnostic launches are optional and can reproduce a startup failure. They never run automatically. This preview is unsigned and has no updater. See LICENSE-REVIEW.md before any redistribution.
