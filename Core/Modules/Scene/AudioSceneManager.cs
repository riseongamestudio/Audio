﻿﻿using System;
using RiseOn.Scene;
using UnityEngine;

namespace RiseOn.Audio.Scene {
    internal sealed class AudioSceneManager : MonoBehaviour {
        private static IDisposable ready;
        private AudioConfiguration settings;
        private Music? defaultMusic;
        private SceneId current;
        private bool synchronized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { ready?.Dispose(); ready = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() { ready = AudioSdk.ObserveReady(Attach); }

        private static void Attach() {
            var audio = AudioSdk.Current.config;
            if (audio.sceneMusic.Count is 0 || AudioSdk.manager.GetComponent<AudioSceneManager>()) return;
            SceneMusicEntry.Validate(audio.sceneMusic);
            var manager = AudioSdk.manager.gameObject.AddComponent<AudioSceneManager>();
            manager.settings = audio;
            manager.defaultMusic = audio.defaultMusic.Guid == null ? null : audio.Resolve(audio.defaultMusic);
            manager.Synchronize();
        }

        // Scene exposes Current without a change event. Compare only its typed identity.
        private void Update() { Synchronize(); }

        private void Synchronize() {
            var handle = SceneSdk.Current;
            if (settings == null || !AudioSdk.IsReady || !handle.IsLoaded || handle.Id.IsEmpty) return;
            Synchronize(handle.Id);
        }

        private void Synchronize(SceneId scene) {
            if (synchronized && scene == current) return;
            AudioSdk.SetBackground(SceneMusicEntry.Resolve(settings.sceneMusic, scene.Guid, defaultMusic));
            current = scene;
            synchronized = true;
        }

    }
}