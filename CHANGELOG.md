# MythLoader change history

## 0.1.0-beta.2 (private preview)

- Refresh lists only installed model mods. Missing profile entries are reported separately and stay saved until you confirm a change.
- Choose Xbox PC, Steam or Manual for each profile. New profiles suggest Manual when both stores or neither store are detected.
- Request Retold through Steam after preloading, or use the Manual countdown to open the game yourself. Automatic Steam startup still needs verification on a Steam installation.
- Keep existing Xbox profiles and shortcuts. Check both game processes before starting and show store-specific errors. Explain the model manifest filter in the editor.
- Use `launch --target` after the mod identifiers and before the hold option. Saved launches and shortcuts use the profile's launch method. Diagnostics report the automatic target.

## 0.1.0-beta.1 (2026-12-22)

The first Windows x64 preview targets the Xbox PC edition of Age of Mythology: Retold.

### Desktop experience

- Choose English or Spanish in the editor. The selection is saved separately from profiles.
- Identify MythLoader by its custom application and shortcut icon. Check the version in either window or with `--version`.
- Follow real file and byte counts during a preload and a countdown after Windows accepts the launch. Release files early without closing Retold.
- Follow the setup guide and FAQ with screenshots of synthetic profiles.

### Earlier development milestones

1. Added offline discovery, validation and bounded reading of additive model and animation manifests.
2. Added read-only activation checks for installed local and subscribed mods and launch through the registered Xbox PC entry.
3. Added the WPF profile editor, multiple-mod selections, conflict checks and desktop shortcuts.
4. Added baseline, read-and-release and held diagnostics, synthetic tests and verified self-contained ZIP packaging.

### Known limits

- Startup reliability after a reboot, other machines and Steam remain unverified.
- MythLoader is available under the MIT license. The unsigned preview includes third-party components under separate terms. See LICENSE-REVIEW.md in the ZIP.
