using System;
using System.IO;
using System.Linq;
using System.Text;
using RiseOn.Audio.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Audio.Tests {
    // Run explicitly in an isolated project before the acceptance suites.
    internal static class AudioTestSetup {
        internal const string Folder = "Assets/AudioVerification";
        private const string Marker = Folder + "/AudioPackageAcceptance.txt";
        private const string MarkerText = "RiseOn Audio isolated acceptance fixture";

        // Fail before any project writes; a production catalog is not an acceptance fixture.
        internal static AudioProjectSettings RequirePreparedFixture(bool compiledCallers = false) {
            if (!File.Exists(Marker) || File.ReadAllText(Marker) != MarkerText)
                throw new InvalidOperationException("Prepare Audio in a new isolated acceptance project before running authoring tests. Existing project assets were preserved.");
            var settings = AudioProjectSettings.Find();
            if (!settings || AssetDatabase.GetAssetPath(settings) != AudioProjectSettings.Path ||
                settings.data.codeNamespace != "Game.Audio" || settings.data.sfx.Count != 1 ||
                settings.data.sfx[0].guid != "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" || settings.data.sfx[0].key != "Click" ||
                settings.data.music.Count < 1 || settings.data.music.Count > 2 ||
                !settings.data.music.Any(item => item.guid == "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb" && item.key == "Home") ||
                settings.data.music.Any(item => item.guid != "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb" && item.guid != "dddddddddddddddddddddddddddddddd") ||
                AssetDatabase.GetAssetPath(settings.data.sfx[0].sound.Resource) != Folder + "/Tone.wav")
                throw new InvalidOperationException("Audio acceptance catalog identity changed. Existing project authoring was preserved.");
            AudioCompiler.ValidateApplied(settings);
            if (compiledCallers) {
                string caller = Folder + "/RenameCaller.cs";
                if (!File.Exists(caller) ||
                    !AudioCompiler.Usages(settings, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", false).Any(path => string.Equals(Path.GetFullPath(path), Path.GetFullPath(caller), StringComparison.OrdinalIgnoreCase)) ||
                    !AudioCompiler.Usages(settings, "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", true).Any(path => string.Equals(Path.GetFullPath(path), Path.GetFullPath(caller), StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Compile the isolated RenameCaller fixture before testing key removal or rename. No outputs were changed.");
            }
            return settings;
        }

        private static void CreateArcFixtures(AudioClip clip) {
            const string resources=Folder+"/Resources/AudioTests";
            Directory.CreateDirectory(resources);AssetDatabase.Refresh();
            foreach(bool music in new[]{false,true}) {
                string path=resources+(music?"/Playlist.asset":"/Manual.asset");
                if(AssetDatabase.LoadMainAssetAtPath(path))continue;
                var arcType=typeof(UnityEngine.Audio.AudioResource).Assembly.GetType("UnityEngine.Audio.AudioRandomContainer",true);
                var elementType=typeof(UnityEngine.Audio.AudioResource).Assembly.GetType("UnityEngine.Audio.AudioContainerElement",true);
                var resource=(UnityEngine.Object)Activator.CreateInstance(arcType,true);resource.name=music?"Playlist":"Manual";
                var element=(UnityEngine.Object)Activator.CreateInstance(elementType,true);
                AssetDatabase.CreateAsset(resource,path);AssetDatabase.AddObjectToAsset(element,resource);
                using(var item=new SerializedObject(element)) {item.FindProperty("m_AudioClip").objectReferenceValue=clip;item.FindProperty("m_Enabled").boolValue=true;item.ApplyModifiedPropertiesWithoutUndo();}
                using var data=new SerializedObject(resource);var list=data.FindProperty("m_Elements");list.arraySize=1;list.GetArrayElementAtIndex(0).objectReferenceValue=element;
                data.FindProperty("m_TriggerMode").intValue=music?1:0;data.FindProperty("m_PlaybackMode").intValue=music?1:2;
                data.FindProperty("m_LoopMode").intValue=0;data.FindProperty("m_AutomaticTriggerMode").intValue=1;data.FindProperty("m_AutomaticTriggerTime").floatValue=0;data.FindProperty("m_AutomaticTriggerTimeRandomizationEnabled").boolValue=false;
                data.ApplyModifiedPropertiesWithoutUndo();AssetDatabase.SaveAssetIfDirty(element);AssetDatabase.SaveAssetIfDirty(resource);
            }
        }
        public static void Prepare() {
            if (EditorApplication.isCompiling) { EditorApplication.delayCall += Prepare; return; }
            try {
                var settings = AudioProjectSettings.Find();
                if (settings) RequirePreparedFixture();
                else if (Directory.Exists(Folder)) throw new InvalidOperationException("Audio acceptance destination already exists without a prepared fixture. Existing files were preserved.");
                Directory.CreateDirectory(Folder); File.WriteAllText(Marker, MarkerText);
                string wave = Folder + "/Tone.wav";
                if (!File.Exists(wave)) {
                    using var writer = new BinaryWriter(File.Create(wave));
                    writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + 88200); writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                    writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(44100); writer.Write(88200); writer.Write((short)2); writer.Write((short)16);
                    writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(88200);
                    for (var i = 0; i < 44100; i++) writer.Write((short)(5000 * Math.Sin(2 * Math.PI * 440 * i / 44100)));
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                settings = settings ? settings : AudioProjectSettings.Create();
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(wave);
                CreateArcFixtures(clip);
                settings.data.sfx.Clear(); settings.data.music.Clear(); settings.data.sceneMusic.Clear(); settings.data.defaultMusic = default;
                settings.data.sfx.Add(new SfxEntry { guid = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", key = "Click", sound = new Sfx(clip) });
                settings.data.music.Add(new MusicEntry { guid = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", key = "Home", sound = new Music(clip) });
                EditorUtility.SetDirty(settings); AudioCompiler.Apply(settings);
                string source = "internal static class RenameCaller {\n    internal static readonly RiseOn.Audio.SfxKey Sound=Game.Audio.SfxKeys.Click;\n    internal static readonly RiseOn.Audio.MusicKey Music=Game.Audio.MusicKeys.Home;\n    internal const string Note=\"SfxKeys.Click in a string\";\n}";
                var encoding = new UTF8Encoding(true); File.WriteAllBytes(Folder + "/RenameCaller.cs", System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(encoding.GetPreamble(), Encoding.UTF8.GetBytes(source.Replace("\n", "\r\n")))));
                AssetDatabase.Refresh(); EditorApplication.Exit(0);
            } catch (Exception error) { UnityEngine.Debug.LogException(error); EditorApplication.Exit(1); }
        }
    }
}