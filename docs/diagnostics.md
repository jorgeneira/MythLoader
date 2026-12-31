# MythLoader startup diagnostics

[Back to the player guide](../README.md) · [Test results](#startup-test-results) · [Command-line reference](advanced.md)

Use `diagnose` to compare startup with and without preloading on Xbox PC. The beta 2 preview can also request Steam. It rejects Manual profiles because the user controls launch timing. Each run requests one launch and checks the game log. For ordinary play, use **Start Retold** or your desktop shortcut. To check that files are readable with the game closed, use **Test preload**.

## Before you start

1. [Save a profile](../README.md#get-started) in MythLoader and close Retold. Keep the same game build, mod versions, enabled mods, load order and launch method throughout the comparison.
2. Copy `%USERPROFILE%\Games\Age of Mythology Retold\temp\Logs\MythLog.txt` somewhere private before each launch. Retold can overwrite it. Keep full logs and account details private.
3. Pick one [launch mode](#launch-modes). A diagnostic can reproduce the crash. If you see an assertion, record the message and stop that attempt. Avoid **Ignore** and repeated retries. Close Retold fully before changing modes.

Beta 2 adds `Target` to the report. Keep Steam and Xbox results separate. A Steam request alone cannot confirm menu arrival. If the expected log or matching checksums are unavailable, the result may be inconclusive.

## Launch modes

| Mode | What MythLoader does before launch | When the files close |
| --- | --- | --- |
| `baseline` | Checks activation and reads the previous log without preloading models or animations | No asset files opened |
| `release` | Reads all selected model and animation files | Before requesting launch |
| `held` | Reads the same files and keeps them open during launch | After Windows accepts the request and the profile timer expires |

Even a zero-second `held` run keeps files open through the launch request. For a baseline, avoid previewing or testing the selected files immediately beforehand. Record whether Windows restarted between attempts. Keep first launches after a reboot separate from repeated launches. Uptime and estimated boot time help identify restarts. The file cache state remains unknown.

## Run one comparison attempt

Open PowerShell in the folder containing `MythLoader.exe` and list the saved profiles.

~~~powershell
$loader = '.\MythLoader.exe'
& $loader profiles
~~~

Replace the example ID with the GUID printed for your profile. Set `$mode` to `baseline`, `release` or `held`. The final command starts the game. MythLoader never retries or closes Retold.

~~~powershell
$id = 'REPLACE-WITH-PRINTED-PROFILE-GUID'
$mode = 'held'
& $loader diagnose $id $mode
~~~

## Read the result

The command prints a JSON summary. After the launch and any hold, it checks for a fresh `MythLog.txt` and polls if needed until two minutes from the start of the attempt. Menu times are in milliseconds on the game’s clock.

| `Evidence.Outcome` | Exit code | Interpretation |
| --- | ---: | --- |
| `menu_observed` | 0 | The log contains a menu marker and game version, and every selected mod has matching installed and logged CRCs. Verify the menu visually and check the models in the editor separately. |
| `failed` | 1 | The log records a model, animation or assertion failure. Check the first failing asset in the saved log. |
| `inconclusive` | 3 | Evidence is insufficient. Examples include a missing or stale log, a log larger than 8 MiB or a menu with unverified mod CRCs. |

Record any dialog separately. The game can display an assertion even when the log only names a failed asset. In that case `Evidence.Assertion` can be false. A menu reached after ignoring an assertion does not count as a clean start.

- **TMModelSystem.cpp line 373** or `Failed to load TMModel` indicates a model load failure. See the [dialog and log example](../README.md#assertion-error-in-tmmodelsystemcpp-line-373).
- **TMModelSystem.cpp line 428** or `Failed to load TMAnimation` indicates an animation load failure. The comparison below only reproduced line 373.

## Startup test results

On one Windows x64 PC running **Age of Mythology: Retold 100.19.18883.0 via Xbox PC**, we compared nine launches with the same MythLoader build, three subscribed mods, matching mod checksums and unchanged load order. We varied the order of the [three launch modes](#launch-modes).

| Launch mode | Reached the main menu | Stopped at line 373 |
| --- | ---: | ---: |
| `baseline` — Start without preloading | 0 of 3 | 3 of 3 |
| `release` — Read 42 files and close them before launch | 0 of 3 | 3 of 3 |
| `held` — Read the same 42 files and hold them open for 90 seconds | 3 of 3 | 0 of 3 |

All six failures named the same model in `MythLog.txt`. A separate check with the extracted Lite beta also reached the menu with a 90-second hold. In an earlier editor test, all three custom models appeared together.

These were repeat launches in one Windows session. The results do not establish the cause or predict a success rate on other PCs. First launches after a reboot and Steam have not been verified.
