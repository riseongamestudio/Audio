# RiseOn Audio Core

Audio playback and authoring for Unity 6000.7.0f1.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

| Dependency | Installation | Purpose |
|---|---|---|
| Unity 6000.7.0f1 or newer | Unity Hub | Editor and builds |
| [Odin Inspector](https://odininspector.com) 4.1 | By hand from the Asset Store, before this package | Editor controls; every RiseOn package requires it |
| `com.cysharp.unitask` | Automatic, OpenUPM registry | Async API |
| `com.riseon.core` | Automatic, RiseOn registry | Settings pages and shared utilities |
| `com.riseon.core.pause` | Automatic, RiseOn registry | Pauses audio with the game |
| `com.riseon.bootstrap` | Automatic, RiseOn registry | Initializes audio at boot |
| `com.riseon.serialization` | Automatic, RiseOn registry | Settings types |
| `com.annulusgames.lit-motion` | Automatic, OpenUPM registry | Animation |
| `com.unity.modules.audio` | Automatic, built into Unity | Unity audio |

The `ODIN_INSPECTOR_4_1` scripting symbol must be defined.

## Installation

Install Odin Inspector first. Then add this to `Packages/manifest.json`. Keep the registries and packages the project already has.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.cysharp", "com.annulusgames"] }
  ],
  "dependencies": {
    "com.riseon.audio": "5.0.13"
  }
}
```
<!-- /riseon:self-install -->

Git: in Package Manager, choose **Add package from git URL** and enter `https://github.com/riseongamestudio/Audio.git?path=/Core`. Keep the registries above: the dependencies come from them.

Local: set the dependency to a `file:` path, `"com.riseon.audio": "file:D:/path/to/Audio/Core"`. Keep the registries above: the dependencies come from them.

## Overview

Author an audio catalog in Project Settings > RiseOn > Audio, apply it, then use the generated keys.

## Quick start

Use `SfxKeys` and `MusicKeys` with the Audio SDK after applying settings.

### Headless authoring actions

The Editor registers typed, read-only-preview actions for the official Unity CLI:

- `audio.settings.create` creates the project-owned authoring asset and mixer template without replacing an existing folder.
- `audio.settings.validate` checks the authoring data, mixer/resources, generated keys and applied runtime asset without writing.
- `audio.catalog.preview` lists the exact generated/runtime outputs and refuses key renames that need caller refactoring.
- `audio.catalog.apply` rechecks the preview revision and output allowlist, then invokes the same Audio compiler as Project Settings. It never opens a modal or rewrites caller scripts.

Preview every mutation and apply the returned plan with its revision and request ID. A stale plan is rejected; an unchanged catalog is a `noOp`.

```csharp
using RiseOn.Audio;
using Game.Audio;   // the code namespace set on the Audio page
using UnityEngine;

public sealed class MenuAudio : MonoBehaviour {
    private MusicHandle music;

    private void Start() {
        music = AudioSdk.PushMusic(MusicKeys.Menu);   // row "Menu" of your Music catalog
    }

    public void Click() => AudioSdk.PlaySfx(SfxKeys.Click);   // row "Click" of your SFX catalog

    private void OnDestroy() => music.Dispose();
}
```

## Components

The package contains pooled effects, music playback, scene integration, and build validation.

Debug commands are optional and need `com.riseon.debug` (the settings installer adds it). The bridge compiles in the Editor and in players with `DEBUG_TOOLS`; it stays inactive until Audio finishes booting. Debug is not a required package dependency.

Preview ownership uses Unity 6.7 `EntityId` values directly. Audio Random Container authoring validation targets the Unity 6000.7 schema.

## Change log

See `Core/CHANGELOG.md`.

## License

See `LICENSE.md`.
