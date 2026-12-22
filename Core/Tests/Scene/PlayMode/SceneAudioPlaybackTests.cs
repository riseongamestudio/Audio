#if UNITY_EDITOR
#pragma warning disable AUD001 // Acceptance tests inspect the Audio-owned sources.
#pragma warning disable RSC001 // Only fixture setup uses native loading before resetting Scene ownership.
using System;
using System.Collections;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Object = UnityEngine.Object;
using System.Linq;
using NUnit.Framework;
using RiseOn.Bootstrap.Testing;
using RiseOn.Scene;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiseOn.Audio.Scene.Tests {
    [PrebuildSetup("RiseOn.Bootstrap.Testing.BootTestSetup, RiseOn.Bootstrap.Testing.Editor")]
    public sealed class SceneAudioPlaybackTests {
        private FieldInfo barrier;
        private object previousBarrier;

        [UnitySetUp] public IEnumerator SetUp() {
            const string marker = "Assets/AudioVerification/AudioPackageAcceptance.txt";
            Assert.That(System.IO.File.Exists(marker) && System.IO.File.ReadAllText(marker) == "RiseOn Audio isolated acceptance fixture", Is.True,
                "Prepare the isolated Audio/Scene fixture before replacing scenes or editing runtime settings.");
            var fixture = AudioSettings.Load();
            Assert.That(fixture, Is.Not.Null);
            Assert.That(fixture.data.sfx.Count, Is.EqualTo(1));
            Assert.That(fixture.data.sfx[0].guid, Is.EqualTo("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"));
            Assert.That(fixture.data.sceneMusic.Count, Is.EqualTo(3));
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Assets/AudioSceneAcceptance/Home.unity", UnityEngine.SceneManagement.LoadSceneMode.Single);
            typeof(SceneId).Assembly.GetType("RiseOn.Scene.SceneRuntime", true).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            // Audio acceptance keeps native loads but replaces the render-only barrier in batch tests.
            barrier = typeof(SceneId).Assembly.GetType("RiseOn.Scene.SceneNative", true).GetField("frameBarrier", BindingFlags.Static | BindingFlags.NonPublic);
            previousBarrier = barrier.GetValue(null);
            barrier.SetValue(null, (Func<Task>)NextFrame);
        }

        [UnityTearDown] public IEnumerator TearDown() {
            if (barrier == null) yield break;
            barrier.SetValue(null, previousBarrier); barrier = null;
            typeof(AudioSdk).GetMethod("Shutdown", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            foreach (var effect in Object.FindObjectsByType<InstantSceneTransition>(FindObjectsSortMode.None)) Object.Destroy(effect.gameObject);
            yield return null;
        }

        private static async Task NextFrame() { await Awaitable.NextFrameAsync(); }

        [UnityTest, Timeout(60000)] public IEnumerator CurrentChangesBackgroundUnderOverridesAndAdditiveKeepsIt() {
            var table = AudioSettings.Load().data.sceneMusic;
            var home = table[0]; var game = table[1]; var extra = table[2];
            var host = new GameObject("Acceptance transition");
            Object.DontDestroyOnLoad(host);
            var effect = host.AddComponent<InstantSceneTransition>();
            var options = new SceneOptions { Transition = effect };

            // Scene can finish before Audio is ready; the sticky Audio subscription must catch up.
            var load = SceneSdk.LoadAsync(new SceneId(home.sceneGuid), options).AsTask();
            while (!load.IsCompleted) yield return null;
            Assert.That(load.Result.Code, Is.EqualTo(SceneCode.AlreadyCurrent), load.Result.ToString());
            using var boot = new BootHarness(null, AudioSdk.Boot);
            boot.Start();
            double until = Time.realtimeSinceStartupAsDouble + 10;
            while (!boot.Completed.IsCompleted && Time.realtimeSinceStartupAsDouble < until) { boot.Tick(); yield return null; }
            Assert.That(AudioSdk.IsReady, Is.True, boot.Snapshot.ToString());
            yield return null;
            AssertPlaying(home.music.Resource);
            var observer = Object.FindFirstObjectByType<AudioSceneManager>();
            Assert.That(observer, Is.Not.Null);

            var top = AudioSdk.PushMusic(extra.music);
            load = SceneSdk.LoadAsync(new SceneId(game.sceneGuid), options).AsTask();
            while (!load.IsCompleted) yield return null;
            Assert.That(load.Result.Code, Is.EqualTo(SceneCode.Succeeded), load.Result.ToString());
            yield return null;
            AssertPlaying(extra.music.Resource);
            top.Dispose(); yield return null;
            AssertPlaying(game.music.Resource);

            var background = Sources().Single(source => source.resource == game.music.Resource);
            int position = background.timeSamples;
            var additive = SceneSdk.LoadAdditiveAsync(new SceneId(extra.sceneGuid), options).AsTask();
            while (!additive.IsCompleted) yield return null;
            Assert.That(additive.Result.Code, Is.EqualTo(SceneCode.Succeeded), additive.Result.ToString());
            yield return null;
            Assert.That(SceneSdk.Current.Id, Is.EqualTo(new SceneId(game.sceneGuid)));
            AssertPlaying(game.music.Resource);
            Assert.That(background.timeSamples, Is.GreaterThanOrEqualTo(position));
            var unload = SceneSdk.UnloadAsync(additive.Result.Value, options).AsTask();
            while (!unload.IsCompleted) yield return null;
            Assert.That(unload.Result.Code, Is.EqualTo(SceneCode.Succeeded), unload.Result.ToString());
            AssertPlaying(game.music.Resource);

            // An unlisted ID restores Audio's configured default, including None.
            var fallback = new SceneId(UnityEditor.AssetDatabase.AssetPathToGUID("Assets/AudioSceneAcceptance/Fallback.unity"));
            load = SceneSdk.LoadAsync(fallback, options).AsTask();
            while (!load.IsCompleted) yield return null;
            Assert.That(load.Result.Code, Is.EqualTo(SceneCode.Succeeded), load.Result.ToString());
            yield return null;
            AssertPlaying(Resources.Load<AudioClip>("AudioSceneTests/Default"));
            load = SceneSdk.LoadAsync(new SceneId(home.sceneGuid), options).AsTask();
            while (!load.IsCompleted) yield return null;
            yield return null;
            AssertPlaying(home.music.Resource);

            // The core component retains lifetime ownership above the background.
            var owner = new GameObject("Lifetime override"); owner.SetActive(false);
            var component = owner.AddComponent<MusicOverride>();
            using (var serialized = new UnityEditor.SerializedObject(component)) {
                serialized.FindProperty("music").FindPropertyRelative("resource").objectReferenceValue = extra.music.Resource;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            owner.SetActive(true); AssertPlaying(extra.music.Resource);
            Object.DontDestroyOnLoad(owner);
            load = SceneSdk.LoadAsync(new SceneId(game.sceneGuid), options).AsTask();
            while (!load.IsCompleted) yield return null;
            yield return null;
            AssertPlaying(extra.music.Resource);
            owner.SetActive(false); AssertPlaying(game.music.Resource);
            Object.Destroy(owner); Object.Destroy(host);
        }

        [UnityTest, Timeout(60000)] public IEnumerator AudioReadyBeforeSceneAdoptionUsesDefaultThenMapsAndReloadDoesNotRestart() {
            var table = AudioSettings.Load().data.sceneMusic; var home = table[0];
            using var boot = new BootHarness(null, AudioSdk.Boot); boot.Start();
            double deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (!boot.Completed.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) { boot.Tick(); yield return null; }
            Assert.That(AudioSdk.IsReady, Is.True);
            AssertPlaying(Resources.Load<AudioClip>("AudioSceneTests/Default"));
            var adopted = SceneSdk.LoadAsync(new SceneId(home.sceneGuid)).AsTask();
            Assert.That(adopted.Result.Code, Is.EqualTo(SceneCode.AlreadyCurrent));
            yield return null; AssertPlaying(home.music.Resource);
            var source = Sources().Single(item => item.resource == home.music.Resource);
            int before = source.timeSamples;
            var prefab = new GameObject("Reload transition").AddComponent<InstantSceneTransition>(); Object.DontDestroyOnLoad(prefab.gameObject);
            var reload = SceneSdk.ReloadAsync(new SceneOptions { Transition = prefab }).AsTask();
            while (!reload.IsCompleted) yield return null;
            Assert.That(reload.Result.Code, Is.EqualTo(SceneCode.Succeeded), reload.Result.ToString());
            yield return null; AssertPlaying(home.music.Resource);
            Assert.That(source.timeSamples, Is.GreaterThanOrEqualTo(before));
        }

        [UnityTest, Timeout(60000)] public IEnumerator UnlistedSceneWithDefaultNoneIsSilent() {
            var runtime = Resources.Load<ScriptableObject>("RiseOnAudioSettings");
            using var serialized = new UnityEditor.SerializedObject(runtime);
            var key = serialized.FindProperty("data").FindPropertyRelative("defaultMusic").FindPropertyRelative("guid");
            string previous = key.stringValue; key.stringValue = ""; serialized.ApplyModifiedPropertiesWithoutUndo();
            try {
                var home = AudioSettings.Load().data.sceneMusic[0];
                Assert.That(SceneSdk.LoadAsync(new SceneId(home.sceneGuid)).AsTask().Result.Code, Is.EqualTo(SceneCode.AlreadyCurrent));
                using var boot = new BootHarness(null, AudioSdk.Boot); boot.Start();
                double deadline = Time.realtimeSinceStartupAsDouble + 10;
                while (!boot.Completed.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) { boot.Tick(); yield return null; }
                Assert.That(AudioSdk.IsReady, Is.True); yield return null; AssertPlaying(home.music.Resource);
                var prefab = new GameObject("None transition").AddComponent<InstantSceneTransition>(); Object.DontDestroyOnLoad(prefab.gameObject);
                var fallback = new SceneId(UnityEditor.AssetDatabase.AssetPathToGUID("Assets/AudioSceneAcceptance/Fallback.unity"));
                var load = SceneSdk.LoadAsync(fallback, new SceneOptions { Transition = prefab }).AsTask();
                while (!load.IsCompleted) yield return null;
                Assert.That(load.Result.Code, Is.EqualTo(SceneCode.Succeeded), load.Result.ToString());
                yield return null; Assert.That(Sources().All(source => source.resource == null), Is.True);
            } finally { serialized.Update(); key.stringValue = previous; serialized.ApplyModifiedPropertiesWithoutUndo(); }
        }

        [UnityTest, Timeout(60000)] public IEnumerator LeavingSettingsPageReleasesOnlyItsRuntimePreview() {
            var table = AudioSettings.Load().data.sceneMusic;
            var home = table[0]; var game = table[1]; var extra = table[2];
            SceneSdk.LoadAsync(new SceneId(home.sceneGuid)).Forget();
            using var boot = new BootHarness(null, AudioSdk.Boot); boot.Start();
            double deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (!boot.Completed.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) { boot.Tick(); yield return null; }
            Assert.That(AudioSdk.IsReady, Is.True);
            yield return null;
            using var gameOverride = AudioSdk.PushMusic(game.music);
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var providerType = Type.GetType("RiseOn.Audio.Editor.AudioSettingsProvider, RiseOn.Audio.Editor", true);
            var provider = (UnityEditor.SettingsProvider)providerType.GetMethod("Create", flags).Invoke(null, null);
            var owner = providerType.GetField("previewOwner", flags).GetValue(null);
            var bind = owner.GetType().GetMethod("Bind");
            var preview = Type.GetType("RiseOn.Audio.Editor.AudioPreview, RiseOn.Audio.Editor", true);
            var play = preview.GetMethod("Play", flags, null, new[] { typeof(UnityEditor.EditorWindow), typeof(Music) }, null);
            var count = preview.GetProperty("Count", flags);
            var window = ScriptableObject.CreateInstance<PlaybackPreviewWindow>();
            var otherWindow = ScriptableObject.CreateInstance<PlaybackPreviewWindow>();
            var otherOwner = Activator.CreateInstance(owner.GetType());
            try {
                using ((IDisposable)bind.Invoke(owner, null)) play.Invoke(null, new object[] { window, extra.music });
                AssertPlaying(extra.music.Resource);
                using ((IDisposable)bind.Invoke(otherOwner, null)) play.Invoke(null, new object[] { otherWindow, home.music });
                provider.deactivateHandler();
                Assert.That(count.GetValue(null), Is.EqualTo(1));
                AssertPlaying(home.music.Resource);
                otherOwner.GetType().GetMethod("Stop").Invoke(otherOwner, null);
                Assert.That(count.GetValue(null), Is.EqualTo(0));
                AssertPlaying(game.music.Resource);

                // A replacement in the same window belongs to the new page, not the old owner.
                using ((IDisposable)bind.Invoke(owner, null)) play.Invoke(null, new object[] { window, extra.music });
                using ((IDisposable)bind.Invoke(otherOwner, null)) play.Invoke(null, new object[] { window, home.music });
                provider.deactivateHandler();
                Assert.That(count.GetValue(null), Is.EqualTo(1));
                AssertPlaying(home.music.Resource);
                otherOwner.GetType().GetMethod("Stop").Invoke(otherOwner, null);
                AssertPlaying(game.music.Resource);
                gameOverride.Dispose();
                AssertPlaying(home.music.Resource);
            } finally {
                preview.GetMethod("StopAll", flags).Invoke(null, null);
                Object.DestroyImmediate(window); Object.DestroyImmediate(otherWindow);
            }
        }

        [UnityTest, Timeout(60000)] public IEnumerator UnconfiguredModuleDoesNotAttachOrChangeDefaultMusic() {
            var runtime = AudioSettings.Load();
            var rows = runtime.data.sceneMusic;
            runtime.data.sceneMusic = new();
            try {
                using var boot = new BootHarness(null, AudioSdk.Boot); boot.Start();
                double deadline = Time.realtimeSinceStartupAsDouble + 10;
                while (!boot.Completed.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) { boot.Tick(); yield return null; }
                Assert.That(AudioSdk.IsReady, Is.True);
                yield return null;
                Assert.That(Object.FindFirstObjectByType<AudioSceneManager>(), Is.Null);
                Assert.That(AudioSdk.manager.GetComponentsInChildren<AudioSource>().Any(source => source.resource == Resources.Load<AudioClip>("AudioSceneTests/Default")), Is.True);
            } finally { runtime.data.sceneMusic = rows; }
        }

        private static AudioSource[] Sources() { return Object.FindFirstObjectByType<AudioSceneManager>().GetComponents<AudioSource>().Concat(Object.FindFirstObjectByType<AudioSceneManager>().GetComponentsInChildren<AudioSource>()).Distinct().ToArray(); }
        private static void AssertPlaying(UnityEngine.Audio.AudioResource resource) {
            var sources = Sources();
            Assert.That(sources.Count(source => source.resource == resource), Is.EqualTo(1), "Expected background: " + resource.name);
            Assert.That(sources.Where(source => source.resource).All(source => source.resource == resource), Is.True);
        }
    }

    internal sealed class PlaybackPreviewWindow : UnityEditor.EditorWindow { }
}
#endif