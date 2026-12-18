﻿﻿using System;
namespace RiseOn.Audio {
    public enum PlayStatus { Accepted, AlreadyPlaying, Cooldown, VoiceLimit, PendingLimit, Muted, ResourceFailed }
    public readonly struct PlayResult {
        public PlayStatus Status { get; }
        public SfxHandle Handle { get; }
        internal PlayResult(PlayStatus status, SfxHandle handle = default) { Status = status; Handle = handle; }
    }
    public readonly struct SfxHandle {
        private readonly long session;
        private readonly int slot;
        private readonly long generation;
        internal SfxHandle(long session, int slot, long generation) { this.session = session; this.slot = slot; this.generation = generation; }
        public void Stop() { AudioSdk.Stop(session, slot, generation); }
        internal bool IsActive => AudioSdk.manager && AudioSdk.manager.session == session && AudioSdk.manager.IsActive(slot, generation);
    }
    public readonly struct MusicHandle : IDisposable {
        private readonly long session;
        private readonly long entry;
        internal MusicHandle(long session, long entry) { this.session = session; this.entry = entry; }
        public void Dispose() { AudioSdk.Remove(session, entry); }
    }
}