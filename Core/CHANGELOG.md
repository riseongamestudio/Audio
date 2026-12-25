# Audio Core change log

## [7.0.2] - 2026-12-25

- A checkout that changes line endings, which Git does on Windows, no longer makes the generated keys look edited or out of date.

## [7.0.1] - 2026-12-25

- The popup for a failed start, when chosen in the step's settings, has its own words instead of a general message.

## [7.0.0] - 2026-12-23

- **Breaking:** needs RiseOn.Bootstrap 9. What happens when the step fails is now chosen in the step's own settings on the Bootstrap page. The default is to continue, as before.
- **Breaking:** scene music needs RiseOn.Scene 6.

## [6.0.2] - 2026-12-23

- Fixed: with Scene 5 installed, Audio Settings reported an unsupported Scene version, hid the scene music and offered to install Scene 4.

## [6.0.1] - 2026-12-23

- Same package content as 6.0.0; the repository contract checks now match it.

## [6.0.0] - 2026-12-23

- **Breaking:** `AudioSdk.ObserveSettings(callback)` -> the `AudioSdk.SettingsChanged` event. It does not replay the current volumes: read `AudioSdk.Settings`, which no longer throws before audio is ready.
- **Breaking:** `AudioSdk.ObserveReady(callback)` is removed; use `await AudioSdk.Boot.WhenReady()`.
- **Breaking:** the Audio Key Migration menus are removed.
- **Breaking:** `PlayStatus` -> `PlayCode` and `PlayResult.Status` -> `Code`; `IsSuccess` is true for Accepted and AlreadyPlaying.
- **Breaking:** `Task<PlayResult> PlaySfxDelayed(sound, seconds, lifetime, options)` -> `UniTask<PlayResult> PlaySfxDelayedAsync(sound, seconds, options, token)`; the token moved last.
- The link to Bootstrap is the shared one, in the same place on every settings page.

## [5.0.13] - 2026-12-20

- Require Core 8.0.21 so serialized CLI previews preserve unknown file hashes during Apply.

## [5.0.12] - 2026-12-20

- Add typed, headless Core AI CLI actions to create, validate, preview and apply Audio authoring and generated catalog outputs.
- Bind Apply to a fresh revision and explicit output allowlist, reject key renames that require caller refactoring, and avoid no-op rewrites or modal dialogs.

## [5.0.11] - 2026-12-20

- Enable the optional Debug bridge for Debug 5.x and update its settings installer, compatibility tests, and matrix profile to Debug 5.0.8.
- Use Unity 6.7 EntityId directly for preview ownership and remove the older Editor/schema branches.
- Reconcile the released Unity 6.7 fixes with default-branch dependency upgrades and workflow pins.

## [5.0.10] - 2026-12-19

- Parse Unity 6.7 serialized EntityId values as 64-bit identifiers.
- Require Odin Inspector 4.1 through `ODIN_INSPECTOR_4_1`.


## [5.0.5] - 2026-12-18

- Require Odin Inspector 4.1 and the corrected Unity 6.7 dependency closure.


## [5.0.3] - 2026-12-18

- Publish with the corrected UPM release workflow pin.

## [5.0.2] - 2026-12-18

- Pin the UPM release tooling used for the served package artifact.

## [5.0.1] - 2026-12-18

- Publish the Odin Inspector 4 and Unity 6.7 dependency closure.

## [5.0.0] - 2026-12-18

### Changed

- Raise the minimum Unity Editor to 6000.7.0f1 and migrate Core, Bootstrap, Serialization and Core.Pause dependencies to the current major wave.

## [4.0.0] - 2026-12-08


This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.
This note is retained for historical package context.

## [3.0.0] - 2026-12-08

This note is retained for historical package context.

This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.
This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.

## [2.0.0] - 2026-12-07

This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.
This note is retained for historical package context.

## [1.1.1] - 2026-12-06

This note is retained for historical package context.

This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.

## [1.1.0] - 2026-12-05

This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.

## [1.0.0] - 2026-12-05

This note is retained for historical package context.

This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.
