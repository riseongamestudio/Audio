using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RiseOn.Core.Editor;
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
            EditorApplication.playModeStateChanged += state => {
                if (state is not PlayModeStateChange.ExitingEditMode || Environment.GetCommandLineArgs().Contains("-runTests")) return;
                var issues = BuildIssues().ToArray();
                if (issues.Length is 0) return;
                foreach (string issue in issues) UnityEngine.Debug.LogError("Audio: " + issue);
                EditorApplication.isPlaying = false;
            };
        }
        public void OnPreprocessBuild(BuildReport report) { var issues = BuildIssues().ToArray(); if (issues.Length > 0) throw new BuildFailedException(string.Join("\n", issues)); }
        internal static IEnumerable<string> ConfigurationIssues(AudioConfiguration data) => AudioSetupValidation.ConfigurationIssues(data);
        internal static void Mixer(AudioMixer mixer) => AudioSetupValidation.Mixer(mixer);
        internal static void Resource(AudioResource resource, bool music) => AudioSetupValidation.Resource(resource, music);
        internal static IEnumerable<string> BuildIssues() {
            AudioProjectSettings settings;
            try { settings = AudioProjectSettings.Find(); } catch (Exception error) { return new[] { error.Message }; }
            if (!settings) return new[] { "Create Audio setup in Project Settings > RiseOn > Audio." };
            var issues = ConfigurationIssues(settings.data).ToList();
            try { AudioCompiler.ValidateApplied(settings); } catch (Exception error) { issues.Add(error.Message); }
            var roots = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path)
                .Concat(AssetFindUtility.Paths("t:Object").Where(path => path.StartsWith("Assets/", StringComparison.Ordinal) && path.Contains("/Resources/")))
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