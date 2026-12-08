using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
namespace RiseOn.Audio.Editor {
    [InitializeOnLoad]
    internal sealed class AudioValidator : IPreprocessBuildWithReport {
        public int callbackOrder => -100;
        static AudioValidator() {
            AudioManager.resourceValidator = Resource;
            AssemblyReloadEvents.beforeAssemblyReload += AudioSdk.Shutdown;
            AudioBootStep.editorSettings = () => { var owner = AudioProjectSettings.Find(); if (!owner) throw new InvalidOperationException("Create Audio setup before configuring its Boot step."); return (owner.data.boot, owner); };
            EditorApplication.playModeStateChanged += state => {
                if (state is not PlayModeStateChange.ExitingEditMode || Environment.GetCommandLineArgs().Contains("-runTests")) return;
                var issues = BuildIssues().ToArray();
                if (issues.Length is 0) return;
                foreach (string issue in issues) UnityEngine.Debug.LogError("Audio: " + issue);
                EditorApplication.isPlaying = false;
            };
        }
        public void OnPreprocessBuild(BuildReport report) { var issues = BuildIssues().ToArray(); if (issues.Length > 0) throw new BuildFailedException(string.Join("\n", issues)); }
        internal static IEnumerable<string> ConfigurationIssues(AudioConfiguration data) {
            var issues = new List<string>();
            try { data.Validate(); } catch (Exception error) { issues.Add(error.Message); }
            try { Mixer(data.mixer); } catch (Exception error) { issues.Add(error.Message); }
            foreach (var entry in data.sfx.Where(entry => entry != null)) {
                try { Resource(entry.sound.Resource, false); } catch (Exception error) { issues.Add("SFX " + entry.key + ": " + error.Message); }
            }
            foreach (var entry in data.music.Where(entry => entry != null)) {
                try { Resource(entry.sound.Resource, true); } catch (Exception error) { issues.Add("Music " + entry.key + ": " + error.Message); }
            }
            issues.AddRange(AudioSceneModule.Issues(data));
            return issues.Distinct();
        }
        internal static void Mixer(AudioMixer mixer) {
            if (!mixer) throw new InvalidOperationException("Assign the game mixer.");
            var master = mixer.FindMatchingGroups("Master").SingleOrDefault(group => group.name is "Master") ?? throw new InvalidOperationException("Mixer needs one Master group.");
            var serialized = new SerializedObject(mixer);
            var exposed = serialized.FindProperty("m_ExposedParameters") ?? throw new InvalidOperationException("Unsupported mixer parameter schema.");
            var groups = new[] { master }.Concat(mixer.FindMatchingGroups("Music").Where(group => group.name is "Music")).Concat(mixer.FindMatchingGroups("Sfx").Where(group => group.name is "Sfx")).ToArray();
            if (groups.Length is not 3) throw new InvalidOperationException("Mixer needs exactly one Master/Music/Sfx group.");
            var children = new SerializedObject(master).FindProperty("m_Children") ?? throw new InvalidOperationException("Unsupported mixer group schema.");
            foreach (var group in groups) {
                if (group != master && !Enumerable.Range(0, children.arraySize).Any(index => children.GetArrayElementAtIndex(index).objectReferenceValue == group)) throw new InvalidOperationException(group.name + " must be a direct child of Master.");
                var volume = new SerializedObject(group).FindProperty("m_Volume") ?? throw new InvalidOperationException("Unsupported mixer volume schema.");
                string expected = "User" + group.name;
                var matching = Enumerable.Range(0, exposed.arraySize).Select(index => exposed.GetArrayElementAtIndex(index)).Where(item => item.FindPropertyRelative("name")?.stringValue == expected).ToArray();
                if (matching.Length is not 1 || !SerializedProperty.DataEquals(matching[0].FindPropertyRelative("guid"), volume)) throw new InvalidOperationException(expected + " must expose the volume of " + group.name + ". Open the mixer to repair it.");
            }
        }
        internal static void Resource(AudioResource resource, bool music) {
            AudioValidation.Resource(resource); if (resource is AudioClip clip) { if (clip.loadState is AudioDataLoadState.Failed) throw new InvalidOperationException("Audio clip failed to load: " + clip.name); return; }
            if (!Application.unityVersion.StartsWith("6000.3.", StringComparison.Ordinal) || resource.GetType().FullName is not "UnityEngine.Audio.AudioRandomContainer") throw new InvalidOperationException("Unsupported ARC schema: " + resource.name);
            using var serialized = new SerializedObject(resource);
            var elements = serialized.FindProperty("m_Elements");
            if (elements == null || !elements.isArray) throw new InvalidOperationException("Unsupported ARC schema: elements.");
            int enabled = 0;
            for (var i = 0; i < elements.arraySize; i++) {
                var element = elements.GetArrayElementAtIndex(i).objectReferenceValue;
                if (!element) throw new InvalidOperationException("ARC has a missing element.");
                using var item = new SerializedObject(element);
                var active = item.FindProperty("m_Enabled"); var audio = item.FindProperty("m_AudioClip");
                if (active == null || audio == null) throw new InvalidOperationException("Unsupported ARC element schema.");
                if (!active.boolValue) continue;
                if (audio.objectReferenceValue is not AudioClip sound) throw new InvalidOperationException("ARC has an enabled element without a clip.");
                Resource(sound, false); ++enabled;
            }
            if (enabled is 0) throw new InvalidOperationException("ARC needs at least one enabled clip.");
            int trigger = Number(serialized, "m_TriggerMode");
            if (!music) { if (trigger is not 0) throw new InvalidOperationException("SFX ARC requires Manual trigger mode."); return; }
            if (trigger is not 1 || Number(serialized, "m_LoopMode") is not 0) throw new InvalidOperationException("Music ARC requires Automatic and Infinite.");
            int playback = Number(serialized, "m_PlaybackMode");
            if (playback is not (0 or 1 or 2)) throw new InvalidOperationException("Unsupported ARC playback mode.");
            if (playback is 1 or 2) {
                if (Number(serialized, "m_AutomaticTriggerMode") is not 1) throw new InvalidOperationException("Shuffle/Random music ARC requires Offset; Pulse/overlap is unsupported.");
                var time = serialized.FindProperty("m_AutomaticTriggerTime");
                if (time == null || time.propertyType is not SerializedPropertyType.Float) throw new InvalidOperationException("Unsupported ARC trigger time schema.");
                if (time.floatValue is not 0 || Flag(serialized, "m_AutomaticTriggerTimeRandomizationEnabled")) throw new InvalidOperationException("Shuffle/Random music ARC requires Offset Time=0 and time randomization disabled.");
            }
            static int Number(SerializedObject serialized, string name) { var property = serialized.FindProperty(name); if (property == null || property.propertyType is not (SerializedPropertyType.Integer or SerializedPropertyType.Enum)) throw new InvalidOperationException("Unsupported ARC schema: " + name); return property.intValue; }
            static bool Flag(SerializedObject serialized, string name) { var property = serialized.FindProperty(name); if (property == null || property.propertyType is not SerializedPropertyType.Boolean) throw new InvalidOperationException("Unsupported ARC schema: " + name); return property.boolValue; }
        }
        internal static IEnumerable<string> BuildIssues() {
            AudioProjectSettings settings;
            try { settings = AudioProjectSettings.Find(); } catch (Exception error) { return new[] { error.Message }; }
            if (!settings) return new[] { "Create Audio setup in Project Settings > RiseOn > Audio." };
            var issues = ConfigurationIssues(settings.data).ToList();
            try { AudioCompiler.ValidateApplied(settings); } catch (Exception error) { issues.Add(error.Message); }
            var roots = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path)
                .Concat(AssetFindUtils.Paths("t:Object").Where(path => path.StartsWith("Assets/", StringComparison.Ordinal) && path.Contains("/Resources/")))
                .Concat(UnityEditor.PlayerSettings.GetPreloadedAssets().Where(asset => asset).Select(AssetDatabase.GetAssetPath));
            issues.AddRange(Scan(AssetDatabase.GetDependencies(roots.Distinct().ToArray(), true), false, settings.data)); return issues;
        }
        internal static IEnumerable<string> Scan(IEnumerable<string> paths, bool audit, AudioConfiguration configuration = null) {
            var issues = new List<string>();
            configuration ??= AudioProjectSettings.Find()?.data;
            foreach (string path in paths.Distinct().Where(path => path.StartsWith("Assets/", StringComparison.Ordinal))) {
                if (path.EndsWith(".unity", StringComparison.Ordinal)) {
                    var scene = EditorSceneManager.OpenPreviewScene(path);
                    try { foreach (var root in scene.GetRootGameObjects()) Visit(root, path, audit, configuration, issues); }
                    finally { EditorSceneManager.ClosePreviewScene(scene); }
                } else {
                    foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path)) {
                        if (asset is GameObject gameObject) Visit(gameObject, path, audit, configuration, issues);
                        else if (asset is ScriptableObject) Inspect(asset, path, audit, configuration, issues);
                    }
                }
            }
            return issues.Distinct();
            static void Visit(GameObject gameObject, string path, bool audit, AudioConfiguration configuration, List<string> issues) {
                foreach (var component in gameObject.GetComponentsInChildren<Component>(true)) if (component) Inspect(component, path, audit, configuration, issues);
            }
            static void Inspect(UnityEngine.Object owner, string path, bool audit, AudioConfiguration configuration, List<string> issues) {
                if (audit && owner is AudioSource source) issues.Add(path + ": Direct AudioSource " + source.name + "; playOnAwake=" + source.playOnAwake + "; route=" + (source.outputAudioMixerGroup ? source.outputAudioMixerGroup.name : "None") + "; resource=" + (source.resource ? source.resource.name : "Missing") + ". Review ownership and duplicate playback.");
                using var serialized = new SerializedObject(owner); var property = serialized.GetIterator();
                while (property.Next(true)) {
                    if (!AudioSceneModule.Inspect(owner, property)) continue;
                    if (property.type is "SfxKey" or "MusicKey") {
                        string guid = property.FindPropertyRelative("guid")?.stringValue;
                        if (!string.IsNullOrEmpty(guid)) {
                            try { var data = configuration ?? throw new InvalidOperationException("Create Audio setup before validating typed keys."); if (property.type is "SfxKey") _ = data.Resolve(new SfxKey(guid)); else _ = data.Resolve(new MusicKey(guid)); }
                            catch (Exception error) { issues.Add(path + ": " + owner.name + "." + property.propertyPath + ": " + error.Message); }
                        }
                    }
                    if (property.type is not ("Sfx" or "Music")) continue;
                    bool music = property.type is "Music"; var resource = property.FindPropertyRelative("resource")?.objectReferenceValue as AudioResource;
                    try {
                        Resource(resource, music);
                        if (music) AudioValidation.Gain(SoundDrawer.ReadMusic(property).Overrides.Gain.GetValueOrDefault(1));
                        else _ = AudioValidation.Resolve(SoundDrawer.ReadSfx(property), configuration?.defaults ?? default);
                    } catch (Exception error) { issues.Add(path + ": " + owner.name + "." + property.propertyPath + ": " + error.Message); }
                }
            }
        }
    }
}