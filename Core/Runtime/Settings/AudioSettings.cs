using System;
using System.Collections.Generic;
using RiseOn.Bootstrap;
using UnityEngine;
using UnityEngine.Audio;
namespace RiseOn.Audio {
    [Serializable] internal sealed class SfxEntry { [SerializeField] internal string guid; [SerializeField] internal string key; [SerializeField] internal Sfx sound; }
    [Serializable] internal sealed class MusicEntry { [SerializeField] internal string guid; [SerializeField] internal string key; [SerializeField] internal Music sound; }
    [Serializable] internal sealed class AudioConfiguration {
        [SerializeField] internal string codeNamespace = "Game.Audio";
        [SerializeField] internal AudioMixer mixer;
        [SerializeField] internal int preallocated = 6;
        [SerializeField] internal int maximum = 12;
        [SerializeField] internal OverflowPolicy overflow;
        [SerializeField] internal SfxOptions defaults;
        [SerializeField] internal float musicFade = 1;
        [SerializeField] internal MusicKey defaultMusic;
        [SerializeField] internal List<SceneMusicEntry> sceneMusic = new();
        [SerializeField] internal bool saveVolume = true;

        [SerializeField] internal List<SfxEntry> sfx = new();
        [SerializeField] internal List<MusicEntry> music = new();
        internal void Validate() {
            if (preallocated < 0 || maximum <= 0 || preallocated > maximum) throw new InvalidOperationException("Audio requires 0 <= Preallocated <= Maximum and Maximum > 0.");
            if (overflow is not (OverflowPolicy.DropNew or OverflowPolicy.StealOldest)) throw new InvalidOperationException("Unknown audio overflow policy.");
            _ = new ResolvedSfx(defaults); AudioValidation.Seconds(musicFade);
            if (!mixer) throw new InvalidOperationException("Assign the game audio mixer in Project Settings > RiseOn > Audio.");
            foreach (string lane in new[] { "Master", "Music", "Sfx" }) {
                if (Array.FindAll(mixer.FindMatchingGroups(lane), group => group.name == lane).Length is not 1) throw new InvalidOperationException("Audio mixer requires one " + lane + " group.");
                if (!mixer.GetFloat("User" + lane, out _)) throw new InvalidOperationException("Audio mixer requires exposed User" + lane + ".");
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in sfx) {
                if (entry == null || !System.Guid.TryParseExact(entry.guid, "N", out _) || !ids.Add(entry.guid)) throw new InvalidOperationException("SFX catalog GUIDs must be unique and valid.");
                _ = AudioValidation.Resolve(entry.sound, defaults);
            }
            foreach (var entry in music) {
                if (entry == null || !System.Guid.TryParseExact(entry.guid, "N", out _) || !ids.Add(entry.guid)) throw new InvalidOperationException("Music catalog GUIDs must be unique and valid.");
                AudioValidation.Resource(entry.sound.Resource); AudioValidation.Gain(entry.sound.Overrides.Gain.GetValueOrDefault(1));
            }
            if (defaultMusic.Guid != null) _ = Resolve(defaultMusic);
        }
        internal Sfx Resolve(SfxKey key) { return sfx.Find(entry => entry.guid == key.Guid)?.sound ?? throw new ArgumentException("Unknown SFX key: " + key); }
        internal Music Resolve(MusicKey key) { return music.Find(entry => entry.guid == key.Guid)?.sound ?? throw new ArgumentException("Unknown music key: " + key); }
        internal AudioMixerGroup Group(string name) { return Array.Find(mixer.FindMatchingGroups(name), group => group.name == name) ?? throw new InvalidOperationException("Missing mixer group: " + name); }
    }
    internal sealed class AudioSettings : ScriptableObject {
        internal const string ResourcePath = "RiseOnAudioSettings";
        [SerializeField] internal AudioConfiguration data = new();
        [SerializeField] internal string fingerprint;
        /// <summary>Why this session runs without audio, or null when the applied setup is usable.</summary>
        internal static string Problem() {
            try { Load().data.Validate(); return null; } catch (Exception error) { return error.Message; }
        }
        internal static AudioSettings Load() { return Resources.Load<AudioSettings>(ResourcePath) ?? throw new InvalidOperationException("Create and Apply audio setup in Project Settings > RiseOn > Audio."); }
    }
}