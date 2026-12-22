using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Threading.Tasks;
using LitMotion;
using RiseOn.Core.Pause;
using UnityEngine;
using UnityEngine.Audio;

namespace RiseOn.Audio {
    internal sealed class AudioManager : MonoBehaviour {
        internal const string PrefsKey = "RiseOn.Audio";
        private sealed class Voice {
            internal AudioSource source;
            internal bool active, loop, queued, observed;
            internal long generation, order;
            internal int frame;
            internal double dsp;
        }
        private sealed class LastStart { internal double time; }
        private sealed class Pending {
            internal Sfx sound;
            internal SfxOptions options;
            internal float remaining;
            internal int canceled;
            internal CancellationToken token;
            internal CancellationTokenRegistration registration;
            internal UniTaskCompletionSource<PlayResult> completion = new();
        }
        private sealed class MusicEntryState { internal long id; internal Music sound; }
        internal AudioConfiguration config;
        internal AudioSettingsSnapshot snapshot;
        internal long session;
        internal bool ready, started;
        private AudioSettings settings;
        private readonly List<Voice> voices = new();
        private readonly List<Pending> pending = new();
        private readonly List<Pending> visited = new();
        private readonly List<MusicEntryState> stack = new();
        private ConditionalWeakTable<AudioResource, LastStart> cooldown = new();
        // LitMotion retains registered storage; reuse one dispatcher across boot attempts.
        private static readonly ManualMotionDispatcher fades = new();
        private readonly Voice[] music = new Voice[2];
        private Music? background;
        private long entrySequence, startSequence, topId = long.MinValue, fadeGeneration;
        private int target = -1, thread;
        private float pitch = 1;
        private bool paused, dirty, disposed, skipFrame;
        private MotionHandle fade;
        internal int Drops { get; private set; }
        internal int Cooldowns { get; private set; }
        internal int Steals { get; private set; }
        internal int Created => voices.Count;
        internal int Active => voices.Count(voice => voice.active);
        internal int PendingCount => pending.Count;
        internal int MusicCount => stack.Count;
        internal string Inspect() {
            return $"SFX {Active}/{Created}/{config.maximum}; pending {pending.Count}; drops {Drops}; cooldowns {Cooldowns}; steals {Steals}; background {(background?.Resource ? background.Value.Resource.name : "None")}; stack " +
                string.Join(" > ", stack.Select(entry => entry.id + ": " + entry.sound.Resource.name));
        }
        internal void CheckThread() { if (Thread.CurrentThread.ManagedThreadId != thread) throw new InvalidOperationException("Call AudioSdk and handles on Unity's main thread."); }
        internal void Initialize(AudioSettings source) {
            thread = Thread.CurrentThread.ManagedThreadId; session = AudioSdk.NewSession();
            settings = Instantiate(source); settings.hideFlags = HideFlags.DontSave; config = settings.data;
            config.Validate(); paused = IAudioPauseHandler.IsPaused;
            for (var i = 0; i < config.preallocated; i++) voices.Add(CreateVoice("SFX " + i, "Sfx"));
            for (var i = 0; i < 2; i++) music[i] = CreateVoice("Music " + i, "Music");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.pauseStateChanged += EditorPauseChanged;
#endif
        }
        private void Start() { started = true; }
        internal void FinishBoot(AudioSettingsSnapshot? initial) {
            if (!started) throw new InvalidOperationException("Audio mixer volume must be applied at Start or later.");
            var next = config.saveVolume
                ? PlayerPrefs.HasKey(PrefsKey) ? JsonUtility.FromJson<AudioSettingsSnapshot>(PlayerPrefs.GetString(PrefsKey)) : AudioSettingsSnapshot.Default
                : initial ?? throw new InvalidOperationException("Automatic volume saving is disabled. Call AudioSdk.ApplySettings(snapshot) before audio boot finishes.");
            next.Validate(); snapshot = next; WriteVolumes(); dirty = false;
            background = config.defaultMusic.Guid == null ? null : config.Resolve(config.defaultMusic);
            if (background.HasValue) ValidateMusic(background.Value);
            ready = true; RefreshMusic();
        }
        private Voice CreateVoice(string label, string lane) {
            var child = new GameObject(label); child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>(); source.playOnAwake = false;
            var voice = new Voice { source = source }; ResetSource(voice, lane); return voice;
        }
        private void ResetSource(Voice voice, string lane) {
            if (!voice.source) throw new InvalidOperationException("An Audio source was destroyed externally. Audio does not replace damaged slots.");
            var source = voice.source; source.Stop(); source.resource = null; source.loop = false;
            source.volume = 1; source.pitch = lane is "Music" ? pitch : 1; source.spatialBlend = 0; source.panStereo = 0;
            source.playOnAwake = false; source.ignoreListenerPause = false; source.ignoreListenerVolume = false;
            source.bypassEffects = false; source.bypassListenerEffects = false; source.bypassReverbZones = false;
            source.spatialize = false; source.spatializePostEffects = false; source.dopplerLevel = 0;
            source.outputAudioMixerGroup = config.Group(lane); source.mute = Muted(lane);
            voice.active = voice.queued = voice.observed = voice.loop = false;
        }
        private void ValidateVoice(Voice voice, string lane) {
            var source = voice.source;
            if (!source || !source.enabled || !source.gameObject.activeInHierarchy || source.playOnAwake || source.spatialBlend is not 0 || source.ignoreListenerPause || source.outputAudioMixerGroup != config.Group(lane))
                throw new InvalidOperationException("An Audio-owned source was changed externally. Use AudioSdk and its handles.");
        }
        private ResolvedSfx Resolve(Sfx sound, SfxOptions options) {
            var resolved = AudioValidation.Resolve(sound, config.defaults, options);
            ValidateResource(sound.Resource, false);
            return resolved;
        }
        private static void ValidateResource(AudioResource resource, bool forMusic) {
#if UNITY_EDITOR
            if (resourceValidator != null) resourceValidator(resource, forMusic);
#endif
        }
#if UNITY_EDITOR
        internal static Action<AudioResource, bool> resourceValidator;
#endif
        internal PlayResult Play(Sfx sound, SfxOptions options) {
            CheckThread(); var resolved = Resolve(sound, options); var resource = sound.Resource;
            if (resource is AudioClip { loadState: AudioDataLoadState.Failed }) return new(PlayCode.ResourceFailed);
            if (!resolved.loop && Muted("Sfx")) return new(PlayCode.Muted);
            for (var i = 0; i < voices.Count; i++) {
                var active = voices[i];
                if (resolved.loop && active.active && active.loop && active.source.resource == resource) return new(PlayCode.AlreadyPlaying, new(session, i, active.generation));
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (cooldown.TryGetValue(resource, out var previous) && now - previous.time < resolved.cooldown) { ++Cooldowns; return new(PlayCode.Cooldown); }
            Reclaim();
            int index = voices.FindIndex(voice => !voice.active);
            if (index < 0 && voices.Count < config.maximum) { index = voices.Count; voices.Add(CreateVoice("SFX " + index, "Sfx")); }
            if (index < 0 && config.overflow is OverflowPolicy.StealOldest) {
                long oldest = long.MaxValue;
                for (var i = 0; i < voices.Count; i++) if (!voices[i].loop && voices[i].order < oldest) { oldest = voices[i].order; index = i; }
                if (index >= 0) { Clear(voices[index], "Sfx"); ++Steals; }
            }
            if (index < 0) { ++Drops; return new(PlayCode.VoiceLimit); }
            var selected = voices[index]; ValidateVoice(selected, "Sfx"); ResetSource(selected, "Sfx");
            ++selected.generation; selected.active = true; selected.loop = resolved.loop;
            selected.order = ++startSequence; selected.source.resource = resource;
            selected.source.volume = resolved.gain; selected.source.pitch = resolved.pitch;
            selected.source.loop = resource is AudioClip && resolved.loop;
            Begin(selected);
            cooldown.GetValue(resource, _ => new LastStart()).time = now;
            return new(PlayCode.Accepted, new(session, index, selected.generation));
        }
        private void Begin(Voice voice) {
            voice.queued = paused; voice.frame = Time.frameCount; voice.dsp = UnityEngine.AudioSettings.dspTime;
            if (!paused) { voice.source.Play(); voice.observed = voice.source.isPlaying; }
        }
        internal bool IsActive(int slot, long generation) { return slot >= 0 && slot < voices.Count && voices[slot].generation == generation && voices[slot].active; }
        internal bool SetVoiceGain(int slot, float gain) {
            AudioValidation.Gain(gain);
            voices[slot].source.volume = gain;
            return true;
        }
        internal bool SetVoicePitch(int slot, float pitch) {
            AudioValidation.Pitch(pitch);
            voices[slot].source.pitch = pitch;
            return true;
        }
        internal void Stop(int slot, long generation) { if (slot >= 0 && slot < voices.Count && voices[slot].generation == generation && voices[slot].active) Clear(voices[slot], "Sfx"); }
        internal void StopResource(AudioResource resource) {
            CheckThread(); AudioValidation.Resource(resource);
            foreach (var voice in voices) if (voice.active && voice.source.resource == resource) Clear(voice, "Sfx");
            foreach (var item in pending.ToArray()) {
                var index = pending.IndexOf(item);
                if (index >= 0 && item.sound.Resource == resource) FinishPending(index, true);
            }
        }
        private void Clear(Voice voice, string lane) { ++voice.generation; ResetSource(voice, lane); }
        private void Reclaim() {
            if (paused || AudioListener.pause) return;
            foreach (var voice in voices) {
                if (!voice.active || voice.loop || voice.queued) continue;
                if (!voice.source) throw new InvalidOperationException("An Audio-owned source was destroyed.");
                if (voice.source.isPlaying) { voice.observed = true; continue; }
                if (voice.frame == Time.frameCount || UnityEngine.AudioSettings.dspTime <= voice.dsp) continue;
                if (voice.source.resource is not AudioClip && !voice.observed) continue;
                if (voice.source.resource is AudioClip clip) {
                    if (clip.loadState is AudioDataLoadState.Loading or AudioDataLoadState.Unloaded) continue;
                    if (!voice.observed && UnityEngine.AudioSettings.dspTime - voice.dsp < clip.length / voice.source.pitch) continue;
                }
                Clear(voice, "Sfx");
            }
        }
        internal UniTask<PlayResult> Delay(Sfx sound, float seconds, CancellationToken token, SfxOptions options) {
            CheckThread(); _ = Resolve(sound, options); AudioValidation.Seconds(seconds);
            if (!token.CanBeCanceled) throw new ArgumentException("A cancellable owner lifetime is required.", nameof(token));
            if (token.IsCancellationRequested) return UniTask.FromCanceled<PlayResult>(token);
            if (pending.Count >= config.maximum) return UniTask.FromResult(new PlayResult(PlayCode.PendingLimit));
            var item = new Pending { sound = sound, options = options, remaining = seconds, token = token };
            item.registration = token.Register(() => Interlocked.Exchange(ref item.canceled, 1));
            pending.Add(item); return item.completion.Task;
        }
        private void FinishPending(int index, bool canceled) {
            var item = pending[index]; pending.RemoveAt(index); item.registration.Dispose();
            if (canceled || item.token.IsCancellationRequested || Volatile.Read(ref item.canceled) is not 0) item.completion.TrySetCanceled(item.token.IsCancellationRequested ? item.token : new CancellationToken(true));
            else {
                try { item.completion.TrySetResult(Play(item.sound, item.options)); }
                catch (Exception error) { item.completion.TrySetException(error); }
            }
            item.sound = default; item.options = default;
        }
        private void Update() {
            if (ready) {
                if (skipFrame) foreach (var voice in voices) if (voice.active) { voice.frame = Time.frameCount; voice.dsp = UnityEngine.AudioSettings.dspTime; }
                Tick(skipFrame ? 0 : Time.unscaledDeltaTime);
            }
            skipFrame = false;
        }
        internal void Tick(float delta) {
            // Cancellation callbacks only set an atomic flag; all Unity operations stay here.
            // A finished wait resumes its caller at once, which may add or stop delays: walk the ones present now.
            visited.Clear(); visited.AddRange(pending);
            for (var i = 0; i < visited.Count; i++) {
                var item = visited[i];
                var index = pending.IndexOf(item);
                if (index < 0) continue;
                if (Volatile.Read(ref item.canceled) is not 0) { FinishPending(index, true); continue; }
                if (!paused) item.remaining -= delta;
                if (!paused && item.remaining <= 0) FinishPending(index, false);
            }
            if (paused) return;
            fades.Update(delta); Reclaim();
        }
        internal void PauseVoices() {
            CheckThread(); if (disposed || paused) return; paused = true;
            foreach (var voice in voices.Concat(music.Where(item => item != null))) if (voice.active && !voice.queued) voice.source.Pause();
        }
        internal void ResumeVoices() {
            CheckThread(); if (disposed || !paused) return; paused = false;
            foreach (var voice in voices.Concat(music.Where(item => item != null))) {
                if (!voice.active) continue;
                if (voice.queued) { voice.queued = false; Begin(voice); }
                else {
                    voice.frame = Time.frameCount; voice.dsp = UnityEngine.AudioSettings.dspTime;
                    voice.source.UnPause(); voice.observed |= voice.source.isPlaying;
                }
            }
        }
        private bool Muted(string lane) { return snapshot.Master is 0 || (lane is "Music" ? snapshot.Music is 0 : lane is "Sfx" && snapshot.Sfx is 0); }
        internal void Apply(AudioSettingsSnapshot next) {
            CheckThread(); next.Validate(); if (snapshot.Equals(next)) return;
            var previous = snapshot; snapshot = next;
            try { WriteVolumes(); } catch { snapshot = previous; WriteVolumes(); throw; }
            dirty = config.saveVolume; AudioSdk.NotifySettings(snapshot);
        }
        private void WriteVolumes() {
            foreach (AudioGroup group in Enum.GetValues(typeof(AudioGroup))) {
                float value = snapshot.Get(group); float db = value <= 0.0001f ? -80 : 20 * Mathf.Log10(value);
                if (!config.mixer.SetFloat("User" + group, db)) throw new InvalidOperationException("Mixer rejected User" + group + ". Apply volumes at Start or later and preserve pack parameters.");
            }
            foreach (var voice in voices) if (voice.source) voice.source.mute = Muted("Sfx");
            foreach (var voice in music) if (voice?.source) voice.source.mute = Muted("Music");
        }
        internal void Save() { CheckThread(); if (!config.saveVolume || !dirty) return; PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(snapshot)); PlayerPrefs.Save(); dirty = false; }
        internal MusicHandle Push(Music sound) {
            CheckThread(); ValidateMusic(sound);
            var entry = new MusicEntryState { id = ++entrySequence, sound = sound }; stack.Add(entry); RefreshMusic(); return new(session, entry.id);
        }
        private static void ValidateMusic(Music sound) {
            AudioValidation.Resource(sound.Resource); AudioValidation.Gain(sound.Overrides.Gain.GetValueOrDefault(1)); ValidateResource(sound.Resource, true);
            if (sound.Resource is AudioClip { loadState: AudioDataLoadState.Failed }) throw new InvalidOperationException("Music resource failed to load.");
        }
        internal void Remove(long id) { int index = stack.FindIndex(entry => entry.id == id); if (index < 0) return; stack.RemoveAt(index); RefreshMusic(); }
        internal void SetBackground(Music? value) { CheckThread(); if (value.HasValue) ValidateMusic(value.Value); background = value; if (stack.Count is 0) topId = long.MinValue; RefreshMusic(); }
        private void RefreshMusic() {
            var entry = stack.Count is 0 ? null : stack[stack.Count - 1];
            long id = entry?.id ?? 0;
            if (id == topId) return;
            topId = id; Music? sound = entry == null ? background : entry.sound;
            ++fadeGeneration; long generation = fadeGeneration; fade.TryCancel();
            int keep = -1;
            for (var i = 0; i < 2; i++) if (music[i].active && (keep < 0 || music[i].source.volume > music[keep].source.volume || (music[i].source.volume == music[keep].source.volume && i == target))) keep = i;
            int incoming = -1;
            if (sound.HasValue) {
                incoming = keep is 0 ? 1 : 0; var voice = music[incoming];
                ValidateVoice(voice, "Music"); Clear(voice, "Music"); voice.active = true;
                voice.source.resource = sound.Value.Resource; voice.source.loop = sound.Value.Resource is AudioClip;
                voice.source.pitch = pitch; voice.source.volume = 0; Begin(voice);
            }
            for (var i = 0; i < 2; i++) if (i != keep && i != incoming && music[i].active) Clear(music[i], "Music");
            target = incoming;
            float gain = sound?.Overrides.Gain.GetValueOrDefault(1) ?? 0;
            float fromA = music[0].source.volume, fromB = music[1].source.volume;
            if (config.musicFade is 0) { CompleteFade(); return; }
            fade = LMotion.Create(0f, 1f, config.musicFade).WithScheduler(fades.Scheduler).WithOnComplete(CompleteFade).Bind(value => {
                if (generation != fadeGeneration || disposed) return;
                music[0].source.volume = Mathf.Lerp(fromA, incoming is 0 ? gain : 0, value);
                music[1].source.volume = Mathf.Lerp(fromB, incoming is 1 ? gain : 0, value);
            });
            void CompleteFade() {
                if (generation != fadeGeneration || disposed) return;
                for (var i = 0; i < 2; i++) { if (i != incoming) Clear(music[i], "Music"); else music[i].source.volume = gain; }
            }
        }
        internal void SetPitch(float value) { AudioValidation.Pitch(value); pitch = value; foreach (var voice in music) voice.source.pitch = value; }
        internal void Shutdown() {
            if (disposed) return;
            try { if (config != null) Save(); } finally { Release(this); }

            static void Release(AudioManager context) {
                context.disposed = true; context.ready = false;
                ++context.fadeGeneration; context.fade.TryCancel(); fades.Reset();
                while (context.pending.Count > 0) context.FinishPending(context.pending.Count - 1, true);
                foreach (var voice in context.voices) if (voice.source) { voice.source.Stop(); voice.source.resource = null; }
                foreach (var voice in context.music) if (voice?.source) { voice.source.Stop(); voice.source.resource = null; }
                context.stack.Clear(); context.background = null; context.cooldown = new(); context.voices.Clear();
                if (context.settings) { if (Application.isPlaying) Destroy(context.settings); else DestroyImmediate(context.settings); } context.settings = null; context.config = null;
#if UNITY_EDITOR
                UnityEditor.EditorApplication.pauseStateChanged -= context.EditorPauseChanged;
#endif
            }
        }
        private void OnDestroy() { try { Shutdown(); } finally { if (AudioSdk.manager == this) AudioSdk.manager = null; } }
        private void OnApplicationQuit() { Shutdown(); }
#if UNITY_EDITOR
        private void EditorPauseChanged(UnityEditor.PauseState state) { skipFrame = true; }
#endif
    }
}