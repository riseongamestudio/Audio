using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RiseOn.Audio.Editor;
using RiseOn.Audio.Scene.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace RiseOn.Audio.Scene.Tests {
    public sealed class ScenePreviewTests {
        [TestCase(false), TestCase(true)]
        public void LeavingScenePageStopsOnlyItsPreview(bool replaceInSameWindow) {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var type = typeof(AudioPreviewOwner).Assembly.GetType("RiseOn.Audio.Editor.AudioPreview", true);
            var play = type.GetMethod("Play", flags, null, new[] { typeof(EditorWindow), typeof(Music) }, null);
            var count = type.GetProperty("Count", flags);
            var owner = (AudioPreviewOwner)typeof(AudioSceneSettingsProvider).GetField("preview", flags).GetValue(null);
            var provider = (SettingsProvider)typeof(AudioSceneSettingsProvider).GetMethod("Create", flags).Invoke(null, null);
            var window = ScriptableObject.CreateInstance<ScenePreviewWindow>();
            var otherWindow = ScriptableObject.CreateInstance<ScenePreviewWindow>();
            var music = AudioSceneSettings.Load().entries[0].music;
            try {
                using (owner.Bind()) play.Invoke(null, new object[] { window, music });
                Assert.That(count.GetValue(null), Is.EqualTo(1));
                play.Invoke(null, new object[] { replaceInSameWindow ? window : otherWindow, music });
                provider.deactivateHandler();
                Assert.That(count.GetValue(null), Is.EqualTo(1), "Another page/window still owns its preview.");
                if (!replaceInSameWindow) {
                    // A page can be reopened and reuse its owner without retaining an earlier session.
                    using (owner.Bind()) play.Invoke(null, new object[] { window, music });
                    Assert.That(count.GetValue(null), Is.EqualTo(2));
                    provider.deactivateHandler();
                    Assert.That(count.GetValue(null), Is.EqualTo(1));
                }
            } finally {
                type.GetMethod("StopAll", flags).Invoke(null, null);
                UnityEngine.Object.DestroyImmediate(window);
                UnityEngine.Object.DestroyImmediate(otherWindow);
            }
        }

        [TestCase("Resources", "RiseOnAudioSceneSettings", true)]
        [TestCase("Resources/Audio", "RiseOnAudioSceneSettings", false)]
        [TestCase("Outside", "RiseOnAudioSceneSettings", false)]
        [TestCase("Resources", "OtherName", false)]
        public void TablePathValidationMatchesRuntimeKeyAndBuildGate(string folder, string name, bool valid) {
            var table = AudioSceneAuthoring.Find();
            string original = AssetDatabase.GetAssetPath(table);
            const string root = "Assets/AudioScenePathTest";
            string target = root + "/" + folder + "/" + name + ".asset";
            System.IO.Directory.CreateDirectory(root + "/" + folder);
            AssetDatabase.Refresh();
            try {
                Assert.That(AssetDatabase.MoveAsset(original, target), Is.Empty);
                AssetDatabase.Refresh();
                var issues = AudioSceneValidation.Issues(table).ToArray();
                if (valid) {
                    Assert.That(issues, Is.Empty);
                    Assert.That(Resources.Load<AudioSceneSettings>(AudioSceneSettings.ResourcePath), Is.SameAs(table));
                    Assert.DoesNotThrow(() => new AudioSceneValidation().OnPreprocessBuild(null));
                } else {
                    Assert.That(issues.Any(issue => issue.Contains("Resources key")), Is.True);
                    Assert.Throws<BuildFailedException>(() => new AudioSceneValidation().OnPreprocessBuild(null));
                    Assert.That(Resources.Load<AudioSceneSettings>(AudioSceneSettings.ResourcePath), Is.Null);
                }
            } finally {
                Assert.That(AssetDatabase.MoveAsset(target, original), Is.Empty);
                AssetDatabase.DeleteAsset(root);
                AssetDatabase.Refresh();
            }
        }
    }

    internal sealed class ScenePreviewWindow : EditorWindow { }
}