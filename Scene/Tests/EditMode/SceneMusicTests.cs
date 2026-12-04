using System;
using System.Linq;
using NUnit.Framework;
using Sirenix.OdinInspector.Editor;
using RiseOn.Audio.Scene.Editor;
using RiseOn.Scene;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RiseOn.Audio.Scene.Tests {
    public sealed class SceneMusicTests {
        private AudioSceneSettings settings;
        private AudioClip clip;
        private static readonly SceneId first = new("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
        private static readonly SceneId second = new("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb");

        [SetUp] public void SetUp() { settings = ScriptableObject.CreateInstance<AudioSceneSettings>(); clip = AudioClip.Create("Test", 44100, 1, 44100, false); }
        [TearDown] public void TearDown() { UnityEngine.Object.DestroyImmediate(settings); UnityEngine.Object.DestroyImmediate(clip); }

        [Test] public void EmptyTableUsesDefaultOrNone() {
            settings.Validate();
            Assert.That(settings.Resolve(first, null), Is.Null);
            Assert.That(settings.Resolve(first, new Music(clip)).Value.Resource, Is.SameAs(clip));
        }

        [Test] public void MappingUsesGuidAndPreservesExplicitZeroGain() {
            settings.entries.Add(new SceneMusicEntry { scene = first, music = new Music(clip, new MusicOptions { Gain = 0f }) });
            settings.Validate();
            Assert.That(settings.Resolve(new SceneId(first.Guid), null).Value.Overrides.Gain.Value, Is.Zero);
            Assert.That(settings.Resolve(second, null), Is.Null);
        }

        [Test] public void DuplicateSceneIsAnError() {
            settings.entries.Add(new SceneMusicEntry { scene = first, music = new Music(clip) });
            settings.entries.Add(new SceneMusicEntry { scene = first, music = new Music(clip) });
            Assert.That(Assert.Throws<InvalidOperationException>(settings.Validate).Message, Does.Contain("Duplicate"));
        }

        [Test] public void EmptySceneAndNullRowAreErrors() {
            settings.entries.Add(new SceneMusicEntry { music = new Music(clip) });
            Assert.Throws<InvalidOperationException>(settings.Validate);
            settings.entries[0] = null;
            Assert.Throws<InvalidOperationException>(settings.Validate);
        }

        [Test] public void MissingMusicIsAnErrorRatherThanDefault() {
            settings.entries.Add(new SceneMusicEntry { scene = first });
            Assert.Throws<ArgumentException>(settings.Validate);
        }

        [TestCase(-0.1f), TestCase(1.1f), TestCase(float.NaN), TestCase(float.PositiveInfinity)]
        public void InvalidGainIsAnError(float gain) {
            settings.entries.Add(new SceneMusicEntry { scene = first, music = new Music(clip, new MusicOptions { Gain = gain }) });
            Assert.Throws<ArgumentOutOfRangeException>(settings.Validate);
        }

        [Test] public void MusicOverrideWarningIncludesInactiveObjectsOnlyForMappedScenes() {
            const string path = "Assets/AudioSceneAcceptance/Conflict.unity";
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try {
                var owner = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MusicOverride>(true)).Single();
                Assert.That(AudioSceneValidation.HasConflict(settings, owner), Is.False);
                settings.entries.Add(new SceneMusicEntry { scene = new SceneId(AssetDatabase.AssetPathToGUID(path)), music = new Music(clip) });
                Assert.That(AudioSceneValidation.HasConflict(settings, owner), Is.True);
                Assert.That(AudioSceneValidation.Audit(settings).Single(), Does.Contain("Inactive override"));
            } finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test] public void UnknownBuildSceneIsReported() {
            settings.entries.Add(new SceneMusicEntry { scene = first, music = new Music(clip) });
            Assert.That(AudioSceneValidation.Issues(settings).Any(issue => issue.Contains("enabled build scenes")), Is.True);
        }

        [Test] public void RecursiveFoldIncludesAudioOptionsButOrdinaryFoldDoesNot() {
            settings.entries.Add(new SceneMusicEntry { scene = first, music = new Music(clip) });
            using var tree = PropertyTree.Create(settings);
            var root = tree.RootProperty.Children["entries"];
            string key = root.Children[0].Children["music"].Path + ".Options";
            SessionState.SetBool(key, false);
            AudioSceneSettingsProvider.Fold(root, true, false); Assert.That(SessionState.GetBool(key, false), Is.False);
            AudioSceneSettingsProvider.Fold(root, true, true); Assert.That(SessionState.GetBool(key, false), Is.True);
            AudioSceneSettingsProvider.Fold(root, false, true); Assert.That(SessionState.GetBool(key, true), Is.False);
        }

        [Test] public void RowMutationsSupportUndoAndRedo() {
            AudioSceneAuthoring.Change(settings, "Add test row", () => settings.entries.Add(new SceneMusicEntry { scene = first, music = new Music(clip) }));
            Undo.FlushUndoRecordObjects(); Undo.PerformUndo(); Assert.That(settings.entries, Is.Empty);
            Undo.PerformRedo(); Assert.That(settings.entries.Count, Is.EqualTo(1));
        }
    }
}