﻿﻿using System;
using RiseOn.Serialization;
using UnityEngine;
using UnityEngine.Audio;

namespace RiseOn.Audio {
    [Serializable]
    public struct SfxOptions {
        public SerNullable<float> Gain;
        public SerNullable<float> Pitch;
        public SerNullable<bool> Loop;
        public SerNullable<float> Cooldown;
        internal SfxOptions Over(SfxOptions inherited) {
            return new() { Gain = Gain.HasValue ? Gain : inherited.Gain, Pitch = Pitch.HasValue ? Pitch : inherited.Pitch,
                Loop = Loop.HasValue ? Loop : inherited.Loop, Cooldown = Cooldown.HasValue ? Cooldown : inherited.Cooldown };
        }
    }
    [Serializable]
    public struct MusicOptions { public SerNullable<float> Gain; }
    [Serializable]
    public struct Sfx {
        [SerializeField] private AudioResource resource;
        [SerializeField] private SfxOptions overrides;
        public AudioResource Resource => resource;
        public SfxOptions Overrides => overrides;
        public Sfx(AudioResource resource, SfxOptions overrides = default) { this.resource = resource; this.overrides = overrides; }
    }
    [Serializable]
    public struct Music {
        [SerializeField] private AudioResource resource;
        [SerializeField] private MusicOptions overrides;
        public AudioResource Resource => resource;
        public MusicOptions Overrides => overrides;
        public Music(AudioResource resource, MusicOptions overrides = default) { this.resource = resource; this.overrides = overrides; }
    }
    internal readonly struct ResolvedSfx {
        internal readonly float gain, pitch, cooldown;
        internal readonly bool loop;
        internal ResolvedSfx(SfxOptions options) {
            gain = options.Gain.GetValueOrDefault(1); pitch = options.Pitch.GetValueOrDefault(1);
            cooldown = options.Cooldown.GetValueOrDefault(0.04f); loop = options.Loop.GetValueOrDefault(false);
            AudioValidation.Gain(gain); AudioValidation.Pitch(pitch); AudioValidation.Seconds(cooldown);
        }
    }
    internal static class AudioValidation {
        internal static ResolvedSfx Resolve(Sfx sound, SfxOptions defaults, SfxOptions options = default) {
            Resource(sound.Resource);
            var local = options.Over(sound.Overrides);
            if (sound.Resource is not AudioClip && local.Loop.HasValue) throw new ArgumentException("ARC SFX does not accept a Loop override. Use a Manual container.");
            var resolved = new ResolvedSfx(local.Over(defaults));
            if (sound.Resource is not AudioClip && resolved.loop) throw new ArgumentException("ARC SFX requires effective Loop=false.");
            return resolved;
        }
        internal static void Finite(float value) { if (float.IsNaN(value) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value), "Audio values must be finite."); }
        internal static void Gain(float value) { Finite(value); if (value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value), "Gain must be in [0, 1]."); }
        internal static void Pitch(float value) { Finite(value); if (value <= 0 || value > 3) throw new ArgumentOutOfRangeException(nameof(value), "Pitch must be in (0, 3]."); }
        internal static void Seconds(float value) { Finite(value); if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), "Seconds must be nonnegative."); }
        internal static void Resource(AudioResource resource) { if (!resource) throw new ArgumentException("An audio resource is required.", nameof(resource)); }
    }
}