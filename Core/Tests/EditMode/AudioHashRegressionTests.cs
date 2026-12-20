using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RiseOn.Audio.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Audio.Tests {
    public sealed class AudioHashRegressionTests {
        private const string ReferencePattern = @"\{""instanceID"":(-?\d+)\}";
        private static AudioConfiguration WithClip(AudioClip clip) {
            var data = new AudioConfiguration();
            data.sfx.Add(new SfxEntry { guid = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", key = "Click", sound = new Sfx(clip) });
            data.music.Add(new MusicEntry { guid = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", key = "Home", sound = new Music(clip) });
            return data;
        }
        private static string Digest(string text) {
            using var hash = SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }
        [Test] public void SavedClipReferencesHashByGuidAndLocalIdRatherThanSerializedInstanceToken() {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/AudioVerification/Tone.wav");
            Assert.That(clip, Is.Not.Null, "Prepare the isolated Audio acceptance fixture first.");
            Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(clip, out string guid, out long local), Is.True);
            var data = WithClip(clip);
            int savedReferences = 0;
            string normalized = Regex.Replace(JsonUtility.ToJson(data), ReferencePattern, match => {
                if (match.Groups[1].Value == "0") return "null";
                savedReferences++;
                return guid + ":" + local.ToString(CultureInfo.InvariantCulture);
            });
            Assert.That(savedReferences, Is.EqualTo(2), "Both SFX and music must exercise object-reference normalization.");
            Assert.That(AudioCompiler.Hash(data), Is.EqualTo(Digest(normalized)));
            Assert.That(AudioCompiler.Hash(data), Is.EqualTo(AudioCompiler.Hash(WithClip(clip))), "Equivalent configurations retain the same fingerprint.");
        }
#if UNITY_6000_7_OR_NEWER
        [Test] public void SavedClipEntityIdOutsideInt32HashesWithoutOverflow() {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/AudioVerification/Tone.wav");
            Assert.That(clip, Is.Not.Null, "Prepare the isolated Audio acceptance fixture first.");
            string json = JsonUtility.ToJson(WithClip(clip));
            bool hasWideToken = false;
            foreach (Match match in Regex.Matches(json, ReferencePattern)) {
                string token = match.Groups[1].Value;
                hasWideToken |= token[0] == '-'
                    ? long.Parse(token, CultureInfo.InvariantCulture) < int.MinValue
                    : ulong.Parse(token, CultureInfo.InvariantCulture) > int.MaxValue;
            }
            Assert.That(hasWideToken, Is.True, "This Unity 6.7 regression fixture must serialize a real 64-bit entity reference.");
            Assert.DoesNotThrow(() => AudioCompiler.Hash(WithClip(clip)));
        }
#endif
        [Test] public void NullReferencesStillNormalizeToNull() {
            var data = new AudioConfiguration();
            string json = JsonUtility.ToJson(data);
            Assert.That(json, Does.Contain("\"instanceID\":0"));
            Assert.That(AudioCompiler.Hash(data), Is.EqualTo(Digest(Regex.Replace(json, ReferencePattern, "null"))));
        }
        [Test] public void UnsavedClipStillReportsSavedAssetRequirementInsteadOfOverflow() {
            var clip = AudioClip.Create("Unsaved hash regression", 32, 1, 44100, false);
            try {
                var error = Assert.Throws<InvalidOperationException>(() => AudioCompiler.Hash(WithClip(clip)));
                Assert.That(error.Message, Is.EqualTo("Audio configuration must reference saved project assets."));
            } finally { UnityEngine.Object.DestroyImmediate(clip); }
        }
    }
}