using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Core.Editor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
namespace RiseOn.Audio.Editor {
    [InitializeOnLoad]
    internal static class AudioSettingsProvider {
        internal const string Page = "Project/RiseOn/Audio";
        private static readonly SettingsTree tree = new();
        private static readonly SectionRows sfxRows = new(), musicRows = new();
        private static AudioCompiler.RenamePreview preview;
        private static string error;
        private static readonly AudioPreviewOwner previewOwner = new();
        private static bool drawn, reloading;
        private static AudioConfiguration entryData;
        static AudioSettingsProvider() { AssemblyReloadEvents.beforeAssemblyReload += () => { reloading = true; Dispose(); }; EditorApplication.quitting += Dispose; }
        private static string[] audit = Array.Empty<string>();
        [SettingsProvider] private static SettingsProvider Create() { return new(Page, SettingsScope.Project) { guiHandler = _ => Draw(), deactivateHandler = Deactivate, keywords = new[] { "audio", "sound", "music", "volume", "mixer", "SFX", "pool" } }; }
        private static void DrawBootstrap() {
            using (var section = Section.Foldout("Audio.Boot", "Bootstrap", "Configure startup order, progress and recovery in Bootstrap.", open: false)) {
                if (section.Open) {
                    EditorGUILayout.HelpBox("Audio has no step dependencies. Enable AudioSdk.Boot before callers and MusicOverride; supply a volume snapshot first when automatic saving is off. Creating settings does not enable a boot step.", MessageType.Info);
                    if (GUILayout.Button("Open Bootstrap")) RiseOn.Bootstrap.Editor.BootSettingsNavigation.Open(AudioSdk.Boot);
                }
            }
        }

