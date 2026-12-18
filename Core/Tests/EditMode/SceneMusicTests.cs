﻿﻿using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Audio.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Audio.Tests {
    public sealed class SceneMusicTests {
        private const string First = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string Folder = "Assets/__AudioSceneMusicTest";
        private AudioClip clip;
        private AudioProjectSettings settings;
        [SetUp] public void SetUp() {
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            clip = AudioClip.Create("Scene music", 44100, 1, 44100, false);
            AssetDatabase.CreateAsset(clip, Folder + "/Clip.asset");
            settings = ScriptableObject.CreateInstance<AudioProjectSettings>();
            AssetDatabase.CreateAsset(settings, Folder + "/Audio.asset");
        }
        [TearDown] public void TearDown() { Undo.ClearUndo(settings); AssetDatabase.DeleteAsset(Folder); }
        [Test] public void EmptyTableUsesDefaultOrNone() {
            SceneMusicEntry.Validate(settings.data.sceneMusic);
            Assert.That(SceneMusicEntry.Resolve(settings.data.sceneMusic, First, null), Is.Null);
            Assert.That(SceneMusicEntry.Resolve(settings.data.sceneMusic, First, new Music(clip)).Value.Resource, Is.SameAs(clip));
        }
        [Test] public void MappingUsesIdentityAndPreservesZeroGain() {
            settings.data.sceneMusic.Add(new SceneMusicEntry { sceneGuid = First, music = new Music(clip, new MusicOptions { Gain = 0f }) });
            SceneMusicEntry.Validate(settings.data.sceneMusic);
            Assert.That(SceneMusicEntry.Resolve(settings.data.sceneMusic, First, null).Value.Overrides.Gain.Value, Is.Zero);
            Assert.That(SceneMusicEntry.Resolve(settings.data.sceneMusic, "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", null), Is.Null);
        }
        [Test] public void DuplicateNullAndEmptySceneAreErrors() {
            var rows = settings.data.sceneMusic;
            rows.Add(new SceneMusicEntry { sceneGuid = First, music = new Music(clip) });
            rows.Add(new SceneMusicEntry { sceneGuid = First, music = new Music(clip) });
            Assert.That(Assert.Throws<InvalidOperationException>(() => SceneMusicEntry.Validate(rows)).Message, Does.Contain("Duplicate"));
            rows[1] = null; Assert.Throws<InvalidOperationException>(() => SceneMusicEntry.Validate(rows));
            rows.RemoveAt(1); rows[0].sceneGuid = ""; Assert.Throws<InvalidOperationException>(() => SceneMusicEntry.Validate(rows));
        }
        [TestCase(-0.1f), TestCase(1.1f), TestCase(float.NaN), TestCase(float.PositiveInfinity)]
        public void InvalidGainIsAnError(float gain) {
            settings.data.sceneMusic.Add(new SceneMusicEntry { sceneGuid = First, music = new Music(clip, new MusicOptions { Gain = gain }) });
            Assert.Throws<ArgumentOutOfRangeException>(() => SceneMusicEntry.Validate(settings.data.sceneMusic));
        }
        [TestCase("3.0.1+build.1", true), TestCase("3.1.0-preview.1", true), TestCase("3.0.0-preview.1", false), TestCase("3.0.0", true), TestCase("3.9.99", true), TestCase("2.9.9", false), TestCase("4.0.0", false), TestCase("invalid", false)]
        public void SupportedMajorMatchesModuleGate(string version, bool supported) {
            Assert.That(AudioSceneModule.Supports(version), Is.EqualTo(supported));
            Assert.That(AudioSceneModule.PackageIssue(version) == null, Is.EqualTo(supported));
            Assert.That(AudioSceneModule.PackageIssue(null), Is.Null);
        }
        [Test] public void StoredMappingsUseOnlyAudioTypesAndSurviveSerializationWithoutScene() {
            settings.data.sceneMusic.Add(new SceneMusicEntry { sceneGuid = First, music = new Music(clip, new MusicOptions { Gain = 0f }) });
            string json = JsonUtility.ToJson(settings.data);
            var copy = JsonUtility.FromJson<AudioConfiguration>(json);
            Assert.That(copy.sceneMusic.Single().sceneGuid, Is.EqualTo(First));
            Assert.That(copy.sceneMusic.Single().music.Resource, Is.SameAs(clip));
            Assert.That(copy.sceneMusic.Single().music.Overrides.Gain.Value, Is.Zero);
            Assert.That(typeof(SceneMusicEntry).Assembly, Is.SameAs(typeof(AudioSdk).Assembly));
            Assert.That(typeof(SceneMusicEntry).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Any(field => field.FieldType.Assembly.GetName().Name.StartsWith("RiseOn.Scene", StringComparison.Ordinal)), Is.False);
        }
        [Test] public void MappingEditsSupportUndoAndRedo() {
            settings.Change("Add scene music", () => settings.data.sceneMusic.Add(new SceneMusicEntry { sceneGuid = First, music = new Music(clip, new MusicOptions { Gain = 0f }) }));
            Undo.FlushUndoRecordObjects(); Undo.PerformUndo(); Assert.That(settings.data.sceneMusic, Is.Empty);
            Undo.PerformRedo();
            Assert.That(settings.data.sceneMusic.Single().sceneGuid, Is.EqualTo(First));
            Assert.That(settings.data.sceneMusic.Single().music.Resource, Is.SameAs(clip));
            Assert.That(settings.data.sceneMusic.Single().music.Overrides.Gain.Value, Is.Zero);
        }
        [Test] public void InactiveModuleDoesNotBlockCoreAssetScan() {
            var runtime = ScriptableObject.CreateInstance<AudioSettings>();
            runtime.data.sceneMusic.Add(new SceneMusicEntry { sceneGuid = First });
            string path = Folder + "/Runtime.asset";
            AssetDatabase.CreateAsset(runtime, path);
            settings.data.sceneMusic.Add(new SceneMusicEntry { sceneGuid = First });
            settings.applied = JsonUtility.FromJson<AudioConfiguration>(JsonUtility.ToJson(settings.data));
            var issues = AudioValidator.Scan(new[] { path, Folder + "/Audio.asset" }, false, runtime.data).ToArray();
            Assert.That(issues.Any(issue => issue.Contains("required")), Is.EqualTo(AudioSceneModule.Available));
        }
    }
}