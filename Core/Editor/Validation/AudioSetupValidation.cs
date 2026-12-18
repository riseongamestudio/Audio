using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
namespace RiseOn.Audio.Editor {
    // Shared original configuration policy, without the build/play registration constructor.
    internal static class AudioSetupValidation {
        internal static IEnumerable<string> ConfigurationIssues(AudioConfiguration data) {
            var issues = new List<string>();
            try { data.Validate(); } catch (Exception error) { issues.Add(error.Message); }
            try { Mixer(data.mixer); } catch (Exception error) { issues.Add(error.Message); }
            foreach (var entry in data.sfx.Where(entry => entry != null)) {
                try { Resource(entry.sound.Resource, false); } catch (Exception error) { issues.Add("SFX " + entry.key + ": " + error.Message); }
            }
            foreach (var entry in data.music.Where(entry => entry != null)) {
                try { Resource(entry.sound.Resource, true); } catch (Exception error) { issues.Add("Music " + entry.key + ": " + error.Message); }
            }
            issues.AddRange(AudioSceneModule.Issues(data));
            return issues.Distinct();
        }
        internal static void Mixer(AudioMixer mixer) {
            if (!mixer) throw new InvalidOperationException("Assign the game mixer.");
            var master = mixer.FindMatchingGroups("Master").SingleOrDefault(group => group.name is "Master") ?? throw new InvalidOperationException("Mixer needs one Master group.");
            var serialized = new SerializedObject(mixer);
            var exposed = serialized.FindProperty("m_ExposedParameters") ?? throw new InvalidOperationException("Unsupported mixer parameter schema.");
            var groups = new[] { master }.Concat(mixer.FindMatchingGroups("Music").Where(group => group.name is "Music")).Concat(mixer.FindMatchingGroups("Sfx").Where(group => group.name is "Sfx")).ToArray();
            if (groups.Length is not 3) throw new InvalidOperationException("Mixer needs exactly one Master/Music/Sfx group.");
            var children = new SerializedObject(master).FindProperty("m_Children") ?? throw new InvalidOperationException("Unsupported mixer group schema.");
            foreach (var group in groups) {
                if (group != master && !Enumerable.Range(0, children.arraySize).Any(index => children.GetArrayElementAtIndex(index).objectReferenceValue == group)) throw new InvalidOperationException(group.name + " must be a direct child of Master.");
                var volume = new SerializedObject(group).FindProperty("m_Volume") ?? throw new InvalidOperationException("Unsupported mixer volume schema.");
                string expected = "User" + group.name;
                var matching = Enumerable.Range(0, exposed.arraySize).Select(index => exposed.GetArrayElementAtIndex(index)).Where(item => item.FindPropertyRelative("name")?.stringValue == expected).ToArray();
                if (matching.Length is not 1 || !SerializedProperty.DataEquals(matching[0].FindPropertyRelative("guid"), volume)) throw new InvalidOperationException(expected + " must expose the volume of " + group.name + ". Open the mixer to repair it.");
            }
        }
        internal static void Resource(AudioResource resource, bool music) {
            AudioValidation.Resource(resource); if (resource is AudioClip clip) { if (clip.loadState is AudioDataLoadState.Failed) throw new InvalidOperationException("Audio clip failed to load: " + clip.name); return; }
            var version = Application.unityVersion;
            var supported = version.StartsWith("6000.3.", StringComparison.Ordinal) || version.StartsWith("6000.7.", StringComparison.Ordinal);
            if (!supported || resource.GetType().FullName is not "UnityEngine.Audio.AudioRandomContainer") throw new InvalidOperationException("Unsupported ARC schema: " + resource.name);
            using var serialized = new SerializedObject(resource);
            var elements = serialized.FindProperty("m_Elements");
            if (elements == null || !elements.isArray) throw new InvalidOperationException("Unsupported ARC schema: elements.");
            int enabled = 0;
            for (var i = 0; i < elements.arraySize; i++) {
                var element = elements.GetArrayElementAtIndex(i).objectReferenceValue;
                if (!element) throw new InvalidOperationException("ARC has a missing element.");
                using var item = new SerializedObject(element);
                var active = item.FindProperty("m_Enabled"); var audio = item.FindProperty("m_AudioClip");
                if (active == null || audio == null) throw new InvalidOperationException("Unsupported ARC element schema.");
                if (!active.boolValue) continue;
                if (audio.objectReferenceValue is not AudioClip sound) throw new InvalidOperationException("ARC has an enabled element without a clip.");
                Resource(sound, false); ++enabled;
            }
            if (enabled is 0) throw new InvalidOperationException("ARC needs at least one enabled clip.");
            int trigger = Number(serialized, "m_TriggerMode");
            if (!music) { if (trigger is not 0) throw new InvalidOperationException("SFX ARC requires Manual trigger mode."); return; }
            if (trigger is not 1 || Number(serialized, "m_LoopMode") is not 0) throw new InvalidOperationException("Music ARC requires Automatic and Infinite.");
            int playback = Number(serialized, "m_PlaybackMode");
            if (playback is not (0 or 1 or 2)) throw new InvalidOperationException("Unsupported ARC playback mode.");
            if (playback is 1 or 2) {
                if (Number(serialized, "m_AutomaticTriggerMode") is not 1) throw new InvalidOperationException("Shuffle/Random music ARC requires Offset; Pulse/overlap is unsupported.");
                var time = serialized.FindProperty("m_AutomaticTriggerTime");
                if (time == null || time.propertyType is not SerializedPropertyType.Float) throw new InvalidOperationException("Unsupported ARC trigger time schema.");
                if (time.floatValue is not 0 || Flag(serialized, "m_AutomaticTriggerTimeRandomizationEnabled")) throw new InvalidOperationException("Shuffle/Random music ARC requires Offset Time=0 and time randomization disabled.");
            }
            static int Number(SerializedObject serialized, string name) { var property = serialized.FindProperty(name); if (property == null || property.propertyType is not (SerializedPropertyType.Integer or SerializedPropertyType.Enum)) throw new InvalidOperationException("Unsupported ARC schema: " + name); return property.intValue; }
            static bool Flag(SerializedObject serialized, string name) { var property = serialized.FindProperty(name); if (property == null || property.propertyType is not SerializedPropertyType.Boolean) throw new InvalidOperationException("Unsupported ARC schema: " + name); return property.boolValue; }
        }
    }
}