        [MenuItem("RiseOn/Audio", priority = 1000)] private static void Open() { SettingsService.OpenProjectSettings(Page); }
        private static void Deactivate() {
            try {
                var settings = AudioProjectSettings.Find();
                if (drawn && !reloading && !Application.isPlaying && settings) Leave(settings, () => EditorUtility.DisplayDialog("Unapplied Audio settings", "Apply settings and regenerate typed keys, or discard unapplied settings. Applying does not refactor scripts; discarding does not undo a source refactor.", "Apply settings and keys", "Discard unapplied settings"));
            } catch (Exception exception) { Debug.LogException(exception); }
            finally { drawn = false; entryData = null; preview = null; Dispose(); }
        }
        internal static bool Pending(AudioProjectSettings settings) { return AudioCompiler.Hash(settings.data) != settings.outputHash; }
        internal static void Leave(AudioProjectSettings settings, Func<bool> apply) {
            if (!Pending(settings)) return;
            if (apply()) AudioCompiler.Apply(settings);
            else if (settings.applied != null && !string.IsNullOrEmpty(settings.outputHash)) AudioCompiler.Revert(settings);
            else settings.Change("Discard unapplied Audio settings", () => settings.data = JsonUtility.FromJson<AudioConfiguration>(JsonUtility.ToJson(entryData ?? new AudioConfiguration())));
        }
        internal static void Dispose() { tree.Dispose(); previewOwner.Stop(); }
        private static void Run(Action action) { try { action(); error = null; } catch (ExitGUIException) { throw; } catch (Exception exception) { error = exception.Message; } RepaintUtility.Request(); }
        internal static void Draw() {
            using var previewScope = previewOwner.Bind();
            using var page = SettingsPage.Begin();
            AudioProjectSettings settings;
            try { settings = AudioProjectSettings.Find(); } catch (Exception exception) { EditorGUILayout.HelpBox(exception.Message, MessageType.Error); return; }
            if (error != null) { EditorGUILayout.HelpBox(error, MessageType.Error); if (GUILayout.Button("Show Audio authoring")) EditorGUIUtility.PingObject(settings); }
            AudioSceneModule.DrawIssues();
            AudioDebugModule.DrawIssues();
            if (!settings) {
                EditorGUILayout.HelpBox("Create settings and copy the mixer template to Assets/RiseOn/Audio. This does not add or enable a boot step.", MessageType.Info);
                if (GUILayout.Button("Create audio setup")) Run(() => AudioProjectSettings.Create());
                AudioSceneModule.Draw(null, null); DrawBootstrap(); return;
            }
            foreach (string issue in AudioValidator.ConfigurationIssues(settings.data)) {
                EditorGUILayout.HelpBox(issue, MessageType.Error);
                AudioResource resource = settings.data.sfx.FirstOrDefault(entry => entry != null && issue.StartsWith("SFX " + entry.key + ":", StringComparison.Ordinal))?.sound.Resource
                    ?? settings.data.music.FirstOrDefault(entry => entry != null && issue.StartsWith("Music " + entry.key + ":", StringComparison.Ordinal))?.sound.Resource;
                bool mixerIssue = issue.Contains("Mixer") || issue.Contains("mixer") || issue.Contains("User");
                if (GUILayout.Button(resource ? "Open audio resource" : mixerIssue ? "Open game mixer" : "Show Audio authoring")) {
                    if (resource) AssetDatabase.OpenAsset(resource);
                    else if (mixerIssue && settings.data.mixer) AssetDatabase.OpenAsset(settings.data.mixer);
                    else EditorGUIUtility.PingObject(settings);
                }
            }
            if (!drawn) { entryData = JsonUtility.FromJson<AudioConfiguration>(JsonUtility.ToJson(settings.data)); drawn = true; }
            bool applied = !Pending(settings);
            EditorGUILayout.HelpBox(Application.isPlaying ? "Runtime preview uses AudioSdk, the live pool, mute and music stack. Authoring edits take effect after Apply outside Play mode." : applied ? "Authoring matches the last Apply. Play and build also require compiled keys and valid dependencies." : "Unapplied authoring. Preview renames before regenerating typed keys.", applied ? MessageType.Info : MessageType.Warning);
            if (settings.unresolvedRenames.Length > 0) EditorGUILayout.HelpBox("Last Apply had unrefactored callers:\n" + string.Join("\n", settings.unresolvedRenames) + "\nPrevious identities:\n" + string.Join("\n", settings.previousKeyIdentities), MessageType.Warning);
            using (new EditorGUI.DisabledScope(Application.isPlaying)) {
                if (GUILayout.Button("Apply settings and keys")) Run(() => AudioCompiler.Apply(settings));
                if (GUILayout.Button("Preview renames")) Run(() => preview = AudioCompiler.Preview(settings));
                if (preview != null) {
                    EditorGUILayout.LabelField("Reviewed files: " + preview.Paths.Count(), EditorStyles.wordWrappedLabel);
                    foreach (string path in preview.Paths) EditorGUILayout.LabelField(path, EditorStyles.wordWrappedLabel);
                    if (GUILayout.Button("Refactor usages and apply settings")) Run(() => { AudioCompiler.Refactor(settings, preview); preview = null; });
                }
                using (new EditorGUI.DisabledScope(settings.applied == null || string.IsNullOrEmpty(settings.outputHash))) {
                    if (GUILayout.Button("Revert unapplied settings")) Run(() => {
                        if (EditorUtility.DisplayDialog("Revert unapplied Audio settings", "Restore the last applied settings. This does not undo refactored scripts or change the generated keys.", "Revert unapplied settings", "Cancel")) { AudioCompiler.Revert(settings); preview = null; }
                    });
                }
            }
            var root = tree.Begin(settings).Children["data"];
            try {
                DrawCatalog(settings, root, false); DrawCatalog(settings, root, true);
                using (var section = Section.Foldout("Audio.Playback", "Playback", "Pool defaults come from existing RiseOn games; 6/12 is a preset, not a mobile benchmark.", open: true, onFold: (expanded, recursive) => Fold(root.Children["defaults"], expanded, recursive))) {
                    if (section.Open) {
                        root.Children["mixer"].Draw(new GUIContent("Mixer"));
                        root.Children["preallocated"].Draw(new GUIContent("Preallocated")); root.Children["maximum"].Draw(new GUIContent("Maximum"));
                        root.Children["overflow"].Draw(new GUIContent("Overflow"));
                        root.Children["defaults"].Draw(new GUIContent("SFX defaults"));
                        root.Children["musicFade"].Draw(new GUIContent("Music fade", "Crossfade duration in unscaled seconds."));
                        var choices = new List<(string, string)> { ("None", "") }; choices.AddRange(settings.data.music.Select(entry => (entry.key, entry.guid)));
                        ChoiceFieldUtility.Value(new GUIContent("Default music"), choices, settings.data.defaultMusic.Guid ?? "", id => settings.Change("Set default music", () => settings.data.defaultMusic = string.IsNullOrEmpty(id) ? default : new MusicKey(id)));
                        root.Children["saveVolume"].Draw(new GUIContent("Save volume", "Save volume to PlayerPrefs at the end of edits. Disable when the game supplies its own initial snapshot and persistence."));
                    }
                }
                AudioSceneModule.Draw(settings, root.Children["sceneMusic"]);
                using (var section = Section.Foldout("Audio.Setup", "Setup and code", open: false)) {
                    if (section.Open) {
                        root.Children["codeNamespace"].Draw(new GUIContent("Namespace"));
                        EditorGUILayout.HelpBox("Audio has no step dependencies. Enable its generated step before callers and MusicOverride; supply a volume snapshot first when automatic saving is off.", MessageType.Info);

                    }
                }
            } finally { tree.End(); }
            using (var section = Section.Foldout("Audio.Inspection", "Preview and audit", open: false)) {
                if (section.Open) {
                    AudioDebugModule.Draw();
                    if (AudioPreview.LastStatus != null) EditorGUILayout.LabelField(AudioPreview.LastStatus, EditorStyles.wordWrappedLabel);
                    if (GUILayout.Button("Stop this window's preview")) AudioPreview.Stop(GUIHelper.CurrentWindow);
                    if (AudioSdk.IsReady) {
                        EditorGUILayout.LabelField(AudioSdk.manager.Inspect(), EditorStyles.wordWrappedLabel);
                        foreach (AudioGroup group in Enum.GetValues(typeof(AudioGroup))) {
                            float value = AudioSdk.GetVolume(group); float next = EditorGUILayout.Slider(group.ToString(), value, 0, 1);
                            if (next != value) AudioSdk.SetVolume(group, next);
                        }
                        if (Event.current.rawType is EventType.MouseUp or EventType.KeyUp) AudioSdk.SaveSettings();
                    }
                    EditorGUILayout.HelpBox("Audit reads selected asset folders/files and dependencies. It lists direct AudioSources for manual ownership review and validates serialized Sfx/Music. It does not change assets or infer dynamic callers.", MessageType.Info);
                    if (GUILayout.Button("Audit selected assets")) Run(() => {
                        var roots = Selection.objects.Select(AssetDatabase.GetAssetPath).Where(path => !string.IsNullOrEmpty(path)).ToArray();
                        if (roots.Length is 0) throw new InvalidOperationException("Select asset files or folders to define the audit scope.");
                        var paths = roots.SelectMany(path => AssetDatabase.IsValidFolder(path) ? AssetDatabase.FindAssets("", new[] { path }).Select(AssetDatabase.GUIDToAssetPath) : new[] { path });
                        audit = AudioValidator.Scan(AssetDatabase.GetDependencies(paths.ToArray(), true), true).ToArray();
                    });
                    foreach (string finding in audit) EditorGUILayout.LabelField(finding, EditorStyles.wordWrappedLabel);
                }
            }
            DrawBootstrap();
        }

