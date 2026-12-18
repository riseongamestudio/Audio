﻿﻿using System;
namespace RiseOn.Audio {
    public enum AudioGroup { Master, Music, Sfx }
    internal enum OverflowPolicy { DropNew, StealOldest }
    [Serializable]
    public struct AudioSettingsSnapshot : IEquatable<AudioSettingsSnapshot> {
        public int SchemaVersion;
        public float Master;
        public float Music;
        public float Sfx;
        public static AudioSettingsSnapshot Default => new() { SchemaVersion = 1, Master = 1, Music = 1, Sfx = 1 };
        internal void Validate() { if (SchemaVersion is not 1) throw new ArgumentException("Unsupported audio settings schema."); AudioValidation.Gain(Master); AudioValidation.Gain(Music); AudioValidation.Gain(Sfx); }
        internal float Get(AudioGroup group) { return group switch { AudioGroup.Master => Master, AudioGroup.Music => Music, AudioGroup.Sfx => Sfx, _ => throw new ArgumentOutOfRangeException(nameof(group)) }; }
        internal void Set(AudioGroup group, float value) { switch (group) { case AudioGroup.Master: Master = value; break; case AudioGroup.Music: Music = value; break; case AudioGroup.Sfx: Sfx = value; break; default: throw new ArgumentOutOfRangeException(nameof(group)); } }
        public bool Equals(AudioSettingsSnapshot other) => SchemaVersion == other.SchemaVersion && Master.Equals(other.Master) && Music.Equals(other.Music) && Sfx.Equals(other.Sfx);
        public override bool Equals(object obj) => obj is AudioSettingsSnapshot other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(SchemaVersion, Master, Music, Sfx);
    }
}