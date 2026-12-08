using System;
using System.IO;
using System.Text;
using RiseOn.Audio.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Audio.Tests {
    // Run explicitly in an isolated project before the acceptance suites.
    internal static class AudioTestSetup {
        private const string Folder = "Assets/AudioVerification";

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
                string marker = Folder + "/AudioPackageAcceptance.txt";
                var settings = AudioProjectSettings.Find();
                if (settings && !File.Exists(marker)) throw new InvalidOperationException("Audio acceptance setup only runs in a new isolated project. Existing Audio authoring was preserved.");
                Directory.CreateDirectory(Folder); File.WriteAllText(marker, "RiseOn Audio isolated acceptance fixture");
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
                settings.data.sfx.Clear(); settings.data.music.Clear(); settings.data.sceneMusic.Clear(); settings.data.defaultMusic = default; settings.data.boot.Enabled = true;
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