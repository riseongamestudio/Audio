using System;
using System.IO;
using System.Text;
using RiseOn.Audio.Scene.Editor;
using RiseOn.Scene;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace RiseOn.Audio.Scene.Tests {
    // Run explicitly in a fresh isolated project before the acceptance suites.
    internal static class SceneAudioTestSetup {
        private const string Folder = "Assets/AudioSceneAcceptance";

        public static void Prepare() {
            try {
                Directory.CreateDirectory(Folder + "/Resources/AudioSceneTests");
                foreach (string name in new[] { "Home", "Game", "Additive", "Default" }) {
                    string path = Folder + "/Resources/AudioSceneTests/" + name + ".wav";
                    if (File.Exists(path)) continue;
                    using var writer = new BinaryWriter(File.Create(path));
                    int samples = 44100 * 30;
                    writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + samples * 2); writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                    writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(44100); writer.Write(88200); writer.Write((short)2); writer.Write((short)16);
                    writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(samples * 2);
                    for (var i = 0; i < samples; i++) writer.Write((short)(2000 * Math.Sin(2 * Math.PI * 440 * i / 44100)));
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                string[] names = { "Home", "Game", "Additive", "Conflict", "Fallback" };
                var build = new EditorBuildSettingsScene[names.Length];
                for (int i = 0; i < names.Length; i++) {
                    string path = Folder + "/" + names[i] + ".unity";
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    if (names[i] is "Conflict") {
                        var owner = new GameObject("Inactive override"); owner.SetActive(false); owner.AddComponent<MusicOverride>();
                    }
                    EditorSceneManager.SaveScene(scene, path);
                    build[i] = new EditorBuildSettingsScene(path, true);
                }
                EditorBuildSettings.scenes = build;
                RiseOn.Scene.Editor.SceneBuild.Generate();
                var table = AudioSceneAuthoring.Find() ?? AudioSceneAuthoring.Create();
                table.entries.Clear();
                for (int i = 0; i < 3; i++) table.entries.Add(new SceneMusicEntry {
                    scene = new SceneId(AssetDatabase.AssetPathToGUID(build[i].path)),
                    music = new Music(AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + "/Resources/AudioSceneTests/" + names[i] + ".wav"))
                });
                EditorUtility.SetDirty(table); AssetDatabase.SaveAssetIfDirty(table);
                const string mixerPath = Folder + "/Audio.mixer";
                if (!AssetDatabase.LoadAssetAtPath<AudioMixer>(mixerPath) && !AssetDatabase.CopyAsset("Packages/com.riseon.audio/Editor/Templates/Audio.mixer", mixerPath))
                    throw new IOException("Could not copy the packaged mixer template.");
                string runtimePath = Folder + "/Resources/RiseOnAudioSettings.asset";
                var audio = AssetDatabase.LoadMainAssetAtPath(runtimePath) as ScriptableObject;
                if (!audio) { audio = ScriptableObject.CreateInstance("RiseOn.Audio.AudioSettings"); AssetDatabase.CreateAsset(audio, runtimePath); }
                using var serialized = new SerializedObject(audio);
                var data = serialized.FindProperty("data");
                data.FindPropertyRelative("mixer").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioMixer>(mixerPath);
                data.FindPropertyRelative("musicFade").floatValue = 0;
                data.FindPropertyRelative("saveVolume").boolValue = true;
                var music = data.FindPropertyRelative("music"); music.arraySize = 1;
                const string key = "dddddddddddddddddddddddddddddddd";
                music.GetArrayElementAtIndex(0).FindPropertyRelative("guid").stringValue = key;
                music.GetArrayElementAtIndex(0).FindPropertyRelative("key").stringValue = "Default";
                music.GetArrayElementAtIndex(0).FindPropertyRelative("sound").FindPropertyRelative("resource").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + "/Resources/AudioSceneTests/Default.wav");
                data.FindPropertyRelative("defaultMusic").FindPropertyRelative("guid").stringValue = key;
                data.FindPropertyRelative("boot").FindPropertyRelative("enabled").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssetIfDirty(audio);
                AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
                UnityEngine.Debug.Log("AudioScene acceptance setup ready.");
                EditorApplication.Exit(0);
            } catch (Exception error) { UnityEngine.Debug.LogException(error); EditorApplication.Exit(1); }
        }
    }
}