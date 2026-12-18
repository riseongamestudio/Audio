﻿﻿using System;
using UnityEngine;
namespace RiseOn.Audio {
    [Serializable]
    public struct MusicKey : IEquatable<MusicKey> {
        [SerializeField] private string guid;
        public MusicKey(string guid) { if (!System.Guid.TryParseExact(guid, "N", out var parsed)) throw new ArgumentException("An immutable catalog GUID is required.", nameof(guid)); this.guid = parsed.ToString("N"); }
        public bool Equals(MusicKey other) => string.Equals(Guid, other.Guid, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is MusicKey key && Equals(key);
        public override int GetHashCode() => Guid == null ? 0 : StringComparer.Ordinal.GetHashCode(Guid);
        public override string ToString() => Guid ?? "None";
        public static bool operator ==(MusicKey left, MusicKey right) => left.Equals(right);
        public static bool operator !=(MusicKey left, MusicKey right) => !left.Equals(right);
        internal string Guid => string.IsNullOrEmpty(guid) ? null : guid;
    }
}