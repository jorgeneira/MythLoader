# MythLoader change history

## 0.1.0-beta.1 (unreleased)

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
