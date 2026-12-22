using System;
namespace RiseOn.Audio {
    public enum PlayCode { Accepted, AlreadyPlaying, Cooldown, VoiceLimit, PendingLimit, Muted, ResourceFailed, NotConfigured }
    public readonly struct PlayResult {
        public PlayCode Code { get; }
        /// <summary>The sound is playing: it started now or a loop of it already was.</summary>
        public bool IsSuccess => Code is PlayCode.Accepted or PlayCode.AlreadyPlaying;
        public SfxHandle Handle { get; }
        internal PlayResult(PlayCode code, SfxHandle handle = default) { Code = code; Handle = handle; }
        public override string ToString() { return Code.ToString(); }
    }
    public readonly struct SfxHandle {
        private readonly long session;
        private readonly int slot;
        private readonly long generation;
        internal SfxHandle(long session, int slot, long generation) { this.session = session; this.slot = slot; this.generation = generation; }
        public void Stop() { AudioSdk.Stop(session, slot, generation); }
        /// <summary>True while the original voice is owned, including while paused or silent.</summary>
        public bool IsActive => Owner != null;
        /// <summary>Change this voice's gain in [0, 1] without restarting it. Returns false after release.</summary>
        public bool SetGain(float gain) => Owner?.SetVoiceGain(slot, gain) ?? false;
        /// <summary>Change this voice's pitch in (0, 3] without restarting it. Returns false after release.</summary>
        public bool SetPitch(float pitch) => Owner?.SetVoicePitch(slot, pitch) ?? false;
        private AudioManager Owner {
            get {
                var manager = AudioSdk.manager;
                if (!manager || manager.session != session) return null;
                manager.CheckThread();
                return manager.IsActive(slot, generation) ? manager : null;
            }
        }
    }
    public readonly struct MusicHandle : IDisposable {
        private readonly long session;
        private readonly long entry;
        internal MusicHandle(long session, long entry) { this.session = session; this.entry = entry; }
        public void Dispose() { AudioSdk.Remove(session, entry); }
    }
}