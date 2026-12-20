using System;
using System.IO;
using System.Collections;
using UnityEngine.TestTools;
using System.Linq;
using NUnit.Framework;
using RiseOn.Audio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Sirenix.OdinInspector.Editor;
namespace RiseOn.Audio.Tests {
    public sealed class AuthoringRegressionTests {
        [TestCase(false), TestCase(true)]
        public void ClosingSettingsPreservesOtherPageAndWindowPreviews(bool sameWindow) {
            var page = (AudioPreviewOwner)typeof(AudioSettingsProvider).GetField("previewOwner", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            var window = ScriptableObject.CreateInstance<PreviewOwner>();
            var otherWindow = ScriptableObject.CreateInstance<PreviewOwner>();
            var music = new Music(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/AudioVerification/Tone.wav"));
            try {
                using (page.Bind()) AudioPreview.Play(window, music);
                AudioPreview.Play(sameWindow ? window : otherWindow, music);
                AudioSettingsProvider.Dispose();
                Assert.That(AudioPreview.Count, Is.EqualTo(1));
                if (!sameWindow) {
                    using (page.Bind()) AudioPreview.Play(window, music);
                    Assert.That(AudioPreview.Count, Is.EqualTo(2));
                    AudioSettingsProvider.Dispose();
                    Assert.That(AudioPreview.Count, Is.EqualTo(1));
                }
            } finally { AudioPreview.StopAll(); UnityEngine.Object.DestroyImmediate(window); UnityEngine.Object.DestroyImmediate(otherWindow); }
        }

        [Test] public void BuildGateMustIgnoreAnUnrelatedMissingSpriteReference() {
            string folder="Assets/Resources/__IndependentAudioReview_"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(folder); AssetDatabase.Refresh();
            var host=new GameObject("Unrelated sprite"); host.AddComponent<SpriteRenderer>();
            string path=folder+"/Sprite.prefab";
            try {
                UnityEditor.PrefabUtility.SaveAsPrefabAsset(host,path); UnityEngine.Object.DestroyImmediate(host);
                string text=File.ReadAllText(path);
                Assert.That(text,Does.Contain("m_Sprite: {fileID: 0}"));
                File.WriteAllText(path,text.Replace("m_Sprite: {fileID: 0}","m_Sprite: {fileID: 21300000, guid: dddddddddddddddddddddddddddddddd, type: 3}"));
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                var issues=AudioValidator.BuildIssues().Where(issue=>issue.Contains(path)).ToArray();
                UnityEngine.Debug.Log("INDEPENDENT unrelated gate: "+string.Join(" | ",issues));
                Assert.That(issues,Is.Empty,"Installing Audio must not turn unrelated sprite problems into Audio build errors.");
            } finally { if(host)UnityEngine.Object.DestroyImmediate(host);AssetDatabase.DeleteAsset(folder); }
        }
        [Test] public void LevelArcScanMustUseEffectiveGlobalLoopDefault() {
            var settings=AudioTestSetup.RequirePreparedFixture();var defaults=settings.data.defaults;
            string folder="Assets/Resources/__IndependentAudioReview_"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var owner=ScriptableObject.CreateInstance<LevelFixture>();
            try {
                var arc=AssetDatabase.LoadAssetAtPath<AudioResource>("Assets/AudioVerification/Resources/AudioTests/Manual.asset");Assert.That(arc,Is.Not.Null);
                owner.sound=new Sfx(arc);AssetDatabase.CreateAsset(owner,folder+"/Level.asset");
                settings.data.defaults=new SfxOptions {Loop=true};
                var issues=AudioValidator.Scan(new[]{folder+"/Level.asset"},false).ToArray();
                UnityEngine.Debug.Log("INDEPENDENT level ARC with global Loop=true: "+string.Join(" | ",issues));
                Assert.That(issues.Any(issue=>issue.Contains("Loop")),Is.True);
                Assert.That(AudioValidator.BuildIssues().Any(issue=>issue.Contains(folder+"/Level.asset")&&issue.Contains("Loop")),Is.True);
                settings.data.defaults = new SfxOptions { Loop = false };
                Assert.That(AudioValidator.Scan(new[]{folder+"/Level.asset"},false),Is.Empty);
                owner.sound = new Sfx(arc, new SfxOptions { Loop = false }); EditorUtility.SetDirty(owner);
                Assert.That(AudioValidator.Scan(new[]{folder+"/Level.asset"},false).Any(issue=>issue.Contains("Loop override")),Is.True);
            } finally {settings.data.defaults=defaults;AssetDatabase.DeleteAsset(folder);}
        }
        [Test] public void BuildGateStillRejectsMissingAudioOutsideCatalog() {
            string folder = "Assets/Resources/__AudioRegression_" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(folder); AssetDatabase.Refresh();
            var owner = ScriptableObject.CreateInstance<LevelFixture>();
            try {
                AssetDatabase.CreateAsset(owner, folder + "/Level.asset");
                Assert.That(AudioValidator.BuildIssues().Any(issue => issue.Contains(folder + "/Level.asset") && issue.Contains("resource is required")), Is.True);
            } finally { AssetDatabase.DeleteAsset(folder); }
        }
        [Test] public void RecursiveSettingsFoldIncludesOptionsAndOdinChildrenButNormalClickDoesNot() {
            var settings = AudioProjectSettings.Find();
            using var tree = PropertyTree.Create(settings);
            tree.UpdateTree(); var root = tree.RootProperty.Children["data"];
            foreach (string name in new[] { "sfx", "music", "defaults" }) {
                var property = root.Children[name];
                foreach (bool expanded in new[] { false, true }) {
                    AudioSettingsProvider.Fold(property, expanded, true);
                    Assert.That(property.State.Expanded, Is.EqualTo(expanded), name);
                    if (name is "sfx" or "music") {
                        var sound = property.Children[0].Children["sound"];
                        Assert.That(SessionState.GetBool(sound.Path + ".Options", !expanded), Is.EqualTo(expanded));
                        Assert.That(sound.Children["overrides"].Children[0].State.Expanded, Is.EqualTo(expanded));
                    } else Assert.That(property.Children[0].State.Expanded, Is.EqualTo(expanded));
                    AudioSettingsProvider.Fold(property, !expanded, false);
                    Assert.That(property.State.Expanded, Is.EqualTo(expanded), "A normal parent click must preserve child state.");
                }
            }
        }
        [Test] public void NativeInspectorDrawersReadNullableValuesFromPlainOwners() {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/AudioVerification/Tone.wav");
            var asset = ScriptableObject.CreateInstance<LevelFixture>();
            var host = new GameObject("Plain audio fields"); host.SetActive(false);
            var component = host.AddComponent<LevelComponentFixture>(); var musicOverride = host.AddComponent<MusicOverride>();
            var options = new SfxOptions { Gain = 0f, Loop = false, Pitch = 2f };
            asset.sound = component.sound = new Sfx(clip, options); component.music = new Music(clip, new MusicOptions { Gain = 0f });
            try {
                foreach (var owner in new UnityEngine.Object[] { asset, component, musicOverride }) {
                    using var serialized = new SerializedObject(owner);
                    var property = serialized.FindProperty(owner == musicOverride ? "music" : "sound");
                    if (owner == musicOverride) { property.FindPropertyRelative("resource").objectReferenceValue = clip; serialized.ApplyModifiedPropertiesWithoutUndo(); }
                    var editor = UnityEditor.Editor.CreateEditor(owner);
                    try { Assert.That(editor, Is.Not.InstanceOf<OdinEditor>(), "Audio.Scene may extend MusicOverride with a standard Unity inspector."); }
                    finally { UnityEngine.Object.DestroyImmediate(editor); }
                    var utility = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.ScriptAttributeUtility", true);
                    var handler = utility.GetMethod("GetHandler", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { property });
                    var drawer = handler.GetType().GetProperty("propertyDrawer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).GetValue(handler);
                    Assert.That(drawer, Is.InstanceOf(owner == musicOverride ? typeof(MusicPropertyDrawer) : typeof(SfxPropertyDrawer)));
                    if (owner != musicOverride) {
                        var sound = SoundDrawer.ReadSfx(property); Assert.That(sound.Resource, Is.EqualTo(clip));
                        Assert.That(sound.Overrides.Gain.Value, Is.Zero); Assert.That(sound.Overrides.Loop.Value, Is.False);
                        Assert.That(sound.Overrides.Pitch.Value, Is.EqualTo(2f)); Assert.That(sound.Overrides.Cooldown.HasValue, Is.False);
                    } else Assert.That(SoundDrawer.ReadMusic(property).Resource, Is.EqualTo(clip));
                }
                using var data = new SerializedObject(component);
                Assert.That(SoundDrawer.ReadMusic(data.FindProperty("music")).Overrides.Gain.Value, Is.Zero);
            } finally { UnityEngine.Object.DestroyImmediate(asset); UnityEngine.Object.DestroyImmediate(host); }
        }
        [UnityTest] public IEnumerator ClosingPlainInspectorPreviewReleasesItsEditModeSession() {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/AudioVerification/Tone.wav");
            var asset = ScriptableObject.CreateInstance<LevelAssetFixture>();
            var host = new GameObject("Inspector preview"); host.SetActive(false);
            var component = host.AddComponent<LevelComponentFixture>(); var musicOverride = host.AddComponent<MusicOverride>();
            asset.sound = component.sound = new Sfx(clip, new SfxOptions { Loop = true });
            asset.music = component.music = new Music(clip);
            try {
                foreach (var owner in new UnityEngine.Object[] { asset, component, musicOverride }) {
                    using var data = new SerializedObject(owner);
                    foreach (string field in owner == musicOverride ? new[] { "music" } : new[] { "sound", "music" }) {
                        var property = data.FindProperty(field);
                        if (owner == musicOverride) { property.FindPropertyRelative("resource").objectReferenceValue = clip; data.ApplyModifiedPropertiesWithoutUndo(); }
                        var window = ScriptableObject.CreateInstance<PreviewOwner>();
                        try { SoundDrawer.Preview(window, property); Assert.That(AudioPreview.Count, Is.EqualTo(1)); }
                        finally { UnityEngine.Object.DestroyImmediate(window); }
                        yield return null;
                        Assert.That(AudioPreview.Count, Is.Zero, owner.GetType().Name + "." + field);
                        Assert.That(Resources.FindObjectsOfTypeAll<AudioSource>().Any(source => source.gameObject.name is "Audio preview"), Is.False);
                    }
                }
            } finally { AudioPreview.StopAll(); UnityEngine.Object.DestroyImmediate(asset); UnityEngine.Object.DestroyImmediate(host); }
        }
    }
}