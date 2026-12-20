using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RiseOn.Audio.Generation;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Audio.Editor {
    /// <summary>
    /// Typed, headless entry points for the same Audio authoring transaction used by
    /// Project Settings. Preview is read-only and Apply always rechecks its output
    /// allowlist before invoking the official compiler.
    /// </summary>
    internal sealed class AudioSetupAction : ICoreAction {
        internal const string SettingsCreate = "audio.settings.create";
        internal const string SettingsValidate = "audio.settings.validate";
        internal const string CatalogPreview = "audio.catalog.preview";
        internal const string CatalogApply = "audio.catalog.apply";
        internal const string SettingsPath = AudioProjectSettings.Path;

        readonly IAudioSetupBackend backend;
        public ActionDescriptor Descriptor { get; }

        internal AudioSetupAction(string id) : this(id, new AudioSetupBackend()) { }
        internal AudioSetupAction(string id, IAudioSetupBackend backend) {
            if (id is not (SettingsCreate or SettingsValidate or CatalogPreview or CatalogApply))
                throw new ArgumentException("Unknown Audio setup action.", nameof(id));
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
            Descriptor = new ActionDescriptor {
                id = id,
                kind = id is SettingsValidate or CatalogPreview ? ActionKind.Edit : ActionKind.Mutation,
                headless = true,
                requiresRequestId = id is SettingsCreate or CatalogApply,
                requiresRecompile = id == CatalogApply,
                description = id switch {
                    SettingsCreate => "Create Audio authoring settings and the packaged mixer template",
                    SettingsValidate => "Validate Audio settings, resources and generated catalog without writing",
                    CatalogPreview => "Preview Audio generated settings and typed catalog outputs",
                    _ => "Apply Audio settings and regenerate the typed catalog"
                },
                sideEffects = id switch {
                    SettingsCreate => "Creates the project-owned Audio authoring asset and mixer template; never replaces an existing folder",
                    SettingsValidate or CatalogPreview => "None",
                    _ => "Writes only Audio runtime settings and generated AudioKeys.g.cs after the reviewed preview; key caller refactors remain an explicit production step"
                },
                undo = id is SettingsCreate or CatalogApply
            };
        }

        internal static string AuthoringRevision() => AudioSetupBackend.AuthoringRevision();

        public ActionPlan Preview(string inputJson) {
            ActionInput.Parse<EmptyActionInput>(inputJson);
            var plan = new ActionPlan { actionId = Descriptor.id, inputJson = inputJson ?? "{}", revision = Revision.Current() };
            try {
                plan.changes = backend.Preview(Descriptor.id);
                plan.requiresRecompile = Descriptor.requiresRecompile && plan.changes.Any(change => IsGeneratedSource(change.path));
                plan.preparationJson = Preparation(plan.changes);
            } catch (InvalidOperationException error) {
                // A diagnostic action can still be discovered when authoring is absent or
                // invalid. The message is returned as a warning; Apply returns a typed error.
                plan.warnings = new[] { error.Message };
                plan.changes = new List<FileChange>();
                plan.preparationJson = Preparation(plan.changes);
            }
            return plan;
        }

        public ActionResult Apply(ActionPlan plan, string expectedRevision) {
            if (plan == null || string.IsNullOrEmpty(expectedRevision) || plan.actionId != Descriptor.id ||
                plan.revision != expectedRevision || expectedRevision != Revision.Current()) return Error("stalePlan", "Audio authoring changed after preview. Preview again.");
            try { ActionInput.Parse<EmptyActionInput>(plan.inputJson); }
            catch (ArgumentException error) { return Error("invalidInput", error.Message); }

            if (Descriptor.id == SettingsValidate) {
                try { backend.Validate(); return new ActionResult { status = "validated" }; }
                catch (InvalidOperationException error) { return Error("needsInput", error.Message); }
            }
            if (Descriptor.id == CatalogPreview) {
                try { var changes = backend.Preview(Descriptor.id); return new ActionResult { status = "previewed", changes = changes }; }
                catch (InvalidOperationException error) { return Error("needsInput", error.Message); }
            }
            try {
                var changes = backend.Preview(Descriptor.id);
                if (plan.preparationJson != Preparation(changes) || !SameChanges(plan.changes, changes))
                    return Error("stalePlan", "Audio outputs changed after preview. Preview again.");
                if (changes.Count == 0) return new ActionResult { status = "noOp" };
                if (backend.Playing) return Error("unsupportedMode", "Apply Audio settings outside Play mode.");
                IssueService.RequireMutation();
                if (Descriptor.id == SettingsCreate) backend.Create();
                else backend.Apply();
                foreach (var change in changes) change.afterHash = File.Exists(change.path) ? Hash(change.path) : "";
                return new ActionResult {
                    status = "applied", changed = true, changes = changes,
                    requiresRecompile = Descriptor.requiresRecompile && changes.Any(change => IsGeneratedSource(change.path)), undo = Descriptor.undo
                };
            } catch (InvalidOperationException error) { return Error("needsInput", error.Message); }
            catch (IOException) { return Error("writeFailed", "Audio setup files could not be written. Check file access and preview again."); }
            catch (UnauthorizedAccessException) { return Error("writeFailed", "Audio setup files are not writable. Check file access and preview again."); }
        }

        static bool IsGeneratedSource(string path) => string.Equals(path, AudioProjectSettings.OutputPath, StringComparison.OrdinalIgnoreCase);
        string Preparation(IEnumerable<FileChange> changes) => HashText(Descriptor.id + "\n" + backend.Revision + "\n" + string.Join("\n", changes.Select(change => change.path + ":" + change.beforeHash + ":" + change.afterHash + ":" + change.operation)));
        static bool SameChanges(IReadOnlyList<FileChange> first, IReadOnlyList<FileChange> second) => first != null && second != null && first.Count == second.Count && first.Zip(second, (a, b) => a != null && b != null && a.path == b.path && a.beforeHash == b.beforeHash && a.afterHash == b.afterHash && a.operation == b.operation).All(equal => equal);
        static ActionResult Error(string code, string message) => new() { status = code, errorCode = code, message = message };
        internal static string Hash(string path) {
            if (!File.Exists(path)) return "";
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
        static string HashText(string value) {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }
    }

    internal interface IAudioSetupBackend {
        string Revision { get; }
        bool Playing { get; }
        List<FileChange> Preview(string id);
        void Create();
        void Validate();
        void Apply();
    }

    internal sealed class AudioSetupBackend : IAudioSetupBackend {
        internal const string MixerPath = AudioProjectSettings.Folder + "/Audio.mixer";
        public string Revision => RiseOn.Core.Editor.Revision.Current();
        public bool Playing => EditorApplication.isPlayingOrWillChangePlaymode;
        internal static string AuthoringRevision() {
            var settings = AudioProjectSettings.Find();
            return (settings ? AssetDatabase.GetAssetPath(settings) : "missing") + "\n" +
                (settings ? EditorJsonUtility.ToJson(settings) : "") + "\n" +
                (File.Exists(AudioProjectSettings.OutputPath) ? AudioSetupAction.Hash(AudioProjectSettings.OutputPath) : "missing") + "\n" +
                (File.Exists(AudioProjectSettings.RuntimePath) ? AudioSetupAction.Hash(AudioProjectSettings.RuntimePath) : "missing") + "\n" +
                EditorApplication.isPlayingOrWillChangePlaymode;
        }

        public List<FileChange> Preview(string id) => id switch {
            AudioSetupAction.SettingsCreate => PreviewCreate(),
            AudioSetupAction.SettingsValidate => new List<FileChange>(),
            AudioSetupAction.CatalogPreview or AudioSetupAction.CatalogApply => PreviewCatalog(),
            _ => throw new ArgumentException("Unknown Audio setup action.", nameof(id))
        };

        public void Create() => AssetDatabase.SaveAssetIfDirty(AudioProjectSettings.Create());
        public void Validate() {
            var settings = RequireSettings();
            AudioCompiler.Validate(settings.data);
            AudioCompiler.ValidateApplied(settings);
        }
        public void Apply() {
            var settings = RequireSettings();
            CheckCatalog(settings);
            AudioCompiler.Apply(settings, true);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        // CodeRename may show progress UI. Reject refactors before any caller analysis.
        internal static void CheckIdentities(AudioProjectSettings settings) {
            if (string.IsNullOrEmpty(settings.outputHash)) return;
            var old = settings.applied;
            if (old == null || old.sfx == null || old.music == null ||
                settings.appliedNamespace != settings.data.codeNamespace ||
                old.sfx.Select(entry => (entry.guid, entry.key)).Except(settings.data.sfx.Select(entry => (entry.guid, entry.key))).Any() ||
                old.music.Select(entry => (entry.guid, entry.key)).Except(settings.data.music.Select(entry => (entry.guid, entry.key))).Any())
                throw new InvalidOperationException("Use the Audio refactor workflow for renamed or removed keys and namespace changes.");
        }

        static void CheckCatalog(AudioProjectSettings settings) {
            AudioCompiler.Validate(settings.data);
            CheckIdentities(settings);
            if (Directory.Exists(AudioProjectSettings.RuntimePath) || File.Exists(AudioProjectSettings.RuntimePath) &&
                !AssetDatabase.LoadAssetAtPath<AudioSettings>(AudioProjectSettings.RuntimePath))
                throw new InvalidOperationException("The Audio runtime path is occupied by another asset.");
            var path = AudioProjectSettings.OutputPath;
            if (Directory.Exists(path)) throw new InvalidOperationException("The Audio generated source path is occupied by a directory.");
            if (!File.Exists(path)) return;
            var contents = File.ReadAllText(path).Replace("\r\n", "\n");
            if (!string.IsNullOrEmpty(settings.outputHash) && contents == Source(settings.applied, settings.outputHash)) return;
            if (contents != Source(settings.data, AudioCompiler.Hash(settings.data)))
                throw new InvalidOperationException("The Audio generated source has unexpected content. Review it before applying.");
        }

        static string Source(AudioConfiguration data, string fingerprint) =>
            AudioCode.Build(data.codeNamespace, fingerprint, data.sfx.Select(entry => (entry.guid, entry.key)),
                data.music.Select(entry => (entry.guid, entry.key)));

        List<FileChange> PreviewCreate() {
            if (AudioProjectSettings.Find()) return new List<FileChange>();
            if (Directory.Exists(AudioProjectSettings.Folder) || File.Exists(AudioProjectSettings.Folder) || File.Exists(AudioProjectSettings.Folder + ".meta"))
                throw new InvalidOperationException("Audio setup destination already exists. Move existing files or assign an existing mixer explicitly.");
            var template = AudioProjectSettings.MixerTemplateFile();
            var changes = new List<FileChange> {
                Change(MixerPath, File.ReadAllBytes(template), "create"),
                new FileChange(AudioProjectSettings.Path, "", null, "create")
            };
            AddMetadata(changes, new[] { MixerPath, AudioProjectSettings.Path,
                AudioProjectSettings.Folder + "/Generated", AudioProjectSettings.Folder + "/Resources" });
            return changes.OrderBy(change => change.path, StringComparer.Ordinal).ToList();
        }

        List<FileChange> PreviewCatalog() {
            var settings = RequireSettings();
            CheckCatalog(settings);
            var fingerprint = AudioCompiler.Hash(settings.data);
            var generated = Source(settings.data, fingerprint);
            var encoding = new UTF8Encoding(true);
            var bytes = encoding.GetPreamble().Concat(Encoding.UTF8.GetBytes(generated.Replace("\r\n", "\n").Replace("\n", "\r\n"))).ToArray();
            var changes = new List<FileChange>();
            if (!FileMatches(AudioProjectSettings.OutputPath, bytes)) changes.Add(Change(AudioProjectSettings.OutputPath, bytes, "write"));
            var runtime = AssetDatabase.LoadAssetAtPath<AudioSettings>(AudioProjectSettings.RuntimePath);
            var runtimeCurrent = runtime && runtime.fingerprint == fingerprint && AudioCompiler.Hash(runtime.data) == fingerprint;
            if (!runtimeCurrent) changes.Add(new FileChange(AudioProjectSettings.RuntimePath, ExistingHash(AudioProjectSettings.RuntimePath), null, "write"));
            var authoringCurrent = settings.outputHash == fingerprint && settings.appliedNamespace == settings.data.codeNamespace &&
                settings.applied != null && JsonUtility.ToJson(settings.applied) == JsonUtility.ToJson(settings.data);
            var authoringPath = AssetDatabase.GetAssetPath(settings);
            if (!authoringCurrent || EditorUtility.IsDirty(settings)) changes.Add(new FileChange(authoringPath, ExistingHash(authoringPath), null, "update"));
            // A missing .meta alone is not an authoring change. Only include metadata
            // alongside an output that this Apply is actually going to regenerate.
            AddMetadata(changes, changes.Where(change => string.Equals(change.path, AudioProjectSettings.OutputPath, StringComparison.Ordinal) || string.Equals(change.path, AudioProjectSettings.RuntimePath, StringComparison.Ordinal)).Select(change => change.path));
            return changes.OrderBy(change => change.path, StringComparer.Ordinal).ToList();
        }

        static AudioProjectSettings RequireSettings() => AudioProjectSettings.Find() ?? throw new InvalidOperationException("Create Audio setup before validating or applying the Audio catalog.");
        static bool FileMatches(string path, byte[] bytes) => File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(bytes);
        static string ExistingHash(string path) => File.Exists(path) ? AudioSetupAction.Hash(path) : "";
        static FileChange Change(string path, byte[] bytes, string operation) => new(path, ExistingHash(path), Hash(bytes), operation);
        static string Hash(byte[] bytes) {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
        static void AddMetadata(List<FileChange> changes, IEnumerable<string> paths) {
            foreach (var output in paths.ToArray()) {
                var path = output;
                while (path.StartsWith("Assets/", StringComparison.Ordinal)) {
                    var meta = path + ".meta";
                    if (!File.Exists(meta) && !changes.Any(change => change.path == meta)) changes.Add(new FileChange(meta, "", null, "create"));
                    path = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
                }
            }
        }
    }
}