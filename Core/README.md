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

Install licensed Odin Inspector 4.1 and define `ODIN_INSPECTOR_4_1`. Dependencies are resolved from the RiseOn registry.

## Installation

<!-- riseon:self-install -->
```json
{"com.riseon.audio": "5.0.13"}
```
<!-- /riseon:self-install -->

For a Git install use `https://github.com/riseongamestudio/Audio.git?path=/Core`. For a local install use `file:D:/path/to/Audio/Core`.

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

## Components

The package contains pooled effects, music playback, scene integration, and build validation.

Debug commands are optional and support `com.riseon.debug` versions `>=5.0.0 <6.0.0` (the settings installer defaults to `5.0.8`). The bridge compiles in the Editor and in players with `DEBUG_TOOLS`; it stays inactive until Audio finishes booting. Debug is not a required package dependency.

Preview ownership uses Unity 6.7 `EntityId` values directly. Audio Random Container authoring validation targets the Unity 6000.7 schema.

## Change log

See `Core/CHANGELOG.md`.

## License

See `LICENSE.md`.
