﻿﻿using System;
using UnityEngine;
namespace RiseOn.Audio {
    [Serializable]
    public struct SfxKey : IEquatable<SfxKey> {
        [SerializeField] private string guid;
        public SfxKey(string guid) { if (!System.Guid.TryParseExact(guid, "N", out var parsed)) throw new ArgumentException("An immutable catalog GUID is required.", nameof(guid)); this.guid = parsed.ToString("N"); }
        public bool Equals(SfxKey other) => string.Equals(Guid, other.Guid, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is SfxKey key && Equals(key);
        public override int GetHashCode() => Guid == null ? 0 : StringComparer.Ordinal.GetHashCode(Guid);
        public override string ToString() => Guid ?? "None";
        public static bool operator ==(SfxKey left, SfxKey right) => left.Equals(right);
        public static bool operator !=(SfxKey left, SfxKey right) => !left.Equals(right);
        internal string Guid => string.IsNullOrEmpty(guid) ? null : guid;
    }
}