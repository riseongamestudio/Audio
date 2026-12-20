using System;
using System.IO;
using System.Linq;
using System.Text;
using RiseOn.Audio.Editor;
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
                // Validate ownership before creating files, replacing scenes, or editing the catalog.
                const string marker = "Assets/AudioVerification/AudioPackageAcceptance.txt";
                if (!File.Exists(marker) || File.ReadAllText(marker) != "RiseOn Audio isolated acceptance fixture")
                    throw new InvalidOperationException("Prepare Audio core fixtures in a new isolated acceptance project first. Existing scenes and authoring were preserved.");
                var authoring = AudioProjectSettings.Find() ?? throw new InvalidOperationException("Prepare Audio core fixtures first.");
                if (AssetDatabase.GetAssetPath(authoring) != AudioProjectSettings.Path ||
                    authoring.data.codeNamespace != "Game.Audio" || authoring.data.sfx.Count != 1 ||
                    authoring.data.sfx[0].guid != "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" || authoring.data.sfx[0].key != "Click" ||
                    AssetDatabase.GetAssetPath(authoring.data.sfx[0].sound.Resource) != "Assets/AudioVerification/Tone.wav" ||
                    authoring.data.music.Any(item => item.guid != "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb" && item.guid != "dddddddddddddddddddddddddddddddd") ||
                    EditorBuildSettings.scenes.Any(scene => !scene.path.StartsWith(Folder + "/", StringComparison.Ordinal)))
                    throw new InvalidOperationException("Scene acceptance setup cannot replace non-fixture Audio authoring or build scenes.");
                AudioCompiler.ValidateApplied(authoring);
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; ++i) {
                    var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                    if (scene.isDirty || (!string.IsNullOrEmpty(scene.path) && !scene.path.StartsWith(Folder + "/", StringComparison.Ordinal)))
                        throw new InvalidOperationException("Scene acceptance setup requires clean fixture scenes; existing open scenes were preserved.");
                }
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
                // NewScene can unload the native settings asset while a managed wrapper remains.
                // Reacquire the prepared asset after creating scenes before touching authoring.
                authoring = AudioProjectSettings.Find() ?? throw new InvalidOperationException("Prepared Audio authoring was unloaded and could not be reloaded.");
                AudioCompiler.ValidateApplied(authoring);
                var table = authoring.data.sceneMusic;
                table.Clear();
                for (int i = 0; i < 3; i++) table.Add(new SceneMusicEntry {
                    sceneGuid = AssetDatabase.AssetPathToGUID(build[i].path),
                    music = new Music(AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + "/Resources/AudioSceneTests/" + names[i] + ".wav"))
                });
                const string key = "dddddddddddddddddddddddddddddddd";
                authoring.data.music.RemoveAll(item => item.guid == key);
                authoring.data.music.Add(new MusicEntry { guid = key, key = "Default", sound = new Music(AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + "/Resources/AudioSceneTests/Default.wav")) });
                authoring.data.defaultMusic = new MusicKey(key);
                authoring.data.musicFade = 0;
                AudioCompiler.Apply(authoring);
                RiseOn.Scene.Editor.SceneBuild.Generate();
                AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
                UnityEngine.Debug.Log("AudioScene acceptance setup ready.");
                EditorApplication.Exit(0);
            } catch (Exception error) { UnityEngine.Debug.LogException(error); EditorApplication.Exit(1); }
        }
    }
}