using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using RiseOn.Core.Editor;
using RiseOn.Core.Editor.SearchWindow;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RiseOn.Audio.Editor {
    [InitializeOnLoad]
    internal static class AudioSceneModule {
        internal const string Package = "com.riseon.scene";
        internal const string Range = ">=4.0.0 <5.0.0";
        private static readonly PackAdapter scene = new("Scene", Package, "../Scene");
        private static readonly PackAdapters adapters = new(typeof(AudioProjectSettings), scene);
        private static readonly SectionRows rows = new();
        private static string error;
        private static string[] warnings = Array.Empty<string>();

        static AudioSceneModule() {
            EditorApplication.projectChanged += ClearAudit;
            Undo.undoRedoPerformed += ClearAudit;
        }

        private static void ClearAudit() { warnings = Array.Empty<string>(); }

        internal static bool Supports(string version) {
            var match = Regex.Match(version ?? "", @"\A(4)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?\z");
            return match.Success && !(match.Groups[2].Value is "0" && match.Groups[3].Value is "0" && match.Groups[4].Success);
        }

        internal static bool Available => PackageInfo.FindForPackageName(Package) is { } info && Supports(info.version);
        internal static string PackageIssue(string version) {
            return version != null && !Supports(version) ? "Scene music requires " + Package + " " + Range + "; installed " + version + ". Install a supported version to enable the module." : null;
        }

        internal static void DrawIssues() {
            string issue = PackageIssue(PackageInfo.FindForPackageName(Package)?.version);
            if (issue != null) {
                EditorGUILayout.HelpBox(issue, MessageType.Warning);
                if (GUILayout.Button("Install supported Scene")) PackageJobs.Change("Installing Scene", new[] { Package + "@4.0.0" }, null);
            }
            foreach (string warning in warnings) {
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
                if (GUILayout.Button("Show scene")) EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(warning.Split(':')[0]));
            }
            if (error != null) {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                if (GUILayout.Button("Show Audio authoring")) EditorGUIUtility.PingObject(AudioProjectSettings.Find());
            }
        }

        internal static EditorBuildSettingsScene[] BuildScenes {
            get {
                var profile = BuildProfile.GetActiveBuildProfile();
                return profile && profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.scenes;
            }
        }

        internal static IEnumerable<string> Issues(AudioConfiguration data) {
            if (!Available || data.sceneMusic.Count is 0) return Array.Empty<string>();
            var issues = new List<string>();
            try { SceneMusicEntry.Validate(data.sceneMusic); } catch (Exception exception) { issues.Add(exception.Message); }
            var enabled = BuildScenes.Where(item => item.enabled).Select(item => AssetDatabase.AssetPathToGUID(item.path)).ToHashSet();
            foreach (var entry in data.sceneMusic.Where(entry => entry != null)) {
                if (!enabled.Contains(entry.sceneGuid)) issues.Add("Scene music row is missing from the enabled build scenes: " + entry.sceneGuid);
                try {
                    AudioValidator.Resource(entry.music.Resource, true);
                    if (entry.music.Resource && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(entry.music.Resource))) issues.Add("Save the scene music resource as an asset: " + entry.music.Resource.name);
                } catch (Exception exception) { issues.Add(exception.Message); }
            }
            return issues.Distinct();
        }

        internal static bool Inspect(UnityEngine.Object owner, SerializedProperty property) {
            if (owner is not (AudioSettings or AudioProjectSettings)) return true;
            bool mapping = property.propertyPath.StartsWith("data.sceneMusic.", StringComparison.Ordinal) || property.propertyPath.StartsWith("applied.sceneMusic.", StringComparison.Ordinal);
            return !mapping || Available;
        }

        internal static bool HasConflict(AudioConfiguration data, MusicOverride owner) {
            string guid = owner ? AssetDatabase.AssetPathToGUID(owner.gameObject.scene.path) : null;
            return !string.IsNullOrEmpty(guid) && data.sceneMusic.Any(entry => entry != null && entry.sceneGuid == guid);
        }

        internal static string[] Audit(AudioConfiguration data) {
            var result = new List<string>();
            foreach (string guid in data.sceneMusic.Where(entry => entry != null).Select(entry => entry.sceneGuid).Distinct()) {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path)) continue;
                var preview = EditorSceneManager.OpenPreviewScene(path);
                try {
                    foreach (var root in preview.GetRootGameObjects())
                        foreach (var owner in root.GetComponentsInChildren<MusicOverride>(true))
                            result.Add(path + ": MusicOverride on " + owner.name + " overrides the background for its lifetime.");
                } finally { EditorSceneManager.ClosePreviewScene(preview); }
            }
            return result.ToArray();
        }

        internal static void Draw(AudioProjectSettings settings, InspectorProperty root) {
            adapters.Load();
            bool available = Available;
            using var section = Section.Foldout("Audio.SceneMusic", "Scene music", "Background below music overrides. Unlisted scenes use Default music. Additive loads leave it unchanged.", open: true, buttons: 1, padded: false,
                onFold: (expanded, recursive) => { if (root != null) AudioSettingsProvider.Fold(root, expanded, recursive); }, showArrow: settings && settings.data.sceneMusic.Count > 0);
            using (new EditorGUI.DisabledScope(!available || !settings || Application.isPlaying)) {
                var used = settings ? settings.data.sceneMusic.Where(entry => entry != null).Select(entry => entry.sceneGuid).ToHashSet() : new HashSet<string>();
                var choices = BuildScenes.Where(item => item.enabled)
                    .Select(item => new SearchChoice<string>(System.IO.Path.GetFileNameWithoutExtension(item.path), AssetDatabase.AssetPathToGUID(item.path)))
                    .Where(item => !used.Contains(item.Value)).ToList();
                SectionRows.AddButton(section, 0, "scene", choices, guid => settings.Change("Add scene music", () => settings.data.sceneMusic.Add(new SceneMusicEntry { sceneGuid = guid })));
            }
            if (!section.Open) return;
            if (!available) {
                EditorGUILayout.HelpBox("Requires " + Package + " " + Range + ". Saved mappings stay in Audio when Scene is removed.", MessageType.Info);
                if (PackageInfo.FindForPackageName(Package) == null) {
                    var row = adapters.Missing(scene);
                    // A registry install is pinned to the supported major; local installs use PackAdapters' sibling lookup.
                    var local = PackageInfo.FindForAssembly(typeof(AudioProjectSettings).Assembly)?.source is UnityEditor.PackageManager.PackageSource.Local;
                    var versions = row.Versions?.Where(Supports).ToArray();
                    string latest = versions?.FirstOrDefault() ?? "4.0.0";
                    PackageRow.Draw(EditorGUILayout.GetControlRect(), local && row.Install != null ? row : new PackageRow("Scene", null, latest, () => Install(latest), null, versions: versions, installVersion: Install));
                }
            }
            using (new EditorGUI.DisabledScope(!available || !settings || Application.isPlaying)) {
                if (settings && root != null) {
                    rows.Draw(settings.data.sceneMusic.Count, index => {
                        var entry = settings.data.sceneMusic[index];
                        var choices = BuildScenes.Where(item => item.enabled).Select(item => (System.IO.Path.GetFileNameWithoutExtension(item.path), AssetDatabase.AssetPathToGUID(item.path))).ToList();
                        if (entry != null && choices.All(item => item.Item2 != entry.sceneGuid)) choices.Add(("Missing scene: " + entry.sceneGuid, entry.sceneGuid));
                        ChoiceFieldUtility.Value(new GUIContent("Scene"), choices, entry?.sceneGuid ?? "", guid => settings.Change("Set music scene", () => entry.sceneGuid = guid));
                        root.Children[index].Children["music"].Draw(new GUIContent("Music"));
                    }, "Add a scene to assign its music.",
                        (from, to) => settings.Change("Reorder scene music", () => { var entry = settings.data.sceneMusic[from]; settings.data.sceneMusic.RemoveAt(from); settings.data.sceneMusic.Insert(to, entry); }),
                        index => settings.Change("Remove scene music", () => settings.data.sceneMusic.RemoveAt(index)));
                    if (GUILayout.Button("Check MusicOverride")) Run(() => warnings = Audit(settings.data));
                } else EditorGUILayout.LabelField("Create Audio setup to edit mappings.", EditorStyles.wordWrappedLabel);
            }

        }

        private static void Install(string version) { PackageJobs.Change("Installing Scene", new[] { Package + "@" + version }, null); }

        private static void Run(Action action) {
            try { action(); error = null; } catch (ExitGUIException) { throw; } catch (Exception exception) { error = exception.Message; }
            RepaintUtility.Request();
        }
    }

    [CustomEditor(typeof(MusicOverride), true), CanEditMultipleObjects]
    internal sealed class AudioMusicOverrideInspector : UnityEditor.Editor {
        public override void OnInspectorGUI() {
            if (AudioSceneModule.Available) {
                try {
                    var settings = AudioProjectSettings.Find();
                    if (settings && targets.OfType<MusicOverride>().Any(owner => AudioSceneModule.HasConflict(settings.data, owner))) {
                        EditorGUILayout.HelpBox("This scene also has a music table row. MusicOverride takes precedence for its lifetime.", MessageType.Warning);
                        if (GUILayout.Button("Open Audio settings")) SettingsService.OpenProjectSettings(AudioSettingsProvider.Page);
                    }
                } catch (Exception error) { EditorGUILayout.HelpBox(error.Message, MessageType.Error); }
            }
            DrawDefaultInspector();
        }
    }
}