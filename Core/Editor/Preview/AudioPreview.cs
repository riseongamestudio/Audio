using System;
using System.Collections.Generic;
using System.Linq;
using LitMotion;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
#if UNITY_6000_7_OR_NEWER
using PreviewOwnerId = UnityEngine.EntityId;
#else
using PreviewOwnerId = System.Int32;
#endif
namespace RiseOn.Audio.Editor {
    [InitializeOnLoad]
    internal static class AudioPreview {
        private sealed class Session {
            internal EditorWindow window;
            internal AudioPreviewOwner owner;
            internal GameObject host;
            internal AudioSource source;
            internal SfxHandle sfx;
            internal MusicHandle music;
            internal MotionHandle fade;
            internal double time, began;
        }
        private static readonly Dictionary<PreviewOwnerId, Session> sessions = new();
        private static readonly ManualMotionDispatcher dispatcher = new();
        private static double previous;
        static AudioPreview() {
            AssemblyReloadEvents.beforeAssemblyReload += StopAll;
            EditorApplication.quitting += StopAll;
            EditorApplication.playModeStateChanged += _ => StopAll();
            Selection.selectionChanged += StopAll;
            EditorApplication.update += Update;
        }
        internal static int Count => sessions.Count;
        internal static string LastStatus { get; private set; }
        internal static PlayStatus Play(EditorWindow owner, Sfx sound) {
            AudioValidator.Resource(sound.Resource, false);
            var configuration = Application.isPlaying ? AudioSdk.Current.config : AudioProjectSettings.Find()?.data;
            var options = AudioValidation.Resolve(sound, configuration?.defaults ?? default);
            Stop(owner);
            var session = Create(owner); LastStatus = Application.isPlaying ? "Runtime preview" : "Edit mode preview";
            if (Application.isPlaying) { var result = AudioSdk.PlaySfx(sound); session.sfx = result.Status is PlayStatus.Accepted ? result.Handle : default; LastStatus = "Runtime preview: " + result.Status; return result.Status; }
            session.source.resource = sound.Resource; session.source.volume = options.gain; session.source.pitch = options.pitch; session.source.loop = sound.Resource is AudioClip && options.loop; session.source.Play(); return PlayStatus.Accepted;
        }
        internal static void Play(EditorWindow owner, Music sound) {
            AudioValidator.Resource(sound.Resource, true); AudioValidation.Gain(sound.Overrides.Gain.GetValueOrDefault(1)); Stop(owner);
            var session = Create(owner); LastStatus = Application.isPlaying ? "Runtime preview" : "Edit mode preview";
            if (Application.isPlaying) { session.music = AudioSdk.PushMusic(sound); return; }
            session.source.resource = sound.Resource; session.source.loop = sound.Resource is AudioClip; session.source.volume = 0; session.source.Play();
            var settings = AudioProjectSettings.Find(); float duration = settings ? settings.data.musicFade : 1;
            float gain = sound.Overrides.Gain.GetValueOrDefault(1);
            if (duration is 0) session.source.volume = gain;
            else session.fade = LMotion.Create(0f, gain, duration).WithScheduler(dispatcher.Scheduler).Bind(value => { if (session.source) session.source.volume = value; });
        }
        private static Session Create(EditorWindow owner) {
            if (!owner) throw new ArgumentException("Audio preview requires an owning Editor window.");
            var session = new Session { window = owner, owner = AudioPreviewOwner.current, time = EditorApplication.timeSinceStartup, began = EditorApplication.timeSinceStartup };
            if (!Application.isPlaying) {
                session.host = new GameObject("Audio preview") { hideFlags = HideFlags.HideAndDontSave };
                session.source = session.host.AddComponent<AudioSource>(); session.source.playOnAwake = false; session.source.spatialBlend = 0; session.source.ignoreListenerPause = false;
                if (UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length is 0) session.host.AddComponent<AudioListener>();
            }
            sessions.Add(OwnerId(owner), session); return session;
        }
        internal static void Stop(EditorWindow owner) { if (owner) Stop(OwnerId(owner)); }
        internal static void Stop(AudioPreviewOwner owner) {
            foreach (var id in sessions.Where(pair => ReferenceEquals(pair.Value.owner, owner)).Select(pair => pair.Key).ToArray()) Stop(id);
        }
        private static PreviewOwnerId OwnerId(EditorWindow owner) {
#if UNITY_6000_7_OR_NEWER
            return owner.GetEntityId();
#else
            return owner.GetInstanceID();
#endif
        }
        private static void Stop(PreviewOwnerId id) {
            if (!sessions.Remove(id, out var session)) return;
            session.sfx.Stop(); session.music.Dispose(); session.fade.TryCancel();
            if (sessions.Count is 0) dispatcher.Reset();
            if (session.host) { session.source.Stop(); session.source.resource = null; UnityEngine.Object.DestroyImmediate(session.host); }
        }
        internal static void StopAll() { foreach (var id in sessions.Keys.ToArray()) Stop(id); }
        private static void Update() {
            double now = EditorApplication.timeSinceStartup;
            if (!Application.isPlaying && sessions.Count > 0) dispatcher.Update(previous > 0 ? now - previous : 0);
            previous = now;
            foreach (var pair in sessions.ToArray()) {
                var session = pair.Value; if (!session.window) { Stop(pair.Key); continue; }
                double time = EditorApplication.timeSinceStartup;
                session.time = time;
                if (session.source && !session.source.loop && session.source.resource is AudioClip && !session.source.isPlaying && time - session.began > 0.1) Stop(pair.Key);
            }
        }
    }
}