using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Scene;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RiseOn.Audio.Scene.Editor {
    internal sealed class AudioSceneValidation : IPreprocessBuildWithReport {
        public int callbackOrder => -90;

        internal static EditorBuildSettingsScene[] BuildScenes {
            get {
                var profile = BuildProfile.GetActiveBuildProfile();
                return profile && profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.scenes;
            }
        }

        internal static IEnumerable<string> Issues(AudioSceneSettings settings) {
            var issues = new List<string>();
            if (!settings) return new[] { "Create the scene music table in Audio > Scene." };
            try { settings.Validate(); } catch (Exception error) { issues.Add(error.Message); }
            string path = AssetDatabase.GetAssetPath(settings);
            if (!path.EndsWith("/Resources/" + AudioSceneSettings.ResourcePath + ".asset", StringComparison.Ordinal))
                issues.Add("The scene music table must be named RiseOnAudioSceneSettings.asset and live directly in a Resources folder (Resources key: RiseOnAudioSceneSettings).");
            var enabled = BuildScenes.Where(scene => scene.enabled).Select(scene => AssetDatabase.AssetPathToGUID(scene.path)).ToHashSet();
            foreach (var entry in settings.entries.Where(entry => entry != null)) {
                if (!enabled.Contains(entry.scene.Guid)) issues.Add("Scene music row is missing from the enabled build scenes: " + entry.scene);
                if (entry.music.Resource && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(entry.music.Resource)))
                    issues.Add("Save the scene music resource as an asset: " + entry.music.Resource.name);
            }
            return issues.Distinct();
        }

        internal static bool HasConflict(AudioSceneSettings settings, MusicOverride owner) {
            if (!settings || !owner) return false;
            string guid = AssetDatabase.AssetPathToGUID(owner.gameObject.scene.path);
            return !string.IsNullOrEmpty(guid) && settings.Contains(new SceneId(guid));
        }

        internal static string[] Audit(AudioSceneSettings settings) {
            var warnings = new List<string>();
            foreach (var id in settings.entries.Where(entry => entry != null && !entry.scene.IsEmpty).Select(entry => entry.scene).Distinct()) {
                string path = AssetDatabase.GUIDToAssetPath(id.Guid);
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try {
                    foreach (var root in scene.GetRootGameObjects())
                        foreach (var owner in root.GetComponentsInChildren<MusicOverride>(true))
                            warnings.Add(path + ": MusicOverride on " + owner.name + " overrides this scene's background for its lifetime. Remove one assignment if this is unintentional.");
                } finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            return warnings.ToArray();
        }

        public void OnPreprocessBuild(BuildReport report) {
            var settings = AudioSceneAuthoring.Find();
            var issues = Issues(settings).ToArray();
            if (issues.Length > 0) throw new BuildFailedException(string.Join("\n", issues));
            foreach (string warning in Audit(settings)) UnityEngine.Debug.LogWarning("Audio Scene: " + warning, settings);
        }
    }

    [CustomEditor(typeof(MusicOverride), true), CanEditMultipleObjects]
    internal sealed class SceneMusicOverrideInspector : UnityEditor.Editor {
        public override void OnInspectorGUI() {
            try {
                var settings = AudioSceneAuthoring.Find();
                foreach (var owner in targets.OfType<MusicOverride>()) if (AudioSceneValidation.HasConflict(settings, owner)) {
                    EditorGUILayout.HelpBox("This scene also has a music table row. MusicOverride takes precedence for its lifetime.", MessageType.Warning);
                    if (GUILayout.Button("Open scene music table")) SettingsService.OpenProjectSettings(AudioSceneSettingsProvider.Page);
                    break;
                }
            } catch (Exception error) { EditorGUILayout.HelpBox(error.Message, MessageType.Error); }
            DrawDefaultInspector();
        }
    }
}