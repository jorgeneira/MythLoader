# MythLoader for Windows x64

This local preview uses the Xbox PC entry for Age of Mythology: Retold. The game must already be installed. Steam and other machines have not been verified.

1. Extract the whole ZIP into a stable folder. The standard package includes .NET. For the smaller **-lite** package install the [Windows x64 .NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) first. Neither package requires the SDK or modding toolkit.
2. Enable the intended mods in Retold, then close the game. Open `MythLoader.exe` and choose **English** or **Español** in the header. The choice is saved locally.
3. Check the suggested player folder. If needed, use **Choose folder** or **Elegir carpeta** to select the player's `mods` directory containing `myth-mod-status.json`.
4. Select the active model mods you want to preload. Review the counts. **Test preload** (**Probar precarga**) reads and releases the declared files without opening Retold.
5. Enter a name and a hold time from 0 to 180 seconds. Start with 90. Choose **Save profile** (**Guardar perfil**), then **Create desktop shortcut** (**Crear acceso en el escritorio**). Use **+ New** (**+ Nuevo**) to create a different profile.
6. Open the shortcut or choose **Start Retold** (**Iniciar Retold**). Complete Xbox sign-in if prompted. The progress window shows files read and then the remaining hold time. **Release files** (**Liberar archivos**) ends the hold early without closing Retold. Windows may still start Retold if you cancel after the request. MythLoader exits after a shortcut launch finishes its hold.

The executable can move. Recreate shortcuts if its location changes. Profiles and machine paths are stored separately under `%LOCALAPPDATA%\MythLoader`. The included sample JSON is a synthetic format example. Use the editor to create a profile for your own installations.

## If startup fails

- An inactive, missing or ambiguous mod blocks the request. Verify the folder and in-game activation. A conflicting asset path requires a different selection or corrected mods.
- Selecting fewer mods does not disable any in Retold. Include all active model mods where possible. Never install a replacement manifest for this utility.
- If a model or animation assertion appears, keep a private copy of the current MythLog before another launch. Avoid Ignore. Preloading cannot repair invalid or missing assets.
- A sign-in delay or Windows activation timeout can leave a request in progress. Check whether the game opens before trying again.

See CHANGELOG.md for changes. Use `MythLoader.exe --version` to check your version. Run `MythLoader.exe --help` in PowerShell for CLI options. Diagnostic launches are optional and can reproduce a startup failure. They never run automatically. This preview is unsigned and has no updater. See LICENSE-REVIEW.md before any redistribution.
