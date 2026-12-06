using System;
using System.IO;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Audio.Scene.Editor {
    internal static class AudioSceneAuthoring {
        internal const string Path = "Assets/RiseOn/Audio.Scene/Resources/RiseOnAudioSceneSettings.asset";

        internal static AudioSceneSettings Find() {
            var paths = AssetFindUtils.Paths("t:AudioSceneSettings");
            if (paths.Count > 1) throw new InvalidOperationException("Multiple scene music tables: " + string.Join(", ", paths));
            return paths.Count is 0 ? null : AssetDatabase.LoadAssetAtPath<AudioSceneSettings>(paths[0]);
        }

        internal static AudioSceneSettings Create() {
            if (Find()) throw new InvalidOperationException("The scene music table already exists.");
            if (File.Exists(Path)) throw new IOException("Scene music destination already exists: " + Path);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            AssetDatabase.Refresh();
            var asset = ScriptableObject.CreateInstance<AudioSceneSettings>();
            AssetDatabase.CreateAsset(asset, Path);
            Undo.RegisterCreatedObjectUndo(asset, "Create scene music table");
            DeferredSave.Request(asset);
            return asset;
        }

        internal static void Change(AudioSceneSettings settings, string label, Action change) {
            Undo.RecordObject(settings, label);
            change();
            EditorUtility.SetDirty(settings);
            DeferredSave.Request(settings);
        }
    }
}