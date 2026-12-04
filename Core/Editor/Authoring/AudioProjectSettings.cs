using System;
using System.IO;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Audio.Editor {
    internal sealed class AudioProjectSettings : ScriptableObject {
        internal const string Folder = "Assets/RiseOn/Audio";
        internal const string Path = Folder + "/Editor/Audio.asset";
        internal const string RuntimePath = Folder + "/Resources/RiseOnAudioSettings.asset";
        internal const string OutputPath = Folder + "/Generated/AudioKeys.g.cs";
        [SerializeField] internal AudioConfiguration data = new();
        [SerializeField, HideInInspector] internal AudioConfiguration applied;
        [SerializeField, HideInInspector] internal string appliedNamespace;
        [SerializeField, HideInInspector] internal string outputHash;
        [SerializeField, HideInInspector] internal string[] unresolvedRenames = Array.Empty<string>();
        [SerializeField, HideInInspector] internal string[] previousKeyIdentities = Array.Empty<string>();
        internal static AudioProjectSettings Find() {
            var paths = AssetFindUtils.Paths("t:AudioProjectSettings");
            if (paths.Count > 1) throw new InvalidOperationException("Multiple Audio authoring assets: " + string.Join(", ", paths));
            return paths.Count is 0 ? null : AssetDatabase.LoadAssetAtPath<AudioProjectSettings>(paths[0]);
        }
        internal static AudioProjectSettings Create() {
            if (Find()) throw new InvalidOperationException("Audio setup already exists.");
            const string template = "Packages/com.riseon.audio/Editor/Templates/Audio.mixer";
            if (!File.Exists(template)) throw new FileNotFoundException("The packaged mixer template is missing.", template);
            if (Directory.Exists(Folder)) throw new IOException("Audio setup destination already exists. Move existing files or assign your existing mixer explicitly.");
            Directory.CreateDirectory(Folder + "/Editor"); Directory.CreateDirectory(Folder + "/Resources"); Directory.CreateDirectory(Folder + "/Generated"); AssetDatabase.Refresh();
            if (!AssetDatabase.CopyAsset(template, Folder + "/Audio.mixer")) throw new IOException("Could not copy the Audio mixer template.");
            var asset = CreateInstance<AudioProjectSettings>(); asset.data.mixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(Folder + "/Audio.mixer");
            asset.data.boot.Enabled = false;
            AssetDatabase.CreateAsset(asset, Path); Undo.RegisterCreatedObjectUndo(asset, "Create Audio setup"); DeferredSave.Request(asset); return asset;
        }
        internal void Change(string action, Action change) { Undo.RecordObject(this, action); change(); EditorUtility.SetDirty(this); DeferredSave.Request(this); }
    }
}