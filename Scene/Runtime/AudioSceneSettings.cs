using System;
using System.Collections.Generic;
using RiseOn.Scene;
using UnityEngine;

namespace RiseOn.Audio.Scene {
    [Serializable]
    internal sealed class SceneMusicEntry {
        [SerializeField] internal SceneId scene;
        [SerializeField] internal Music music;
    }

    internal sealed class AudioSceneSettings : ScriptableObject {
        internal const string ResourcePath = "RiseOnAudioSceneSettings";
        [SerializeField] internal List<SceneMusicEntry> entries = new();

        internal static AudioSceneSettings Load() {
            return Resources.Load<AudioSceneSettings>(ResourcePath)
                ?? throw new InvalidOperationException("Create the scene music table in Project Settings > RiseOn > Audio > Scene.");
        }

        internal void Validate() {
            var ids = new HashSet<SceneId>();
            foreach (var entry in entries) {
                if (entry == null || entry.scene.IsEmpty || !Guid.TryParseExact(entry.scene.Guid, "N", out _))
                    throw new InvalidOperationException("Every scene music row needs a valid SceneId.");
                if (!ids.Add(entry.scene)) throw new InvalidOperationException("Duplicate scene music row: " + entry.scene);
                ValidateMusic(entry.music);
            }

            static void ValidateMusic(Music music) {
                AudioValidation.Resource(music.Resource);
                AudioValidation.Gain(music.Overrides.Gain.GetValueOrDefault(1));
                if (music.Resource is AudioClip { loadState: AudioDataLoadState.Failed })
                    throw new InvalidOperationException("Scene music clip failed to load: " + music.Resource.name);
#if UNITY_EDITOR
                AudioManager.resourceValidator?.Invoke(music.Resource, true);
#endif
            }
        }

        internal bool Contains(SceneId scene) { return entries.Exists(entry => entry != null && entry.scene == scene); }

        internal Music? Resolve(SceneId scene, Music? defaultMusic) {
            foreach (var entry in entries) if (entry.scene == scene) return entry.music;
            return defaultMusic;
        }
    }
}