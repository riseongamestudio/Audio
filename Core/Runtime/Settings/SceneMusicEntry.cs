﻿﻿using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiseOn.Audio {
    [Serializable]
    internal sealed class SceneMusicEntry {
        [SerializeField] internal string sceneGuid;
        [SerializeField] internal Music music;

        internal static void Validate(IReadOnlyList<SceneMusicEntry> entries) {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in entries) {
                if (entry == null || !Guid.TryParseExact(entry.sceneGuid, "N", out _))
                    throw new InvalidOperationException("Every scene music row needs a valid scene GUID.");
                if (!ids.Add(entry.sceneGuid)) throw new InvalidOperationException("Duplicate scene music row: " + entry.sceneGuid);
                AudioValidation.Resource(entry.music.Resource);
                AudioValidation.Gain(entry.music.Overrides.Gain.GetValueOrDefault(1));
                if (entry.music.Resource is AudioClip { loadState: AudioDataLoadState.Failed })
                    throw new InvalidOperationException("Scene music clip failed to load: " + entry.music.Resource.name);
            }
        }

        internal static Music? Resolve(IReadOnlyList<SceneMusicEntry> entries, string sceneGuid, Music? defaultMusic) {
            foreach (var entry in entries) if (entry.sceneGuid == sceneGuid) return entry.music;
            return defaultMusic;
        }
    }
}