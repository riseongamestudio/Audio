using System;
using System.Linq;
using RiseOn.Scene;
using Sirenix.OdinInspector.Editor;
using RiseOn.Utils.Editor;
using RiseOn.Utils.Editor.SearchWindow;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Audio.Scene.Editor {
    [InitializeOnLoad]
    internal static class AudioSceneSettingsProvider {
        internal const string Page = "Project/RiseOn/Audio/Scene";
        private static readonly SettingsTree tree = new();
        private static readonly RiseOn.Audio.Editor.AudioPreviewOwner preview = new();
        private static readonly SectionRows rows = new();
        private static string error;
        private static string[] warnings = Array.Empty<string>();

        static AudioSceneSettingsProvider() {
            AssemblyReloadEvents.beforeAssemblyReload += Deactivate;
            EditorApplication.quitting += Deactivate;
            EditorApplication.projectChanged += ClearAudit;
            Undo.undoRedoPerformed += ClearAudit;
        }

        private static void Deactivate() { preview.Stop(); tree.Dispose(); }

        private static void ClearAudit() { warnings = Array.Empty<string>(); }

        [SettingsProvider]
        private static SettingsProvider Create() {
            return new(Page, SettingsScope.Project) {
                label = "Scene music", guiHandler = _ => Draw(), deactivateHandler = Deactivate,
                keywords = new[] { "scene", "music", "background", "SceneId", "MusicOverride" }
            };
        }

        [MenuItem("RiseOn/Audio/Scene settings")]
        private static void Open() { SettingsService.OpenProjectSettings(Page); }

        private static void Run(Action action) {
            try { action(); error = null; } catch (ExitGUIException) { throw; } catch (Exception exception) { error = exception.Message; }
            RepaintUtils.Request();
        }

        internal static void Fold(InspectorProperty root, bool expanded, bool recursive) {
            if (!recursive) return;
            Section.SetExpandedRecursively(root, expanded);
            SetOptions(root, expanded);
            static void SetOptions(InspectorProperty property, bool expanded) {
                if (property.ValueEntry?.TypeOfValue == typeof(Music)) SessionState.SetBool(property.Path + ".Options", expanded);
                foreach (var child in property.Children) SetOptions(child, expanded);
            }
        }

        internal static void Draw() {
            using var owner = preview.Bind();
            using var page = SettingsPage.Begin();
            AudioSceneSettings settings;
            try { settings = AudioSceneAuthoring.Find(); } catch (Exception exception) { EditorGUILayout.HelpBox(exception.Message, MessageType.Error); return; }
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (!settings) {
                EditorGUILayout.HelpBox("Map scene IDs to background music. Scenes without a row use Audio's default music or None. Create a table to enable this adapter.", MessageType.Info);
                if (GUILayout.Button("Create scene music table")) Run(() => AudioSceneAuthoring.Create());
                return;
            }
            foreach (string issue in AudioSceneValidation.Issues(settings)) {
                EditorGUILayout.HelpBox(issue, MessageType.Error);
                using (new EditorGUILayout.HorizontalScope()) {
                    if (GUILayout.Button("Show table")) EditorGUIUtility.PingObject(settings);
                    if (GUILayout.Button("Build scenes")) EditorWindow.GetWindow<BuildPlayerWindow>();
                }
            }
            foreach (string warning in warnings) {
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
                if (GUILayout.Button("Show scene")) EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(warning.Split(':')[0]));
            }
            EditorGUILayout.HelpBox("Current selects the background below every music override. Additive loads leave it unchanged. Edits take effect on the next Audio boot.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope()) {
                if (GUILayout.Button("Audio settings")) SettingsService.OpenProjectSettings("Project/RiseOn/Audio");
                if (GUILayout.Button("Check MusicOverride")) Run(() => warnings = AudioSceneValidation.Audit(settings));
            }
            var root = tree.Begin(settings).Children["entries"];
            try {
                using var section = Section.Foldout("Audio.Scene.Music", "Scene music", "Each SceneId may appear once. Music needs a resource; use Audio's default for unlisted scenes.", open: true, buttons: 1, padded: false,
                    onFold: (expanded, recursive) => Fold(root, expanded, recursive));
                var used = settings.entries.Where(entry => entry != null).Select(entry => entry.scene).ToHashSet();
                var choices = AudioSceneValidation.BuildScenes.Where(scene => scene.enabled)
                    .Select(scene => new SearchChoice<SceneId>(System.IO.Path.GetFileNameWithoutExtension(scene.path), new SceneId(AssetDatabase.AssetPathToGUID(scene.path))))
                    .Where(choice => !used.Contains(choice.Value)).ToList();
                SectionRows.AddButton(section, 0, "scene", choices, scene => AudioSceneAuthoring.Change(settings, "Add scene music", () => settings.entries.Add(new SceneMusicEntry { scene = scene })));
                if (!section.Open) return;
                rows.Draw(settings.entries.Count, index => {
                    root.Children[index].Children["scene"].Draw(new GUIContent("Scene"));
                    root.Children[index].Children["music"].Draw(new GUIContent("Music"));
                }, "Add a scene to assign its music.",
                    (from, to) => AudioSceneAuthoring.Change(settings, "Reorder scene music", () => { var entry = settings.entries[from]; settings.entries.RemoveAt(from); settings.entries.Insert(to, entry); }),
                    index => AudioSceneAuthoring.Change(settings, "Remove scene music", () => settings.entries.RemoveAt(index)));
            } finally { tree.End(); }
        }
    }

    [CustomEditor(typeof(AudioSceneSettings))]
    internal sealed class AudioSceneSettingsInspector : UnityEditor.Editor {
        public override void OnInspectorGUI() {
            if (GUILayout.Button("Open scene music settings")) SettingsService.OpenProjectSettings(AudioSceneSettingsProvider.Page);
        }
    }
}