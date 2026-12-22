using System;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Audio;
namespace RiseOn.Audio {
    public static class AudioSdk {
        private static readonly List<Action> readyObservers = new();
        private static readonly List<Action<AudioSettingsSnapshot>> settingsObservers = new();
        private static AudioSettingsSnapshot? initial;
        private static long sequence;
        internal static AudioManager manager;
        // Audio is installed without a usable setup: calls do nothing, volumes keep their last value.
        private static bool off;
        private static PlayResult NotConfigured => new(PlayCode.NotConfigured);
        public static AudioBootStep Boot { get; } = new();
        public static bool IsReady => manager && manager.ready;
        public static AudioSettingsSnapshot Settings => off ? initial ?? AudioSettingsSnapshot.Default : Current.snapshot;
        internal static AudioManager Current { get { if (!IsReady) throw new InvalidOperationException("AudioBootStep must finish before using AudioSdk."); manager.CheckThread(); return manager; } }
        public static PlayResult PlaySfx(SfxKey key, SfxOptions options = default) { if (off) return NotConfigured; var state = Current; return state.Play(state.config.Resolve(key), options); }
        public static PlayResult PlaySfx(AudioResource resource, SfxOptions options = default) { return off ? NotConfigured : Current.Play(new Sfx(resource), options); }
        public static PlayResult PlaySfx(Sfx sound, SfxOptions options = default) { return off ? NotConfigured : Current.Play(sound, options); }
        /// <summary>Plays after the delay. The token is the owner's lifetime and must be cancellable: canceling it drops the sound and throws OperationCanceledException.</summary>
        public static UniTask<PlayResult> PlaySfxDelayedAsync(SfxKey key, float seconds, CancellationToken token) { return PlaySfxDelayedAsync(key, seconds, default, token); }
        public static UniTask<PlayResult> PlaySfxDelayedAsync(SfxKey key, float seconds, SfxOptions options, CancellationToken token) { if (off) return UniTask.FromResult(NotConfigured); var state = Current; return state.Delay(state.config.Resolve(key), seconds, token, options); }
        public static UniTask<PlayResult> PlaySfxDelayedAsync(AudioResource resource, float seconds, CancellationToken token) { return PlaySfxDelayedAsync(resource, seconds, default, token); }
        public static UniTask<PlayResult> PlaySfxDelayedAsync(AudioResource resource, float seconds, SfxOptions options, CancellationToken token) { if (off) return UniTask.FromResult(NotConfigured); return Current.Delay(new Sfx(resource), seconds, token, options); }
        public static UniTask<PlayResult> PlaySfxDelayedAsync(Sfx sound, float seconds, CancellationToken token) { return PlaySfxDelayedAsync(sound, seconds, default, token); }
        public static UniTask<PlayResult> PlaySfxDelayedAsync(Sfx sound, float seconds, SfxOptions options, CancellationToken token) { if (off) return UniTask.FromResult(NotConfigured); return Current.Delay(sound, seconds, token, options); }
        public static void StopSfx(SfxKey key) { if (off) return; var state = Current; state.StopResource(state.config.Resolve(key).Resource); }
        public static void StopSfx(AudioResource resource) { if (off) return; Current.StopResource(resource); }
        public static void StopSfx(Sfx sound) { if (off) return; Current.StopResource(sound.Resource); }
        public static MusicHandle PushMusic(MusicKey key) { if (off) return default; var state = Current; return state.Push(state.config.Resolve(key)); }
        public static MusicHandle PushMusic(AudioResource resource) { return off ? default : Current.Push(new Music(resource)); }
        public static MusicHandle PushMusic(Music sound) { return off ? default : Current.Push(sound); }
        public static void SetMusicPitch(float multiplier) { if (off) return; Current.SetPitch(multiplier); }
        public static void SetVolume(AudioGroup group, float value01) { AudioValidation.Gain(value01); var next = Settings; next.Set(group, value01); ApplySettings(next); }
        public static float GetVolume(AudioGroup group) { return Settings.Get(group); }
        public static void ApplySettings(AudioSettingsSnapshot snapshot) {
            snapshot.Validate();
            if (!IsReady) { if (manager) manager.CheckThread(); initial = snapshot; if (off) NotifySettings(snapshot); return; }
            Current.Apply(snapshot);
        }
        /// <summary>Call when a slider gesture or another volume edit finishes.</summary>
        public static void SaveSettings() { if (!off) Current.Save(); }
        public static IDisposable ObserveReady(Action callback) {
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            readyObservers.Add(callback);
            try { if (IsReady) callback(); } catch { readyObservers.Remove(callback); throw; }
            return new Subscription(() => readyObservers.Remove(callback));
        }
        public static IDisposable ObserveSettings(Action<AudioSettingsSnapshot> callback) {
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            settingsObservers.Add(callback);
            try { if (IsReady || off) callback(Settings); } catch { settingsObservers.Remove(callback); throw; }
            return new Subscription(() => settingsObservers.Remove(callback));
        }
        internal static void TurnOff() { off = true; NotifySettings(Settings); }
        internal static void NotifySettings(AudioSettingsSnapshot snapshot) { foreach (var callback in settingsObservers.ToArray()) { try { callback(snapshot); } catch (Exception error) { UnityEngine.Debug.LogException(error); } } }
        internal static void NotifyReady() { NotifySettings(manager.snapshot); foreach (var callback in readyObservers.ToArray()) { try { callback(); } catch (Exception error) { UnityEngine.Debug.LogException(error); } } }
        internal static long NewSession() { return Interlocked.Increment(ref sequence); }
        internal static AudioSettingsSnapshot? Initial => initial;
        internal static void Stop(long session, int slot, long generation) { if (!manager || manager.session != session) return; manager.CheckThread(); manager.Stop(slot, generation); }
        internal static void Remove(long session, long entry) { if (!manager || manager.session != session) return; manager.CheckThread(); manager.Remove(entry); }
        internal static void SetBackground(Music? music) { if (off) return; Current.SetBackground(music); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Shutdown(); initial = null; readyObservers.Clear(); settingsObservers.Clear(); }
        internal static void Shutdown() {
            off = false;
            if (manager) {
                var old = manager; manager = null;
                try { old.Shutdown(); }
                finally { if (old) { if (Application.isPlaying) UnityEngine.Object.Destroy(old.gameObject); else UnityEngine.Object.DestroyImmediate(old.gameObject); } }
            }
        }
        private sealed class Subscription : IDisposable {
            private Action release;
            internal Subscription(Action release) { this.release = release; }
            public void Dispose() { var action = release; release = null; action?.Invoke(); }
        }
    }
}