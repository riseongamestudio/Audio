using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using RiseOn.Utils.Editor;
namespace RiseOn.Audio.Editor {
    // CodeRename binds symbols; this combines its frozen edits when both key types share a file.
    // Utils 5.1.1 exposes Paths but no multi-type plan API. This Editor-only reader fails on schema drift.
    internal sealed class AudioRenamePlan {
        private sealed class FileEdit { internal byte[] before; internal string text; internal readonly List<(int Start, int Length, string After)> edits = new(); }
        private readonly Dictionary<string, FileEdit> files = new(StringComparer.OrdinalIgnoreCase);
        internal IEnumerable<string> Paths => files.Keys.OrderBy(path => path, StringComparer.Ordinal);
        internal void Add(CodeRename.Plan plan) {
            if (plan == null) return;
            var field = typeof(CodeRename.Plan).GetField("changes", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new NotSupportedException("Unsupported CodeRename plan schema. Audio requires Utils 5.1.1.");
            if (field.GetValue(plan) is not IEnumerable changes) throw new NotSupportedException("Unsupported CodeRename change list.");
            foreach (var change in changes) {
                string path = Read(change, "Path"); byte[] before = Convert.FromBase64String(Read(change, "Before")); byte[] after = Convert.FromBase64String(Read(change, "After"));
                var encoding = new UTF8Encoding(false, true); string original = encoding.GetString(before), modified = encoding.GetString(after);
                if (!files.TryGetValue(path, out var file)) files.Add(path, file = new FileEdit { before = before, text = original });
                if (!file.before.SequenceEqual(before)) throw new InvalidOperationException("Rename previews disagree about their source: " + path);
                var left = Tokens(original).ToArray(); var right = Tokens(modified).ToArray();
                if (left.Length != right.Length) throw new NotSupportedException("CodeRename changed token structure; preview each change separately before continuing: " + path);
                var edits = new List<(int Start, int Length, string After)>();
                for (var i = 0; i < left.Length; i++) {
                    string a = original.Substring(left[i].Start, left[i].Length), b = modified.Substring(right[i].Start, right[i].Length);
                    if (a == b) continue;
                    if (!left[i].Identifier || !right[i].Identifier) throw new NotSupportedException("CodeRename changed nonidentifier text: " + path);
                    edits.Add((left[i].Start, left[i].Length, b));
                }
                // Exact reconstruction proves the edit list represents the reviewed symbol-bound plan.
                if (!Encoding.UTF8.GetBytes(Apply(original, edits)).SequenceEqual(after)) throw new InvalidOperationException("Could not reconstruct the reviewed rename bytes: " + path);
                foreach (var edit in edits) {
                    var conflicts = file.edits.Where(other => other.Start < edit.Start + edit.Length && edit.Start < other.Start + other.Length).ToArray();
                    if (conflicts.Any(other => other != edit)) throw new InvalidOperationException("Conflicting key renames in " + path);
                    if (conflicts.Length is 0) file.edits.Add(edit);
                }
            }
            static string Read(object change, string name) { return change.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(change) as string ?? throw new NotSupportedException("Unsupported CodeRename change: " + name); }
            static IEnumerable<(int Start, int Length, bool Identifier)> Tokens(string text) {
                int i = 0;
                while (i < text.Length) {
                    int start = i; bool identifier = char.IsLetterOrDigit(text[i]) || text[i] is '_';
                    while (++i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '_') == identifier) { }
                    yield return (start, i - start, identifier);
                }
            }
        }
        internal void Write() {
            foreach (var pair in files) if (!File.Exists(pair.Key) || !File.ReadAllBytes(pair.Key).SequenceEqual(pair.Value.before)) throw new InvalidOperationException("CodeRename preview is stale: " + pair.Key + ". Preview again.");
            var outputs = files.ToDictionary(pair => pair.Key, pair => Encoding.UTF8.GetBytes(Apply(pair.Value.text, pair.Value.edits)), StringComparer.OrdinalIgnoreCase);
            foreach (var pair in outputs) File.WriteAllBytes(pair.Key, pair.Value);
        }
        private static string Apply(string before, IEnumerable<(int Start, int Length, string After)> edits) {
            var result = new StringBuilder(before); foreach (var edit in edits.OrderByDescending(edit => edit.Start)) result.Remove(edit.Start, edit.Length).Insert(edit.Start, edit.After); return result.ToString();
        }
    }
}