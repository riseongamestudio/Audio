using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace RiseOn.Audio.Editor {
    // Capture before changing owner field types; apply after those same paths compile as Sfx/Music.
    internal static class AudioKeyMigration {
        private const string Path = "UserSettings/RiseOnAudioKeyMigration.json";
        [Serializable] private sealed class Entry { public string owner, property, guid; public bool music; }
        [Serializable] private sealed class Plan { public string catalog; public List<Entry> entries = new(); }
        [MenuItem("RiseOn/Tools/Audio Key Migration/Preview selected key fields", priority = 2000)]
        private static void PreviewMenu() {
            try { EditorUtility.DisplayDialog("Audio key migration", PreviewSelected(), "OK"); }
            catch (Exception error) { UnityEngine.Debug.LogError(error.Message); }
        }
        [MenuItem("RiseOn/Tools/Audio Key Migration/Apply captured key fields", priority = 2000)]
        private static void ApplyMenu() {
            try { EditorUtility.DisplayDialog("Audio key migration", Apply(), "OK"); }
            catch (Exception error) { UnityEngine.Debug.LogError(error.Message); }
        }
        internal static string PreviewSelected() {
            var settings = AudioProjectSettings.Find() ?? throw new InvalidOperationException("Create and Apply Audio settings first.");
            AudioCompiler.ValidateApplied(settings);
            var plan = new Plan { catalog = settings.outputHash };
            var targets = new HashSet<UnityEngine.Object>();
            foreach (var selected in Selection.objects) {
                if (selected is GameObject root) foreach (var component in root.GetComponentsInChildren<Component>(true)) { if (component) targets.Add(component); }
                else if (selected is Component component) targets.Add(component);
                else if (selected is ScriptableObject) targets.Add(selected);
                else {
                    string asset = AssetDatabase.GetAssetPath(selected);
                    if (string.IsNullOrEmpty(asset)) continue;
                    foreach (string path in AssetDatabase.IsValidFolder(asset) ? AssetFindUtility.Paths("t:Object").Where(path => path.StartsWith(asset + "/", StringComparison.Ordinal)) : new[] { asset }) {
                        foreach (var value in AssetDatabase.LoadAllAssetsAtPath(path)) {
                            if (value is GameObject gameObject) foreach (var item in gameObject.GetComponentsInChildren<Component>(true)) { if (item) targets.Add(item); }
                            else if (value is ScriptableObject) targets.Add(value);
                        }
                    }
                }
            }
            foreach (var owner in targets) {
                using var serialized = new SerializedObject(owner); var field = serialized.GetIterator();
                while (field.Next(true)) {
                    if (field.type is not ("SfxKey" or "MusicKey")) continue;
                    string guid = field.FindPropertyRelative("guid")?.stringValue; if (string.IsNullOrEmpty(guid)) continue;
                    bool music = field.type is "MusicKey";
                    if (music) _ = settings.applied.Resolve(new MusicKey(guid)); else _ = settings.applied.Resolve(new SfxKey(guid));
                    var id = GlobalObjectId.GetGlobalObjectIdSlow(owner);
                    if (id.assetGUID.ToString() is "00000000000000000000000000000000") throw new InvalidOperationException("Save the selected scene/prefab/asset before migration: " + owner.name);
                    plan.entries.Add(new Entry { owner = id.ToString(), property = field.propertyPath, guid = guid, music = music });
                }
            }
            if (plan.entries.Count is 0) throw new InvalidOperationException("Select saved owners with applied SfxKey/MusicKey fields. Unknown legacy picker schemas require an explicit conversion; no name matching is used.");
            Directory.CreateDirectory("UserSettings"); File.WriteAllText(Path, JsonUtility.ToJson(plan, true));
            return "Captured " + plan.entries.Count + " key fields. Change those owner fields to Sfx/Music at the same serialized paths, let scripts compile, then Apply key migration. Keep selected scenes loaded.\n" + string.Join("\n", plan.entries.Select(entry => entry.owner + ": " + entry.property + " -> " + (entry.music ? "Music " : "Sfx ") + entry.guid));
        }
        internal static string Apply() {
            if (!File.Exists(Path)) throw new InvalidOperationException("Preview key migration before changing field types.");
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Finish compiling owner field changes outside Play mode first.");
            var plan = JsonUtility.FromJson<Plan>(File.ReadAllText(Path));
            var settings = AudioProjectSettings.Find() ?? throw new InvalidOperationException("Audio authoring is missing."); AudioCompiler.ValidateApplied(settings);
            if (plan?.entries == null || plan.catalog != settings.outputHash) throw new InvalidOperationException("Audio catalog changed after migration preview. Restore the reviewed catalog before continuing.");
            var writes = new List<(UnityEngine.Object Owner, SerializedObject Data, SerializedProperty Property, Entry Entry)>();
            try {
                foreach (var entry in plan.entries) {
                    if (!GlobalObjectId.TryParse(entry.owner, out var id)) throw new InvalidOperationException("Invalid migration owner: " + entry.owner);
                    var owner = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id);
                    if (!owner) throw new InvalidOperationException("Migration owner is missing or its scene is not loaded: " + entry.owner);
                    var data = new SerializedObject(owner); var field = data.FindProperty(entry.property);
                    if (field == null || field.type != (entry.music ? "Music" : "Sfx")) { data.Dispose(); throw new InvalidOperationException("Compile " + owner.name + "." + entry.property + " as " + (entry.music ? "Music" : "Sfx") + " before applying."); }
                    if (entry.music) _ = settings.applied.Resolve(new MusicKey(entry.guid)); else _ = settings.applied.Resolve(new SfxKey(entry.guid));
                    writes.Add((owner, data, field, entry));
                }
                Undo.RecordObjects(writes.Select(write => write.Owner).Distinct().ToArray(), "Migrate Audio key fields");
                foreach (var write in writes) {
                    // Several reviewed fields may share one owner; refresh so a later write preserves earlier fields.
                    write.Data.Update();
                    write.Data.FindProperty(write.Entry.property).boxedValue = write.Entry.music ? (object)settings.applied.Resolve(new MusicKey(write.Entry.guid)) : settings.applied.Resolve(new SfxKey(write.Entry.guid));
                    write.Data.ApplyModifiedProperties(); EditorUtility.SetDirty(write.Owner);
                    if (write.Owner is Component component) {
                        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                        if (component.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
                    } else DeferredSave.Request(write.Owner);
                }
                File.Delete(Path); return "Migrated " + writes.Count + " key fields from the applied GUID catalog. Save the changed scenes/prefabs after reviewing the Undo group.";
            } finally { foreach (var write in writes) write.Data.Dispose(); }
        }
    }
}