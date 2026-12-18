using System;
using System.Linq;
using NUnit.Framework;
using RiseOn.Audio.Editor;
using RiseOn.Audio.Generation;
using RiseOn.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
namespace RiseOn.Audio.Tests {
    public sealed class AuthoringTests {
        [Test] public void LeavingWithUnappliedSettingsDiscardsOnlyAuthoring() {
            var settings = UnityEngine.Object.Instantiate(AudioTestSetup.RequirePreparedFixture());
            string output = System.IO.File.ReadAllText(AudioProjectSettings.OutputPath);
            try {
                settings.data.maximum++;
                Assert.That(AudioSettingsProvider.Pending(settings), Is.True);
                int prompts = 0;
                AudioSettingsProvider.Leave(settings, () => { prompts++; return false; });
                Assert.That(prompts, Is.EqualTo(1));
                Assert.That(AudioSettingsProvider.Pending(settings), Is.False);
                AudioSettingsProvider.Leave(settings, () => throw new Exception("Clean settings must not prompt."));
                Assert.That(System.IO.File.ReadAllText(AudioProjectSettings.OutputPath), Is.EqualTo(output));
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
        [Test] public void InvalidApplyOnLeaveRetainsUnappliedSettings() {
            var settings = UnityEngine.Object.Instantiate(AudioTestSetup.RequirePreparedFixture());
            try {
                settings.data.mixer = null;
                Assert.Throws<InvalidOperationException>(() => AudioSettingsProvider.Leave(settings, () => true));
                Assert.That(AudioSettingsProvider.Pending(settings), Is.True);
                Assert.That(settings.data.mixer, Is.Null);
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
        [Test] public void NullZeroAndFalseResolveIndependently() {
            var defaults = new SfxOptions { Gain = 0.7f, Pitch = 1.2f, Loop = true, Cooldown = 0.04f };
            var asset = new SfxOptions { Gain = 0f, Loop = false };
            var call = new SfxOptions { Pitch = 2f, Cooldown = 0f };
            var result = new ResolvedSfx(call.Over(asset).Over(defaults));
            Assert.That(result.gain, Is.Zero); Assert.That(result.loop, Is.False); Assert.That(result.pitch, Is.EqualTo(2)); Assert.That(result.cooldown, Is.Zero);
            Assert.That(default(MusicOptions).Gain.HasValue, Is.False);
        }
        [Test] public void OptionsRejectNonfiniteAndInvalidRanges() {
            foreach (float value in new[] { float.NaN, float.PositiveInfinity, -1f, 4f }) Assert.Throws<ArgumentOutOfRangeException>(() => new ResolvedSfx(new SfxOptions { Pitch = value }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResolvedSfx(new SfxOptions { Gain = 2f }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResolvedSfx(new SfxOptions { Cooldown = -1f }));
        }
        [Test] public void SerNullableRoundTripsNullZeroFalseAndReset() {
            var owner = ScriptableObject.CreateInstance<NullableFixture>();
            try {
                owner.options = new SfxOptions { Gain = 0f, Loop = false }; string serialized = JsonUtility.ToJson(owner);
                owner.options = default; JsonUtility.FromJsonOverwrite(serialized, owner);
                Assert.That(owner.options.Gain.HasValue); Assert.That(owner.options.Gain.Value, Is.Zero); Assert.That(owner.options.Loop.HasValue); Assert.That(owner.options.Loop.Value, Is.False); Assert.That(owner.options.Pitch.HasValue, Is.False);
                owner.options.Gain = default; Assert.That(owner.options.Gain.HasValue, Is.False);
            } finally { UnityEngine.Object.DestroyImmediate(owner); }
        }
        [Test] public void KeysKeepGuidIdentityAcrossRenameAndReorder() {
            const string id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"; Assert.That(new SfxKey(id), Is.EqualTo(new SfxKey(id))); Assert.That(new SfxKey(id.ToUpperInvariant()), Is.EqualTo(new SfxKey(id))); Assert.That(new MusicKey(id.ToUpperInvariant()), Is.EqualTo(new MusicKey(id)));
            var one = new[] { (id, "Click"), ("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", "Other") };
            string before = AudioCode.Build("Game.Audio", "hash", one, Array.Empty<(string,string)>());
            Assert.That(AudioCode.Build("Game.Audio", "hash", one.Reverse(), Array.Empty<(string,string)>()), Is.EqualTo(before));
            Assert.That(AudioCode.Build("Game.Audio", "hash", new[] { (id, "Tap") }, Array.Empty<(string,string)>()), Does.Contain(id));
            Assert.Throws<ArgumentException>(() => new SfxKey("Click"));
        }
        [TestCase("class", false)] [TestCase("Bad-Name", false)] [TestCase("1Click", false)] [TestCase("Click", true)]
        public void NamesMustBeCSharpIdentifiers(string name, bool valid) { Assert.That(AudioCompiler.Identifier(name), Is.EqualTo(valid)); }
        [Test] public void SnapshotValidationIsAtomicAndVersioned() {
            var snapshot = AudioSettingsSnapshot.Default; snapshot.Sfx = float.NaN; Assert.Throws<ArgumentOutOfRangeException>(() => snapshot.Validate());
            snapshot = AudioSettingsSnapshot.Default; snapshot.SchemaVersion = 2; Assert.Throws<ArgumentException>(() => snapshot.Validate());
        }
        [Test] public void MixerTemplateHasCorrectTreeAndVolumeBindings() {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Packages/com.riseon.audio/Editor/Templates/Audio.mixer");
            Assert.That(mixer, Is.Not.Null); Assert.DoesNotThrow(() => AudioValidator.Mixer(mixer));
        }
        [Test] public void CatalogRejectsBadCapsDuplicateIdsAndMissingResource() {
            var config = new AudioConfiguration { mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Packages/com.riseon.audio/Editor/Templates/Audio.mixer"), preallocated = 4, maximum = 3 };
            Assert.Throws<InvalidOperationException>(() => config.Validate()); config.preallocated = 0;
            config.sfx.Add(new SfxEntry { guid = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", key = "Missing" }); Assert.Throws<ArgumentException>(() => config.Validate());
        }
        [Test] public void MissingLevelFieldIsReportedOutsideCatalog() {
            string folder = "Assets/__RiseOnAudioTest_" + Guid.NewGuid().ToString("N");
            Assert.That(AssetDatabase.CreateFolder("Assets", System.IO.Path.GetFileName(folder)), Is.Not.Empty);
            var fixture = ScriptableObject.CreateInstance<LevelFixture>(); AssetDatabase.CreateAsset(fixture, folder + "/Level.asset");
            try { Assert.That(AudioValidator.Scan(new[] { folder + "/Level.asset" }, false).Any(issue => issue.Contains("sound") && issue.Contains("required")), Is.True); }
            finally { AssetDatabase.DeleteAsset(folder); }
        }

        [Test] public void FrozenRenamePlansComposeBothTypesAndRejectStaleFiles() {
            var settings = UnityEngine.Object.Instantiate(AudioTestSetup.RequirePreparedFixture(true));
            Assert.That(settings, Is.Not.Null, "Create the isolated Audio fixture before integration tests.");
            var snapshots = new System.Collections.Generic.Dictionary<string, byte[]>();
            try {
                settings.data.sfx[0].key = "Tap"; settings.data.music[0].key = "Title";
                var preview = AudioCompiler.Preview(settings); Assert.That(preview.Paths.Any(path => path.EndsWith("RenameCaller.cs")), Is.True);
                // Refactoring must never rewrite callers belonging to another project fixture.
                foreach (string path in preview.Paths) {
                    Assert.That(System.IO.Path.GetFullPath(path).StartsWith(System.IO.Path.GetFullPath(AudioTestSetup.Folder) + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), Is.True, path);
                    snapshots[path] = System.IO.File.ReadAllBytes(path);
                }
                preview.changes.Write();
                string caller = System.IO.File.ReadAllText(preview.Paths.Single(path => path.EndsWith("RenameCaller.cs")));
                Assert.That(caller, Does.Contain("SfxKeys.Tap")); Assert.That(caller, Does.Contain("MusicKeys.Title")); Assert.That(caller, Does.Contain("SfxKeys.Click in a string"));
                foreach (var pair in snapshots) System.IO.File.WriteAllBytes(pair.Key, pair.Value);
                string changed = preview.Paths.Single(path => path.EndsWith("RenameCaller.cs")); System.IO.File.AppendAllText(changed, " // external edit");
                Assert.Throws<InvalidOperationException>(() => preview.changes.Write());
            } finally { foreach (var pair in snapshots) System.IO.File.WriteAllBytes(pair.Key, pair.Value); UnityEngine.Object.DestroyImmediate(settings); }
        }

        [Test] public void DeletingAKeyWithCompiledCallersRefusesToChangeGeneratedOutput() {
            var settings=UnityEngine.Object.Instantiate(AudioTestSetup.RequirePreparedFixture(true));
            byte[] output=System.IO.File.ReadAllBytes(AudioProjectSettings.OutputPath);
            byte[] runtimeBytes=System.IO.File.ReadAllBytes(AudioProjectSettings.RuntimePath);
            var runtime=AssetDatabase.LoadAssetAtPath<AudioSettings>(AudioProjectSettings.RuntimePath);
            string runtimeJson=EditorJsonUtility.ToJson(runtime);
            try {
                settings.data.sfx.Clear();
                var error=Assert.Throws<InvalidOperationException>(()=>AudioCompiler.Apply(settings));
                Assert.That(error.Message,Does.Contain("still used"));Assert.That(System.IO.File.ReadAllBytes(AudioProjectSettings.OutputPath),Is.EqualTo(output));
                Assert.That(System.IO.File.ReadAllBytes(AudioProjectSettings.RuntimePath),Is.EqualTo(runtimeBytes));
            }finally{
                // A regression in Apply must fail the assertion without corrupting the fixture's next tests.
                if (!System.IO.File.Exists(AudioProjectSettings.OutputPath) || !System.IO.File.ReadAllBytes(AudioProjectSettings.OutputPath).SequenceEqual(output))
                    System.IO.File.WriteAllBytes(AudioProjectSettings.OutputPath,output);
                if (!System.IO.File.Exists(AudioProjectSettings.RuntimePath) || !System.IO.File.ReadAllBytes(AudioProjectSettings.RuntimePath).SequenceEqual(runtimeBytes))
                    System.IO.File.WriteAllBytes(AudioProjectSettings.RuntimePath,runtimeBytes);
                EditorJsonUtility.FromJsonOverwrite(runtimeJson,runtime);
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test] public void BuildHookRejectsStaleAuthoringWithoutApplyingOrRepairingIt() {
            var settings=AudioTestSetup.RequirePreparedFixture();var scenes=EditorBuildSettings.scenes;int maximum=settings.data.maximum;
            byte[] output=System.IO.File.ReadAllBytes(AudioProjectSettings.OutputPath);
            try {
                // This isolated fixture has no app scenes; resource dependencies still go through the build hook.
                EditorBuildSettings.scenes=Array.Empty<EditorBuildSettingsScene>();
                Assert.DoesNotThrow(()=>new AudioValidator().OnPreprocessBuild(null));
                settings.data.maximum=maximum+1;
                var error=Assert.Throws<UnityEditor.Build.BuildFailedException>(()=>new AudioValidator().OnPreprocessBuild(null));
                Assert.That(error.Message,Does.Contain("unapplied"));Assert.That(System.IO.File.ReadAllBytes(AudioProjectSettings.OutputPath),Is.EqualTo(output));
            }finally{settings.data.maximum=maximum;EditorBuildSettings.scenes=scenes;}
        }
        [Test] public void RevertCopiesTheAppliedSnapshotWithoutLosingResourceReferences() {
            var settings=UnityEngine.Object.Instantiate(AudioTestSetup.RequirePreparedFixture());
            try {
                var resource=settings.applied.sfx[0].sound.Resource;string key=settings.applied.sfx[0].key;
                settings.data.sfx[0].key="Changed";AudioCompiler.Revert(settings);
                Assert.That(settings.data.sfx[0].key,Is.EqualTo(key));Assert.That(settings.data.sfx[0].sound.Resource,Is.EqualTo(resource));
                settings.data.sfx[0].key="ChangedAgain";Assert.That(settings.applied.sfx[0].key,Is.EqualTo(key));
            }finally{UnityEngine.Object.DestroyImmediate(settings);}
        }
        [Test] public void ArcProfileValidatesNativeManualAndInfiniteAutomaticContainers() {
            var fixture = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/AudioVerification/Tone.wav"); Assert.That(fixture, Is.Not.Null);
            var type = typeof(AudioResource).Assembly.GetType("UnityEngine.Audio.AudioRandomContainer", true);
            var elementType = typeof(AudioResource).Assembly.GetType("UnityEngine.Audio.AudioContainerElement", true);
            var arc = (AudioResource)Activator.CreateInstance(type, true); var element = (UnityEngine.Object)Activator.CreateInstance(elementType, true);
            try {
                using (var item = new SerializedObject(element)) { item.FindProperty("m_AudioClip").objectReferenceValue=fixture; item.FindProperty("m_Enabled").boolValue=true; item.ApplyModifiedPropertiesWithoutUndo(); }
                using var container = new SerializedObject(arc);
                var entries=container.FindProperty("m_Elements");entries.arraySize=1;entries.GetArrayElementAtIndex(0).objectReferenceValue=element;
                container.FindProperty("m_TriggerMode").intValue=0;container.ApplyModifiedPropertiesWithoutUndo();
                Assert.DoesNotThrow(() => AudioValidator.Resource(arc,false)); Assert.Throws<InvalidOperationException>(() => AudioValidator.Resource(arc,true));
                container.Update();container.FindProperty("m_TriggerMode").intValue=1;container.FindProperty("m_LoopMode").intValue=0;container.FindProperty("m_PlaybackMode").intValue=1;
                container.FindProperty("m_AutomaticTriggerMode").intValue=1;container.FindProperty("m_AutomaticTriggerTime").floatValue=0;container.FindProperty("m_AutomaticTriggerTimeRandomizationEnabled").boolValue=false;container.ApplyModifiedPropertiesWithoutUndo();
                Assert.DoesNotThrow(() => AudioValidator.Resource(arc,true));Assert.Throws<InvalidOperationException>(() => AudioValidator.Resource(arc,false));
                container.Update();container.FindProperty("m_AutomaticTriggerMode").intValue=0;container.FindProperty("m_AutomaticTriggerTime").floatValue=1;container.ApplyModifiedPropertiesWithoutUndo();Assert.Throws<InvalidOperationException>(() => AudioValidator.Resource(arc,true));
                container.Update();container.FindProperty("m_PlaybackMode").intValue=0;container.ApplyModifiedPropertiesWithoutUndo();Assert.DoesNotThrow(() => AudioValidator.Resource(arc,true));
            } finally { UnityEngine.Object.DestroyImmediate(arc);UnityEngine.Object.DestroyImmediate(element); }
        }
        [Test] public void PreviewWindowCloseReleasesSourcesAndResources() {
            var window = ScriptableObject.CreateInstance<PreviewOwner>(); var clip = AudioClip.Create("Test", 4410, 1, 44100, false);
            try { AudioPreview.Play(window, new Sfx(clip)); Assert.That(AudioPreview.Count, Is.EqualTo(1)); AudioPreview.StopAll(); Assert.That(AudioPreview.Count, Is.Zero); Assert.That(Resources.FindObjectsOfTypeAll<AudioSource>().Any(source => source.gameObject.name is "Audio preview"), Is.False); }
            finally { AudioPreview.StopAll(); UnityEngine.Object.DestroyImmediate(window); UnityEngine.Object.DestroyImmediate(clip); }
        }
    }
    internal sealed class PreviewOwner : EditorWindow { }
}