        internal static void DrawCatalog(AudioProjectSettings settings, InspectorProperty root, bool music) {
            int count = music ? settings.data.music.Count : settings.data.sfx.Count;
            var catalog = music ? "Audio.Music" : "Audio.Sfx";
            string FoldKey(int index) => catalog + "." + (music ? settings.data.music[index].guid : settings.data.sfx[index].guid);
            using var section = Section.Foldout(catalog, music ? "Music" : "SFX", "Shared sounds only. Level-specific Sfx/Music fields do not need catalog registration.", open: true, buttons: 1, padded: false, onFold: (expanded, recursive) => {
                if (!recursive) return;
                for (int i = 0; i < count; i++) SessionState.SetBool(FoldKey(i), expanded);
                Fold(root.Children[music ? "music" : "sfx"], expanded, true);
            }, showArrow: count > 0);
            if (section.Button(0, SdfIconType.Plus, music ? "Add music" : "Add SFX")) {
                settings.Change("Add audio entry", () => Add(settings, music, null, count));
                SessionState.SetBool(catalog, true);
                SessionState.SetBool(FoldKey(count), true);
                GUIUtility.ExitGUI();
            }
            if (!section.Open) return;
            var rows = music ? musicRows : sfxRows;
            rows.Draw(count, index => {
                var entry = root.Children[music ? "music" : "sfx"].Children[index];
                var key = entry.Children["key"].ValueEntry;
                using var item = Section.NamedFoldout(FoldKey(index), key.WeakSmartValue as string, out var renamed,
                    music ? "Music key" : "SFX key", open: false, onFold: (expanded, recursive) => Fold(entry, expanded, recursive));
                if (renamed != null) key.WeakSmartValue = renamed;
                if (item.Open) entry.Children["sound"].Draw(new GUIContent("Sound"));
            }, "Add a shared sound, or drop clips/containers here.",
            (from, to) => settings.Change("Reorder audio entries", () => { if (music) Move(settings.data.music, from, to); else Move(settings.data.sfx, from, to); }),
            index => Run(() => {
                string guid = music ? settings.data.music[index].guid : settings.data.sfx[index].guid;
                var usages = AudioCompiler.Usages(settings, guid, music);
                if (usages.Length > 0) throw new InvalidOperationException("This key still has callers. Remove or reassign these before deleting the entry:\n" + string.Join("\n", usages));
                if (music && settings.data.defaultMusic.Guid == guid) throw new InvalidOperationException("Choose another default music entry before removing this key.");
                if (!EditorUtility.DisplayDialog("Remove audio key", "No compiled code usages were found. The resource asset and level fields are preserved. Serialized/dynamic bindings still require the build/audit checks.", "Remove", "Cancel")) return; settings.Change("Remove audio entry", () => { if (music) settings.data.music.RemoveAt(index); else settings.data.sfx.RemoveAt(index); }); }),
            marksFirstRow: true, takes: asset => asset is AudioResource, drop: (index, assets) => settings.Change("Add dropped sounds", () => { foreach (var asset in assets.OfType<AudioResource>()) Add(settings, music, asset, index++); }));
            static void Move<T>(List<T> list, int from, int to) { var value = list[from]; list.RemoveAt(from); list.Insert(to, value); }
            static void Add(AudioProjectSettings settings, bool music, AudioResource resource, int index) {
                string name = resource ? resource.name : music ? "NewMusic" : "NewSfx";
                name = System.Text.RegularExpressions.Regex.Replace(name, "[^A-Za-z0-9_]", ""); if (!AudioCompiler.Identifier(name)) name = "Sound";
                var names = music ? settings.data.music.Select(entry => entry.key).ToHashSet() : settings.data.sfx.Select(entry => entry.key).ToHashSet(); string key = name; int suffix = 2; while (names.Contains(key)) key = name + suffix++;
                string guid = Guid.NewGuid().ToString("N");
                if (music) settings.data.music.Insert(index, new MusicEntry { guid = guid, key = key, sound = new Music(resource) });
                else settings.data.sfx.Insert(index, new SfxEntry { guid = guid, key = key, sound = new Sfx(resource) });
            }
        }
        internal static void Fold(InspectorProperty property, bool expanded, bool recursive) {
            if (!recursive) return;
            Section.SetExpandedRecursively(property, expanded);
            SetOptions(property, expanded);
            static void SetOptions(InspectorProperty property, bool expanded) {
                if (property.ValueEntry?.TypeOfValue == typeof(Sfx) || property.ValueEntry?.TypeOfValue == typeof(Music)) SessionState.SetBool(property.Path + ".Options", expanded);
                foreach (var child in property.Children) SetOptions(child, expanded);
            }
        }

    }
    [CustomEditor(typeof(AudioProjectSettings))]
    internal sealed class AudioAuthoringInspector : UnityEditor.Editor {
        public override void OnInspectorGUI() { if (GUILayout.Button("Open Audio settings")) SettingsService.OpenProjectSettings(AudioSettingsProvider.Page); }
    }
    [CustomEditor(typeof(AudioSettings))]
    internal sealed class AudioRuntimeInspector : UnityEditor.Editor {
        public override void OnInspectorGUI() { EditorGUILayout.HelpBox("Applied runtime data. Edit authoring in Audio settings, then Apply.", MessageType.Info); if (GUILayout.Button("Open Audio settings")) SettingsService.OpenProjectSettings(AudioSettingsProvider.Page); }
    }
}