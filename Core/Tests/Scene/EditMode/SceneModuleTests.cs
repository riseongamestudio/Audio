﻿﻿using System.Linq;
using NUnit.Framework;
using RiseOn.Audio.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Audio.Scene.Tests {
    public sealed class SceneModuleTests {
        [Test] public void ConfiguredModuleUsesAudioSettingsAndEnabledBuildScenes() {
            var data = AudioSettings.Load().data;
            Assert.That(data.sceneMusic.Count, Is.EqualTo(3));
            Assert.That(AudioSceneModule.Issues(data), Is.Empty);
            var copy = JsonUtility.FromJson<AudioConfiguration>(JsonUtility.ToJson(data));
            copy.sceneMusic[0].sceneGuid = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
            Assert.That(AudioSceneModule.Issues(copy).Any(issue => issue.Contains("enabled build scenes")), Is.True);
        }
        [Test] public void AuditFindsInactiveMusicOverrideInMappedScene() {
            var data = JsonUtility.FromJson<AudioConfiguration>(JsonUtility.ToJson(AudioSettings.Load().data));
            data.sceneMusic.Add(new SceneMusicEntry { sceneGuid = AssetDatabase.AssetPathToGUID("Assets/AudioSceneAcceptance/Conflict.unity"), music = data.sceneMusic[0].music });
            Assert.That(AudioSceneModule.Audit(data).Single(), Does.Contain("Inactive override"));
            var preview = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/AudioSceneAcceptance/Conflict.unity");
            try {
                var owner = preview.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MusicOverride>(true)).Single();
                Assert.That(AudioSceneModule.HasConflict(data, owner), Is.True);
                var inspector = UnityEditor.Editor.CreateEditor(owner);
                try { Assert.That(inspector.GetType().Name, Is.EqualTo("AudioMusicOverrideInspector")); }
                finally { Object.DestroyImmediate(inspector); }
                data.sceneMusic.RemoveAt(data.sceneMusic.Count - 1);
                Assert.That(AudioSceneModule.HasConflict(data, owner), Is.False);
            } finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview); }
        }
    }
}