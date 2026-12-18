
# RiseOn Audio

This note is retained for historical package context.

## Contents

This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
- [Scene music](#scene-music)
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.

## Requirements

This note is retained for historical package context.
|---|---|---|---|
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This line is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.
This note is retained for historical package context.

## Installation

This note is retained for historical package context.

<!-- riseon:self-install -->
```json
{"scopedRegistries":[{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon"]}],"dependencies":{"com.riseon.audio":"5.0.6"}}
```
<!-- /riseon:self-install -->

This note is retained for historical package context.

```json
{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon"]}
```

This note is retained for historical package context.

```json
{"name":"OpenUPM","url":"https://package.openupm.com","scopes":["com.annulusgames","com.cysharp"]}
```

This note is retained for historical package context.

This note is retained for historical package context.

## Overview

This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.

## Quick start

This note is retained for historical package context.

This note is retained for historical package context.

```csharp
using RiseOn.Audio;
using Game.Audio;

var result = AudioSdk.PlaySfx(SfxKeys.Click);
This line is retained for historical package context.
var loop = AudioSdk.PlaySfx(loopResource, new SfxOptions { Loop = true });
loop.Handle.Stop();
```

This note is retained for historical package context.

This note is retained for historical package context.

```csharp
[SerializeField] private EnumMap<LevelSfx, Sfx> sounds = new();
public void Play(LevelSfx key) {
    AudioSdk.PlaySfx(sounds[key]);
}
```

This note is retained for historical package context.

```csharp
var result = await AudioSdk.PlaySfxDelayed(sound, 0.2f, lifetime.Token);
result.Handle.Stop();
```

This note is retained for historical package context.

```csharp
using (AudioSdk.PushMusic(music)) {
    await PlayThisContext(lifetime.Token);
}
AudioSdk.SetMusicPitch(1.2f);
// Restore pitch when the game mode ends.
AudioSdk.SetMusicPitch(1f);
```

This note is retained for historical package context.

```csharp
AudioSdk.SetVolume(AudioGroup.Music, 0);
AudioSdk.SaveSettings();
using var subscription = AudioSdk.ObserveSettings(snapshot => SaveGamePreferences(snapshot));
```

This note is retained for historical package context.

```csharp
using var pause = RiseOn.Core.Pause.IAudioPauseHandler.Pause();
await ShowPauseMenu();
```

This note is retained for historical package context.

This note is retained for historical package context.

## Scene music

This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.

## Components

This note is retained for historical package context.
|---|---|
| `AudioSdk` | Ba overload key/resource/struct, settings, pitch, sticky subscriptions |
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

## Change log

This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.

This note is retained for historical package context.

## License

This note is retained for historical package context.

This package requires a licensed Odin Inspector installation. Install the Git package from the repository path `/Core` or install the local package folder directly.
Install through a Git package URL or use the local package folder at Core.
Git installation URL: https://github.com/riseongamestudio/Audio.git?path=/Core
Local installation uses `"com.riseon.audio":"file:D:/Unity/Projects/Audio/Core"`.
