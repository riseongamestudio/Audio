using System;
using System.Collections.Generic;
using NUnit.Framework;
using RiseOn.Core.Editor;

namespace RiseOn.Audio.Editor.Tests {
    public sealed class AudioSetupActionTests {
        sealed class Backend : IAudioSetupBackend {
            internal string revision = "before";
            internal bool playing;
            internal int creates;
            internal int applies;
            internal bool invalid;
            internal List<FileChange> changes = new() { new FileChange("Assets/RiseOn/Audio/Generated/AudioKeys.g.cs", "old", "new", "write") };
            public string Revision => revision;
            public bool Playing => playing;
            public List<FileChange> Preview(string id) => changes.ConvertAll(change => new FileChange(change.path, change.beforeHash, change.afterHash, change.operation));
            public void Create() => creates++;
            public void Apply() => applies++;
            public void Validate() { if (invalid) throw new InvalidOperationException("Audio catalog is invalid."); }
        }

        [Test] public void MixerTemplateResolvesOutsideEmbeddedPackages() {
            var path = AudioProjectSettings.MixerTemplateFile();
            Assert.That(System.IO.Path.IsPathRooted(path), Is.True);
            Assert.That(System.IO.File.ReadAllBytes(path), Is.Not.Empty);
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(AudioProjectSettings.MixerTemplate), Is.Not.Null);
        }

        [Test] public void PreviewCreateIncludesBothEmptyOutputDirectoriesWithoutWriting() {
            if (AudioProjectSettings.Find() || System.IO.Directory.Exists(AudioProjectSettings.Folder))
                Assert.Ignore("Requires an empty Audio setup.");
            var changes = new AudioSetupBackend().Preview(AudioSetupAction.SettingsCreate);
            foreach (var name in new[] { "Generated.meta", "Resources.meta", "Editor.meta", "Audio.mixer", "Audio.mixer.meta", "Editor/Audio.asset" })
                Assert.That(changes.Exists(change => change.path == AudioProjectSettings.Folder + "/" + name), Is.True, name);
            Assert.That(System.IO.Directory.Exists(AudioProjectSettings.Folder), Is.False);
        }

        [Test] public void HeadlessAdditionsAreAllowedButCallerRefactorsNeverEnterAnalysis() {
            var settings = UnityEngine.ScriptableObject.CreateInstance<AudioProjectSettings>();
            try {
                settings.outputHash = "published";
                settings.appliedNamespace = settings.data.codeNamespace;
                settings.applied = new AudioConfiguration();
                settings.applied.sfx.Add(new SfxEntry { guid = "a", key = "Pop" });
                settings.applied.music.Add(new MusicEntry { guid = "b", key = "Theme" });
                settings.data.sfx.Add(new SfxEntry { guid = "a", key = "Pop" });
                settings.data.sfx.Add(new SfxEntry { guid = "c", key = "Tap" });
                settings.data.music.Add(new MusicEntry { guid = "b", key = "Theme" });
                Assert.DoesNotThrow(() => AudioSetupBackend.CheckIdentities(settings));
                settings.data.sfx[0].key = "NewPop";
                Assert.Throws<InvalidOperationException>(() => AudioSetupBackend.CheckIdentities(settings));
                settings.data.sfx[0].key = "Pop";
                settings.data.codeNamespace = "Game.NewAudio";
                Assert.Throws<InvalidOperationException>(() => AudioSetupBackend.CheckIdentities(settings));
                settings.data.codeNamespace = settings.appliedNamespace;
                settings.data.music.Clear();
                Assert.Throws<InvalidOperationException>(() => AudioSetupBackend.CheckIdentities(settings));
                settings.applied = null;
                Assert.Throws<InvalidOperationException>(() => AudioSetupBackend.CheckIdentities(settings));
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }

        [Test] public void ActionsUseStrictEmptyTypedInputAndHeadlessDescriptors() {
            foreach (var id in new[] { AudioSetupAction.SettingsCreate, AudioSetupAction.SettingsValidate, AudioSetupAction.CatalogPreview, AudioSetupAction.CatalogApply }) {
                var descriptor = new AudioSetupAction(id).Descriptor;
                Assert.That(descriptor.headless, Is.True);
                Assert.That(descriptor.inputSchema, Is.EqualTo("{}"));
                Assert.That(descriptor.kind, Is.EqualTo(id is AudioSetupAction.SettingsValidate or AudioSetupAction.CatalogPreview ? ActionKind.Edit : ActionKind.Mutation));
            }
        }

        [Test] public void PreviewNeverCallsCreateOrApplyAndUnknownInputIsRejected() {
            var backend = new Backend(); var action = new AudioSetupAction(AudioSetupAction.CatalogApply, backend);
            Assert.Throws<ArgumentException>(() => action.Preview("{\"unknown\":true}"));
            var plan = action.Preview("{}");
            Assert.That(backend.creates, Is.EqualTo(0)); Assert.That(backend.applies, Is.EqualTo(0));
            Assert.That(plan.changes, Has.Count.EqualTo(1)); Assert.That(plan.requiresRecompile, Is.True);
        }

        [Test] public void StaleRevisionAndTamperedOutputListCannotWrite() {
            var backend = new Backend(); var action = new AudioSetupAction(AudioSetupAction.CatalogApply, backend);
            var plan = action.Preview("{}"); backend.revision = "edited";
            Assert.That(action.Apply(plan, plan.revision).status, Is.EqualTo("stalePlan")); Assert.That(backend.applies, Is.EqualTo(0));
            backend.revision = "before"; plan = action.Preview("{}"); plan.changes[0].path = "Assets/Unrelated.asset";
            Assert.That(action.Apply(plan, plan.revision).status, Is.EqualTo("stalePlan")); Assert.That(backend.applies, Is.EqualTo(0));
        }

        [Test] public void EmptyOutputsAreIdempotentAndDoNotEnterMutation() {
            var backend = new Backend { changes = new List<FileChange>() }; var action = new AudioSetupAction(AudioSetupAction.CatalogApply, backend);
            var plan = action.Preview("{}"); var result = action.Apply(plan, plan.revision);
            Assert.That(result.status, Is.EqualTo("noOp")); Assert.That(result.changed, Is.False); Assert.That(backend.applies, Is.EqualTo(0));
        }

        [Test] public void ValidationIsReadOnlyAndReturnsTypedNeedsInput() {
            var backend = new Backend { invalid = true }; var action = new AudioSetupAction(AudioSetupAction.SettingsValidate, backend);
            var plan = action.Preview("{}"); var result = action.Apply(plan, plan.revision);
            Assert.That(result.status, Is.EqualTo("needsInput")); Assert.That(backend.creates, Is.EqualTo(0)); Assert.That(backend.applies, Is.EqualTo(0));
        }
    }
}