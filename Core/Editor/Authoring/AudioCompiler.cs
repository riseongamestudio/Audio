using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using RiseOn.Audio.Generation;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
namespace RiseOn.Audio.Editor {
    internal static class AudioCompiler {
        internal sealed class RenamePreview {
            internal string hash;
            internal readonly AudioRenamePlan changes = new();
            internal IEnumerable<string> Paths => changes.Paths;
        }
        private static readonly HashSet<string> keywords = new(("abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while").Split(' '));
        internal static bool Identifier(string value) { return !string.IsNullOrEmpty(value) && Regex.IsMatch(value, "^[A-Za-z_][A-Za-z0-9_]*$") && !keywords.Contains(value); }
        internal static string Hash(AudioConfiguration data) {
            string json = Regex.Replace(JsonUtility.ToJson(data), @"\{""instanceID"":(-?\d+)\}", match => {
                // Unity 6.7 serializes object references with a 64-bit EntityId while retaining the
                // historical instanceID field name. Preserve the raw bits when the token is negative.
                var token = match.Groups[1].Value;
                var culture = System.Globalization.CultureInfo.InvariantCulture;
                ulong id = token[0] == '-' ? unchecked((ulong)long.Parse(token, culture)) : ulong.Parse(token, culture);
                if (id == 0) return "null";
                var asset = EditorUtility.EntityIdToObject(UnityEngine.EntityId.FromULong(id));
                if (!asset || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long local)) throw new InvalidOperationException("Audio configuration must reference saved project assets.");
                return guid + ":" + local.ToString(culture);
            });
            using var hash = SHA256.Create(); return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(json))).Replace("-", "").ToLowerInvariant();
        }
        internal static void Validate(AudioConfiguration data) {
            if (string.IsNullOrWhiteSpace(data.codeNamespace) || !data.codeNamespace.Split('.').All(Identifier)) throw new InvalidOperationException("Choose a valid generated C# namespace.");
            foreach (var names in new[] { data.sfx.Select(entry => entry.key), data.music.Select(entry => entry.key) }) {
                var array = names.ToArray(); if (!array.All(Identifier) || array.Distinct(StringComparer.Ordinal).Count() != array.Length) throw new InvalidOperationException("Catalog keys must be unique C# identifiers in each catalog.");
                if (array.Any(name => name is "SfxKeys" or "MusicKeys" or "CatalogHash")) throw new InvalidOperationException("Catalog keys cannot use generated type/member names.");
            }
            var issues = AudioValidator.ConfigurationIssues(data).ToArray(); if (issues.Length > 0) throw new InvalidOperationException(string.Join("\n", issues));
        }
        private static AudioConfiguration Previous(AudioProjectSettings settings) { return string.IsNullOrEmpty(settings.outputHash) ? null : settings.applied; }
        private static Type OutputType(string ns, string type) { return AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(ns + "." + type)).SingleOrDefault(value => value != null) ?? throw new InvalidOperationException("The last applied " + type + " must compile before Preview/Refactor."); }
        internal static RenamePreview Preview(AudioProjectSettings settings) {
            Validate(settings.data); var old = Previous(settings); var preview = new RenamePreview { hash = Hash(settings.data) }; if (old == null) return preview;
            var sfx = Renames(old.sfx.Select(entry => (entry.guid, entry.key)), settings.data.sfx.Select(entry => (entry.guid, entry.key)));
            var music = Renames(old.music.Select(entry => (entry.guid, entry.key)), settings.data.music.Select(entry => (entry.guid, entry.key)));
            if (sfx.Length > 0) preview.changes.Add(CodeRename.Preview(OutputType(settings.appliedNamespace, "SfxKeys"), sfx));
            if (music.Length > 0) preview.changes.Add(CodeRename.Preview(OutputType(settings.appliedNamespace, "MusicKeys"), music));
            return preview;
            static (string From, string To)[] Renames(IEnumerable<(string Guid, string Key)> old, IEnumerable<(string Guid, string Key)> current) {
                var byId = old.ToDictionary(entry => entry.Guid, entry => entry.Key); return current.Where(entry => byId.TryGetValue(entry.Guid, out var key) && key != entry.Key).Select(entry => (byId[entry.Guid], entry.Key)).ToArray();
            }
        }
        internal static void Refactor(AudioProjectSettings settings, RenamePreview preview) {
            if (preview == null || preview.hash != Hash(settings.data)) throw new InvalidOperationException("Preview renames again after changing Audio settings.");
            preview.changes.Write();
            Apply(settings, true); AssetDatabase.Refresh();
        }
        internal static string[] Usages(AudioProjectSettings settings, string guid, bool music) {
            var old = Previous(settings); if (old == null) return Array.Empty<string>();
            string key = music ? old.music.Find(entry => entry.guid == guid)?.key : old.sfx.Find(entry => entry.guid == guid)?.key;
            if (key == null) return Array.Empty<string>();
            return CodeRename.Preview(OutputType(settings.appliedNamespace, music ? "MusicKeys" : "SfxKeys"), new[] { (key, "__RemovedAudio" + guid) }).Paths.ToArray();
        }
        internal static void Apply(AudioProjectSettings settings, bool refactored = false) {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Apply Audio settings outside Play mode.");
            if (EditorApplication.isCompiling) throw new InvalidOperationException("Wait for compilation before Apply.");
            Validate(settings.data); ValidateRemoved(settings);
            var preview = refactored ? null : Preview(settings);
            var usages = preview?.Paths.ToArray() ?? Array.Empty<string>();
            if (usages.Length > 0 && !EditorUtility.DisplayDialog("Unrefactored audio usages", "Apply will regenerate renamed keys. These callers will need a code refactor:\n" + string.Join("\n", usages), "Apply settings and keys", "Cancel")) return;
            var old = Previous(settings);
            string[] retained = usages.Length is 0 || old == null ? Array.Empty<string>() : old.sfx.Select(entry => "SfxKeys." + entry.key + " = " + entry.guid).Concat(old.music.Select(entry => "MusicKeys." + entry.key + " = " + entry.guid)).ToArray();
            string fingerprint = Hash(settings.data);
            string output = AudioCode.Build(settings.data.codeNamespace, fingerprint, settings.data.sfx.Select(entry => (entry.guid, entry.key)), settings.data.music.Select(entry => (entry.guid, entry.key)));
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(AudioProjectSettings.OutputPath)); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(AudioProjectSettings.RuntimePath));
            var runtime = AssetDatabase.LoadAssetAtPath<AudioSettings>(AudioProjectSettings.RuntimePath);
            if (!runtime) { runtime = ScriptableObject.CreateInstance<AudioSettings>(); AssetDatabase.CreateAsset(runtime, AudioProjectSettings.RuntimePath); Undo.RegisterCreatedObjectUndo(runtime, "Apply Audio settings"); }
            Undo.RecordObject(runtime, "Apply Audio settings"); runtime.data = JsonUtility.FromJson<AudioConfiguration>(JsonUtility.ToJson(settings.data)); runtime.fingerprint = fingerprint; EditorUtility.SetDirty(runtime); AssetDatabase.SaveAssetIfDirty(runtime);
            var bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(output.Replace("\r\n", "\n").Replace("\n", "\r\n"))).ToArray();
            if (!File.Exists(AudioProjectSettings.OutputPath) || !File.ReadAllBytes(AudioProjectSettings.OutputPath).SequenceEqual(bytes)) File.WriteAllBytes(AudioProjectSettings.OutputPath, bytes);
            settings.Change("Apply Audio settings", () => {
                settings.unresolvedRenames = usages; settings.previousKeyIdentities = retained;
                settings.applied = JsonUtility.FromJson<AudioConfiguration>(JsonUtility.ToJson(settings.data)); settings.appliedNamespace = settings.data.codeNamespace; settings.outputHash = fingerprint;
            });
            AssetDatabase.ImportAsset(AudioProjectSettings.OutputPath); CompilationPipeline.RequestScriptCompilation();

            static void ValidateRemoved(AudioProjectSettings settings) {
                var old = Previous(settings); if (old == null) return;
                Check(settings.appliedNamespace, old.sfx.Select(entry => (entry.guid, entry.key)), settings.data.sfx.Select(entry => entry.guid), "SfxKeys");
                Check(settings.appliedNamespace, old.music.Select(entry => (entry.guid, entry.key)), settings.data.music.Select(entry => entry.guid), "MusicKeys");
                static void Check(string ns, IEnumerable<(string Guid, string Key)> before, IEnumerable<string> after, string type) {
                    var remaining = after.ToHashSet(StringComparer.Ordinal);
                    foreach (var entry in before.Where(entry => !remaining.Contains(entry.Guid))) {
                        var plan = CodeRename.Preview(OutputType(ns, type), new[] { (entry.Key, "__RemovedAudio" + entry.Guid) });
                        if (plan.Paths.Count > 0) throw new InvalidOperationException("Deleted key " + entry.Key + " is still used in: " + string.Join(", ", plan.Paths));
                    }
                }
            }
        }
        internal static void Revert(AudioProjectSettings settings) {
            var old = Previous(settings) ?? throw new InvalidOperationException("Apply Audio settings once before Revert."); settings.Change("Revert Audio authoring", () => settings.data = JsonUtility.FromJson<AudioConfiguration>(JsonUtility.ToJson(old)));
        }
        internal static void ValidateApplied(AudioProjectSettings settings) {
            Validate(settings.data); if (EditorApplication.isCompiling) throw new InvalidOperationException("Audio keys are waiting for compilation.");
            string hash = Hash(settings.data); var runtime = AssetDatabase.LoadAssetAtPath<AudioSettings>(AudioProjectSettings.RuntimePath);
            if (!runtime || hash != settings.outputHash || hash != runtime.fingerprint || Hash(runtime.data) != hash) throw new InvalidOperationException("Audio authoring has unapplied changes. Apply before Play/build.");
            string expected = AudioCode.Build(settings.data.codeNamespace, hash, settings.data.sfx.Select(entry => (entry.guid, entry.key)), settings.data.music.Select(entry => (entry.guid, entry.key)));
            if (!File.Exists(AudioProjectSettings.OutputPath) || File.ReadAllText(AudioProjectSettings.OutputPath).Replace("\r\n", "\n") != expected) throw new InvalidOperationException("Generated Audio output is stale. Apply again.");
            foreach (string type in new[] { "SfxKeys", "MusicKeys" }) {
                var compiled = OutputType(settings.data.codeNamespace, type).GetField("CatalogHash", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                if (compiled?.GetRawConstantValue() as string != hash) throw new InvalidOperationException("Audio generated keys must finish compiling before Play/build.");
            }
        }
    }
}