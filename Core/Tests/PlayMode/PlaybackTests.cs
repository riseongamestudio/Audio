#pragma warning disable AUD001 // The fixture inspects engine state to verify Audio ownership.
using Cysharp.Threading.Tasks;
using System;
using System.Collections;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Bootstrap;
using RiseOn.Bootstrap.Testing;
using RiseOn.Core.Pause;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.TestTools;
namespace RiseOn.Audio.Tests {
    [PrebuildSetup("RiseOn.Bootstrap.Testing.BootTestSetup, RiseOn.Bootstrap.Testing.Editor")]
    public sealed class PlaybackTests {
        private AudioManager manager;
        private AudioSettings settings;
        private AudioClip first, second;
        private GameObject listener;
        private string savedVolume;
        private bool hadVolume;
        private bool ownsFixture;
        private float previousTimeScale;
        [UnitySetUp] public IEnumerator SetUp() {
            var fixture = AudioSettings.Load();
            Assert.That(fixture, Is.Not.Null, "Prepare the isolated Audio fixture before running playback tests.");
            Assert.That(fixture.data.sfx.Count, Is.EqualTo(1), "Existing project settings were preserved.");
            Assert.That(fixture.data.sfx[0].guid, Is.EqualTo("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"));
            Assert.That(fixture.data.sfx[0].key, Is.EqualTo("Click"));
#if UNITY_EDITOR
            Assert.That(System.IO.File.Exists("Assets/AudioVerification/AudioPackageAcceptance.txt") &&
                System.IO.File.ReadAllText("Assets/AudioVerification/AudioPackageAcceptance.txt") == "RiseOn Audio isolated acceptance fixture", Is.True,
                "Run playback tests only in the isolated acceptance project.");
#endif
            hadVolume = PlayerPrefs.HasKey(AudioManager.PrefsKey);
            savedVolume = PlayerPrefs.GetString(AudioManager.PrefsKey, "");
            previousTimeScale = Time.timeScale; ownsFixture = true;
            AudioSdk.Shutdown();
            PlayerPrefs.DeleteKey(AudioManager.PrefsKey);
            settings = UnityEngine.Object.Instantiate(fixture); settings.data.maximum = 3; settings.data.preallocated = 1; settings.data.musicFade = 0.1f;
            settings.data.sfx.Clear(); settings.data.music.Clear(); settings.data.saveVolume = true;
            settings.data.defaults = new SfxOptions { Cooldown = 0f }; settings.data.defaultMusic = default;
            first = AudioClip.Create("A", 441000, 1, 44100, false); second = AudioClip.Create("B", 441000, 1, 44100, false);
            listener = new GameObject("Audio test listener"); listener.AddComponent<AudioListener>();
            var host = new GameObject("Audio test"); manager = host.AddComponent<AudioManager>(); AudioSdk.manager = manager; manager.Initialize(settings);
            yield return null; manager.FinishBoot(null);
        }
        [UnityTearDown] public IEnumerator TearDown() {
            if (!ownsFixture) yield break;
            Time.timeScale = previousTimeScale; AudioSdk.Shutdown();
            if (hadVolume) PlayerPrefs.SetString(AudioManager.PrefsKey, savedVolume);
            else PlayerPrefs.DeleteKey(AudioManager.PrefsKey);
            ownsFixture = false;
            UnityEngine.Object.Destroy(settings); UnityEngine.Object.Destroy(first); UnityEngine.Object.Destroy(second); UnityEngine.Object.Destroy(listener); yield return null;
        }

#if UNITY_EDITOR
        [Test] public void RuntimePreviewOfAnExistingGameLoopCannotStopIt() {
            var gameLoop=AudioSdk.PlaySfx(first,new SfxOptions{Loop=true}).Handle;
            var window=ScriptableObject.CreateInstance<AudioPreviewTestWindow>();
            try {
                var status=RiseOn.Audio.Editor.AudioPreview.Play(window,new Sfx(first,new SfxOptions{Loop=true}));
                Assert.That(status,Is.EqualTo(PlayCode.AlreadyPlaying));
                RiseOn.Audio.Editor.AudioPreview.Stop(window);Assert.That(manager.Active,Is.EqualTo(1));
                gameLoop.Stop();Assert.That(manager.Active,Is.Zero);
            }finally{RiseOn.Audio.Editor.AudioPreview.Stop(window);UnityEngine.Object.DestroyImmediate(window);}
        }
#endif

#if UNITY_EDITOR
        [UnityTest] public IEnumerator ClosingPlainInspectorPreviewPreservesGameVoicesAndMusic() {
            var asset = ScriptableObject.CreateInstance<LevelAssetFixture>();
            var host = new GameObject("Inspector preview"); host.SetActive(false);
            var component = host.AddComponent<LevelComponentFixture>(); var musicOverride = host.AddComponent<MusicOverride>();
            asset.sound = component.sound = new Sfx(second, new SfxOptions { Loop = true });
            asset.music = component.music = new Music(second);
            var gameLoop = AudioSdk.PlaySfx(first, new SfxOptions { Loop = true }).Handle;
            var gameMusic = AudioSdk.PushMusic(first);
            try {
                foreach (var owner in new UnityEngine.Object[] { asset, component, musicOverride }) {
                    using var data = new UnityEditor.SerializedObject(owner);
                    foreach (string field in owner == musicOverride ? new[] { "music" } : new[] { "sound", "music" }) {
                        var property = data.FindProperty(field);
                        if (owner == musicOverride) { property.FindPropertyRelative("resource").objectReferenceValue = second; data.ApplyModifiedPropertiesWithoutUndo(); }
                        var window = ScriptableObject.CreateInstance<AudioPreviewTestWindow>();
                        try {
                            RiseOn.Audio.Editor.SoundDrawer.Preview(window, property);
                            Assert.That(RiseOn.Audio.Editor.AudioPreview.Count, Is.EqualTo(1));
                            Assert.That(field is "sound" ? manager.Active : manager.MusicCount, Is.EqualTo(2));
                        } finally { UnityEngine.Object.DestroyImmediate(window); }
                        yield return null;
                        Assert.That(RiseOn.Audio.Editor.AudioPreview.Count, Is.Zero);
                        Assert.That(manager.Active, Is.EqualTo(1)); Assert.That(manager.MusicCount, Is.EqualTo(1));
                    }
                }
            } finally { RiseOn.Audio.Editor.AudioPreview.StopAll(); gameLoop.Stop(); gameMusic.Dispose(); UnityEngine.Object.DestroyImmediate(asset); UnityEngine.Object.DestroyImmediate(host); }
        }
#endif
        [Test] public void LevelArcUsesTheSameEffectiveLoopRulesAtRuntime() {
            var manual = Resources.Load<AudioResource>("AudioTests/Manual"); Assert.That(manual, Is.Not.Null);
            var sound = new Sfx(manual);
            manager.config.defaults = new SfxOptions { Loop = true };
            Assert.That(Assert.Throws<ArgumentException>(() => AudioSdk.PlaySfx(sound)).Message, Does.Contain("effective Loop=false"));
            manager.config.defaults = new SfxOptions { Loop = false };
            var result = AudioSdk.PlaySfx(sound); Assert.That(result.Code, Is.EqualTo(PlayCode.Accepted)); result.Handle.Stop();
            Assert.That(Assert.Throws<ArgumentException>(() => AudioSdk.PlaySfx(new Sfx(manual, new SfxOptions { Loop = false }))).Message, Does.Contain("Loop override"));
        }
        [UnityTest] public IEnumerator NativeArcResourcesKeepOwnershipAcrossPauseAndUseTheirOwnLooping() {
            var manual=Resources.Load<AudioResource>("AudioTests/Manual");var playlist=Resources.Load<AudioResource>("AudioTests/Playlist");
            Assert.That(manual,Is.Not.Null,"Run AudioTestSetup.Prepare in the isolated project.");Assert.That(playlist,Is.Not.Null);
            var effect=AudioSdk.PlaySfx(manual,new SfxOptions{Cooldown=1f});Assert.That(effect.Code,Is.EqualTo(PlayCode.Accepted));
            Assert.That(AudioSdk.PlaySfx(manual,new SfxOptions{Cooldown=1f}).Code,Is.EqualTo(PlayCode.Cooldown));
            Assert.Throws<ArgumentException>(()=>AudioSdk.PlaySfx(manual,new SfxOptions{Loop=false}));
            var pause=IAudioPauseHandler.Pause();var song=AudioSdk.PushMusic(playlist);
            try {
                manager.Tick(2);yield return null;Assert.That(manager.Active,Is.EqualTo(1));
                var sources=manager.GetComponentsInChildren<AudioSource>();
                Assert.That(sources.Where(source=>source.resource).All(source=>!source.loop&&!source.isPlaying),Is.True);
                pause.Dispose();manager.Tick(0.2f);Assert.That(sources.Any(source=>source.resource==playlist),Is.True);
                effect.Handle.Stop();song.Dispose();manager.Tick(1.1f);Assert.That(sources.All(source=>source.resource==null),Is.True);
                var natural=AudioSdk.PlaySfx(manual,new SfxOptions{Cooldown=0f});Assert.That(natural.Code,Is.EqualTo(PlayCode.Accepted));
                double until=Time.realtimeSinceStartupAsDouble+3;
                while(manager.Active>0&&Time.realtimeSinceStartupAsDouble<until)yield return null;
                Assert.That(manager.Active,Is.Zero,"A Manual ARC one-shot must return its voice after the native clip finishes.");
            }finally{pause.Dispose();effect.Handle.Stop();song.Dispose();}
        }

#if UNITY_EDITOR
        [UnityTest] public IEnumerator EditorToolbarPauseDoesNotAdvanceDelayOrReclaimAStartingVoice() {
            using var lifetime=new CancellationTokenSource();var pending=AudioSdk.PlaySfxDelayedAsync(second,0.2f,lifetime.Token);
            var shortClip=AudioClip.Create("Editor pause voice",2205,1,44100,false);var voice=AudioSdk.PlaySfx(shortClip).Handle;
            double until=UnityEditor.EditorApplication.timeSinceStartup+0.25;
            UnityEditor.EditorApplication.CallbackFunction resume=null;
            resume=()=>{if(UnityEditor.EditorApplication.timeSinceStartup<until)return;UnityEditor.EditorApplication.update-=resume;UnityEditor.EditorApplication.isPaused=false;};
            try {
                UnityEditor.EditorApplication.update+=resume;UnityEditor.EditorApplication.isPaused=true;yield return null;
                Assert.That(pending.Status.IsCompleted(),Is.False);Assert.That(manager.Active,Is.EqualTo(1));
            }finally{
                UnityEditor.EditorApplication.update-=resume;UnityEditor.EditorApplication.isPaused=false;lifetime.Cancel();voice.Stop();UnityEngine.Object.Destroy(shortClip);
            }
        }
#endif
        [Test] public void PoolGrowsToCapDropsAndNeverShrinks() {
            Assert.That(manager.Created, Is.EqualTo(1));
            for (var i = 0; i < 3; i++) Assert.That(AudioSdk.PlaySfx(first).Code, Is.EqualTo(PlayCode.Accepted));
            Assert.That(manager.Created, Is.EqualTo(3)); Assert.That(AudioSdk.PlaySfx(first).Code, Is.EqualTo(PlayCode.VoiceLimit));
            AudioSdk.StopSfx(first); Assert.That(manager.Active, Is.Zero); Assert.That(manager.Created, Is.EqualTo(3)); Assert.That(manager.GetComponentsInChildren<AudioSource>().Length, Is.EqualTo(5));
        }
        [Test] public void SilentLoopChangesInPlaceWithoutReplayingOrChangingOtherVoices() {
            var loop = AudioSdk.PlaySfx(first, new SfxOptions { Loop = true, Gain = 0f }).Handle;
            var other = AudioSdk.PlaySfx(second).Handle;
            var sources = manager.GetComponentsInChildren<AudioSource>();
            var source = sources.Single(s => s.resource == first);
            var neighbour = sources.Single(s => s.resource == second);
            Assert.That(loop.IsActive && source.loop && source.volume == 0f, Is.True);
            source.timeSamples = 22050;
            Assert.That(loop.SetGain(.45f) && loop.SetPitch(1.15f), Is.True);
            Assert.That(source.timeSamples, Is.GreaterThanOrEqualTo(22050));
            Assert.That(source.volume, Is.EqualTo(.45f).Within(.0001f));
            Assert.That(source.pitch, Is.EqualTo(1.15f).Within(.0001f));
            Assert.That(neighbour.volume, Is.EqualTo(1f));
            Assert.That(neighbour.pitch, Is.EqualTo(1f));
            Assert.That(manager.Active, Is.EqualTo(2));
            Assert.That(AudioSdk.PlaySfx(first, new SfxOptions { Loop = true }).Code, Is.EqualTo(PlayCode.AlreadyPlaying));
            Assert.That(loop.SetGain(0), Is.True);
            Assert.That(loop.IsActive, Is.True);
            loop.Stop(); other.Stop();
        }
        [Test] public void StaleHandleCannotRetuneReplacementAndInvalidValuesLeaveCurrentVoiceAlone() {
            var old = AudioSdk.PlaySfx(first).Handle;
            old.Stop();
            var next = AudioSdk.PlaySfx(second).Handle;
            var source = manager.GetComponentsInChildren<AudioSource>().Single(s => s.resource == second);
            Assert.That(old.IsActive || old.SetGain(.1f) || old.SetPitch(.2f), Is.False);
            Assert.That(default(SfxHandle).SetGain(.1f), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => next.SetPitch(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => next.SetGain(float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => next.SetPitch(float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => next.SetGain(1.1f));
            Assert.That(source.pitch, Is.EqualTo(1f));
            Assert.That(source.volume, Is.EqualTo(1f));
            AudioSdk.Shutdown();
            Assert.That(next.IsActive || next.SetGain(.2f) || next.SetPitch(.8f), Is.False);
        }
        [Test] public void StaleAndCopiedHandleCannotStopReusedSlot() {
            var old = AudioSdk.PlaySfx(first).Handle; old.Stop(); old.Stop(); var next = AudioSdk.PlaySfx(second).Handle; old.Stop(); Assert.That(manager.Active, Is.EqualTo(1)); next.Stop(); Assert.That(manager.Active, Is.Zero); default(SfxHandle).Stop();
        }
        [Test] public void StealOldestProtectsLoopsAndInvalidatesVictim() {
            manager.config.overflow = OverflowPolicy.StealOldest;
            var loop = AudioSdk.PlaySfx(first, new SfxOptions { Loop = true }); var victim = AudioSdk.PlaySfx(second).Handle; AudioSdk.PlaySfx(second);
            Assert.That(AudioSdk.PlaySfx(second).Code, Is.EqualTo(PlayCode.Accepted)); Assert.That(manager.Steals, Is.EqualTo(1));
            victim.Stop(); Assert.That(manager.Active, Is.EqualTo(3));
            Assert.That(AudioSdk.PlaySfx(first, new SfxOptions { Loop = true }).Code, Is.EqualTo(PlayCode.AlreadyPlaying)); loop.Handle.Stop(); Assert.That(manager.Active, Is.EqualTo(2));
        }
        [Test] public void AllLoopVoicesRejectStealing() {
            manager.config.maximum = 2; manager.config.overflow = OverflowPolicy.StealOldest;
            AudioSdk.PlaySfx(first, new SfxOptions { Loop = true }); AudioSdk.PlaySfx(second, new SfxOptions { Loop = true });
            Assert.That(AudioSdk.PlaySfx(first).Code, Is.EqualTo(PlayCode.VoiceLimit)); Assert.That(manager.Steals, Is.Zero);
        }
        [Test] public void KeyAndResourceShareCooldownAndStopIdentity() {
            var key = new SfxKey("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"); manager.config.sfx.Add(new SfxEntry { guid = key.Guid, key = "Click", sound = new Sfx(first) });
            Assert.That(AudioSdk.PlaySfx(key, new SfxOptions { Cooldown = 1f }).Code, Is.EqualTo(PlayCode.Accepted));
            Assert.That(AudioSdk.PlaySfx(new Sfx(first), new SfxOptions { Cooldown = 1f }).Code, Is.EqualTo(PlayCode.Cooldown));
            Assert.That(AudioSdk.PlaySfx(first, new SfxOptions { Cooldown = 0f }).Code, Is.EqualTo(PlayCode.Accepted));
            AudioSdk.StopSfx(key); Assert.That(manager.Active, Is.Zero);
        }
        [Test] public void VolumeZeroDropsOneShotsButPreservesLoopsAndMusic() {
            AudioSdk.SetVolume(AudioGroup.Master, 0); Assert.That(AudioSdk.PlaySfx(first).Code, Is.EqualTo(PlayCode.Muted));
            Assert.That(AudioSdk.PlaySfx(first, new SfxOptions { Loop = true }).Code, Is.EqualTo(PlayCode.Accepted));
            using var music = AudioSdk.PushMusic(second); manager.Tick(0.2f);
            Assert.That(manager.GetComponentsInChildren<AudioSource>().Where(source => source.resource).All(source => source.mute), Is.True);
            AudioSdk.SetVolume(AudioGroup.Music, 0); AudioSdk.SetVolume(AudioGroup.Master, 1);
            Assert.That(manager.GetComponentsInChildren<AudioSource>().Where(source => source.resource == second).All(source => source.mute), Is.True);
            Assert.That(manager.Active, Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator PauseFreezesVoiceFadeAndDelayWhileStopStillWorks() {
            using var token = new CancellationTokenSource(); var delayed = AudioSdk.PlaySfxDelayedAsync(second, 0.15f, token.Token);
            var voice = AudioSdk.PlaySfx(first, new SfxOptions { Loop = true }).Handle; using var music = AudioSdk.PushMusic(second); manager.Tick(0.03f);
            var sources = manager.GetComponentsInChildren<AudioSource>(); var musicSource = sources.First(source => source.resource == second); float gain = musicSource.volume;
            bool savedListener = AudioListener.pause;
            var outer = IAudioPauseHandler.Pause(); var inner = IAudioPauseHandler.Pause();
            manager.Tick(2); yield return null;
            Assert.That(delayed.Status.IsCompleted(), Is.False); Assert.That(musicSource.volume, Is.EqualTo(gain)); Assert.That(manager.Active, Is.EqualTo(1)); Assert.That(AudioListener.pause, Is.EqualTo(savedListener));
            voice.Stop(); outer.Dispose(); manager.Tick(2); Assert.That(delayed.Status.IsCompleted(), Is.False); inner.Dispose(); inner.Dispose(); manager.Tick(0.2f);
            yield return null; Assert.That(delayed.GetAwaiter().GetResult().Code, Is.EqualTo(PlayCode.Accepted));
        }

        [UnityTest] public IEnumerator AStartingOneShotKeepsItsSlotAcrossALongerPause() {
            var clip=AudioClip.Create("Short starting voice",2205,1,44100,false);
            try {
                var result=AudioSdk.PlaySfx(clip);Assert.That(result.Code,Is.EqualTo(PlayCode.Accepted));
                var pause=IAudioPauseHandler.Pause();
                try { yield return new WaitForSecondsRealtime(0.15f);Assert.That(manager.Active,Is.EqualTo(1)); }
                finally { pause.Dispose(); }
                manager.Tick(0);Assert.That(manager.Active,Is.EqualTo(1));result.Handle.Stop();Assert.That(manager.Active,Is.Zero);
            }finally{UnityEngine.Object.Destroy(clip);}
        }
        [Test] public void PauseAdmissionQueuesVoicesUntilLastRelease() {
            using var pause = IAudioPauseHandler.Pause(); var play = AudioSdk.PlaySfx(first); Assert.That(play.Code, Is.EqualTo(PlayCode.Accepted));
            Assert.That(manager.GetComponentsInChildren<AudioSource>().Where(source => source.resource == first).All(source => !source.isPlaying), Is.True); play.Handle.Stop(); Assert.That(manager.Active, Is.Zero);
        }
        [UnityTest] public IEnumerator HundredDelaysCancelAndReleaseWhilePaused() {
            using var pause = IAudioPauseHandler.Pause(); using var token = new CancellationTokenSource();
            var tasks = Enumerable.Range(0, 100).Select(_ => AudioSdk.PlaySfxDelayedAsync(first, 30, token.Token)).ToArray();
            Assert.That(manager.PendingCount, Is.EqualTo(3)); Assert.That(tasks.Count(task => task.Status.IsCompletedSuccessfully() && task.GetAwaiter().GetResult().Code is PlayCode.PendingLimit), Is.EqualTo(97));
            var cancel = Task.Run(() => token.Cancel()); while (!cancel.IsCompleted) yield return null; manager.Tick(0);
            Assert.That(manager.PendingCount, Is.Zero); Assert.That(tasks.Take(3).All(task => task.Status == UniTaskStatus.Canceled), Is.True); Assert.That(manager.Active, Is.Zero);
        }
        [Test] public void StopResourceCancelsPendingAndTokenAfterAdmissionDoesNotStopVoice() {
            using var lifetime = new CancellationTokenSource(); var task = AudioSdk.PlaySfxDelayedAsync(first, 2, lifetime.Token); AudioSdk.StopSfx(first); Assert.That(task.Status == UniTaskStatus.Canceled); Assert.That(manager.PendingCount, Is.Zero);
            var admitted = AudioSdk.PlaySfxDelayedAsync(second, 0, lifetime.Token); manager.Tick(0); Assert.That(admitted.GetAwaiter().GetResult().Code, Is.EqualTo(PlayCode.Accepted)); lifetime.Cancel(); manager.Tick(0); Assert.That(manager.Active, Is.EqualTo(1));
            Assert.Throws<ArgumentException>(() => AudioSdk.PlaySfxDelayedAsync(first, 1, default));
        }
        [Test] public void MusicPushPopRestartsOnlyWhenTopChangesAndUsesTwoSources() {
            var a = AudioSdk.PushMusic(first); manager.Tick(0.2f); var b = AudioSdk.PushMusic(second); manager.Tick(0.03f);
            var c = AudioSdk.PushMusic(first); a.Dispose(); Assert.That(manager.MusicCount, Is.EqualTo(2));
            Assert.That(manager.GetComponentsInChildren<AudioSource>().Count(source => source.outputAudioMixerGroup.name is "Music"), Is.EqualTo(2));
            manager.Tick(0.2f); b.Dispose(); Assert.That(manager.MusicCount, Is.EqualTo(1)); c.Dispose(); c.Dispose(); manager.Tick(0.2f);
            Assert.That(manager.MusicCount, Is.Zero); Assert.That(manager.GetComponentsInChildren<AudioSource>().All(source => source.resource == null), Is.True);
        }
        [Test] public void BackgroundChangesBelowOverrideAndPitchSurvivesPushPop() {
            manager.SetBackground(new Music(first)); using var top = AudioSdk.PushMusic(second); manager.SetBackground(new Music(second));
            AudioSdk.SetMusicPitch(1.5f); top.Dispose(); manager.Tick(0.2f);
            var sources = manager.GetComponentsInChildren<AudioSource>().Where(source => source.outputAudioMixerGroup.name is "Music").ToArray();
            Assert.That(sources.All(source => source.pitch == 1.5f)); Assert.That(sources.Single(source => source.resource).resource, Is.EqualTo(second));
        }
        [UnityTest] public IEnumerator MusicOverrideEnableDisableDestroyOwnsExactlyOneEntry() {
            var gameObject = new GameObject("Override"); gameObject.SetActive(false); var component = gameObject.AddComponent<MusicOverride>();
#if UNITY_EDITOR
            var serialized = new UnityEditor.SerializedObject(component); serialized.FindProperty("music.resource").objectReferenceValue = first; serialized.ApplyModifiedPropertiesWithoutUndo();
#endif
            gameObject.SetActive(true); Assert.That(manager.MusicCount, Is.EqualTo(1)); gameObject.SetActive(false); Assert.That(manager.MusicCount, Is.Zero);
            gameObject.SetActive(true); Assert.That(manager.MusicCount, Is.EqualTo(1)); UnityEngine.Object.Destroy(gameObject); yield return null; Assert.That(manager.MusicCount, Is.Zero);
        }
        [Test] public void SettingsChangedIsAtomicAndSuppressesDuplicates() {
            int count = 0; Action<AudioSettingsSnapshot> counter = _ => ++count; AudioSdk.SettingsChanged += counter;
            try {
                Assert.That(count, Is.Zero);
                var next = AudioSettingsSnapshot.Default; next.Master = 0.5f; next.Music = 0; AudioSdk.ApplySettings(next); Assert.That(count, Is.EqualTo(1)); AudioSdk.ApplySettings(next); Assert.That(count, Is.EqualTo(1));
                next.Sfx = float.NaN; Assert.Throws<ArgumentOutOfRangeException>(() => AudioSdk.ApplySettings(next)); Assert.That(AudioSdk.GetVolume(AudioGroup.Master), Is.EqualTo(0.5f)); Assert.That(count, Is.EqualTo(1));
            } finally { AudioSdk.SettingsChanged -= counter; }
        }
        [Test] public void SavingWaitsForGestureEndAndDisabledSavingNeverTouchesPrefs() {
            AudioSdk.SetVolume(AudioGroup.Master, 0.3f); Assert.That(PlayerPrefs.HasKey(AudioManager.PrefsKey), Is.False); AudioSdk.SaveSettings(); Assert.That(PlayerPrefs.HasKey(AudioManager.PrefsKey));
            string saved = PlayerPrefs.GetString(AudioManager.PrefsKey); manager.config.saveVolume = false; AudioSdk.SetVolume(AudioGroup.Master, 0.9f); AudioSdk.SaveSettings(); Assert.That(PlayerPrefs.GetString(AudioManager.PrefsKey), Is.EqualTo(saved));
        }

        [Test] public void DamagedOwnedSlotFailsWithoutCreatingAReplacement() {
            var owned = manager.GetComponentsInChildren<AudioSource>().First(source => source.outputAudioMixerGroup.name is "Sfx");
            UnityEngine.Object.DestroyImmediate(owned); int count=manager.Created;
            Assert.Throws<InvalidOperationException>(() => AudioSdk.PlaySfx(first));Assert.That(manager.Created, Is.EqualTo(count));
        }
        [UnityTest] public IEnumerator AdditiveUnloadRemovesOnlyItsMusicOverride() {
            var lower=UnityEngine.SceneManagement.SceneManager.CreateScene("Audio lower");var upper=UnityEngine.SceneManagement.SceneManager.CreateScene("Audio upper");
            var a=new GameObject("Lower override");var b=new GameObject("Upper override");a.SetActive(false);b.SetActive(false);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(a,lower);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(b,upper);
            var ac=a.AddComponent<MusicOverride>();var bc=b.AddComponent<MusicOverride>();
#if UNITY_EDITOR
            var serializedA=new UnityEditor.SerializedObject(ac);serializedA.FindProperty("music.resource").objectReferenceValue=first;serializedA.ApplyModifiedPropertiesWithoutUndo();
            var serializedB=new UnityEditor.SerializedObject(bc);serializedB.FindProperty("music.resource").objectReferenceValue=second;serializedB.ApplyModifiedPropertiesWithoutUndo();
#endif
            a.SetActive(true);b.SetActive(true);manager.Tick(0.2f);Assert.That(manager.MusicCount,Is.EqualTo(2));
            yield return UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(lower);Assert.That(manager.MusicCount,Is.EqualTo(1));
            Assert.That(manager.GetComponentsInChildren<AudioSource>().Single(source=>source.resource).resource,Is.EqualTo(second));
            yield return UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(upper);Assert.That(manager.MusicCount,Is.Zero);
        }
        [Test] public void ShutdownCancelsPendingAndInvalidatesOldSessionHandles() {
            using var lifetime = new CancellationTokenSource(); var delayed = AudioSdk.PlaySfxDelayedAsync(first, 30, lifetime.Token); var voice = AudioSdk.PlaySfx(first).Handle; var music = AudioSdk.PushMusic(second);
            AudioSdk.Shutdown(); Assert.That(delayed.Status == UniTaskStatus.Canceled); Assert.That(AudioSdk.IsReady, Is.False); Assert.DoesNotThrow(() => voice.Stop()); Assert.DoesNotThrow(() => music.Dispose()); Assert.Throws<InvalidOperationException>(() => AudioSdk.PlaySfx(first));
        }

        [UnityTest] public IEnumerator BootLoadsZeroVolumeBeforeAcceptingTheFirstSound() {
            var zero=AudioSettingsSnapshot.Default;zero.Master=0;
            PlayerPrefs.SetString(AudioManager.PrefsKey,JsonUtility.ToJson(zero));AudioSdk.Shutdown();
            // The old manager had no dirty edits, so its shutdown does not overwrite the fixture snapshot.
            using var harness=new BootHarness(null,AudioSdk.Boot);harness.Start();
            for(int frame=0;frame<60&&!harness.Completed.IsCompleted;frame++){harness.Tick();yield return null;}
            Assert.That(harness.Completed.IsCompleted,Is.True,string.Join(";",harness.Snapshot.Errors));
            Assert.That(AudioSdk.GetVolume(AudioGroup.Master),Is.Zero);Assert.That(AudioSdk.PlaySfx(first).Code,Is.EqualTo(PlayCode.Muted));
        }
        [Test] public void DisabledPersistenceRequiresAnInitialSnapshotAndDoesNotReadPrefs() {
            manager.Shutdown();UnityEngine.Object.DestroyImmediate(manager.gameObject);
            PlayerPrefs.SetString(AudioManager.PrefsKey,"invalid prefs must not be read");settings.data.saveVolume=false;
            var host=new GameObject("Audio custom persistence");manager=host.AddComponent<AudioManager>();AudioSdk.manager=manager;manager.Initialize(settings);manager.started=true;
            Assert.Throws<InvalidOperationException>(()=>manager.FinishBoot(null));
            var initial=AudioSettingsSnapshot.Default;initial.Music=0;manager.FinishBoot(initial);
            Assert.That(AudioSdk.GetVolume(AudioGroup.Music),Is.Zero);AudioSdk.SetVolume(AudioGroup.Sfx,0.3f);AudioSdk.SaveSettings();Assert.That(PlayerPrefs.GetString(AudioManager.PrefsKey),Is.EqualTo("invalid prefs must not be read"));
        }
        [Test] public void AudioWithoutAUsableSetupStaysSilentAndKeepsVolumes() {
            AudioSdk.Shutdown(); AudioSdk.TurnOff();
            try {
                float heard = -1; Action<AudioSettingsSnapshot> listener = value => heard = value.Sfx; AudioSdk.SettingsChanged += listener;
                Assert.That(AudioSdk.IsReady, Is.False);
                Assert.That(AudioSdk.PlaySfx(first).Code, Is.EqualTo(PlayCode.NotConfigured));
                Assert.That(AudioSdk.PlaySfxDelayedAsync(first, 1, CancellationToken.None).GetAwaiter().GetResult().Code, Is.EqualTo(PlayCode.NotConfigured));
                Assert.DoesNotThrow(() => { AudioSdk.StopSfx(first); AudioSdk.PushMusic(first).Dispose(); AudioSdk.SetMusicPitch(1); AudioSdk.SaveSettings(); });
                AudioSdk.SetVolume(AudioGroup.Sfx, 0.25f);
                Assert.That(AudioSdk.GetVolume(AudioGroup.Sfx), Is.EqualTo(0.25f)); Assert.That(heard, Is.EqualTo(0.25f));
                AudioSdk.SettingsChanged -= listener;
            } finally { AudioSdk.Shutdown(); }
        }
        [UnityTest] public IEnumerator BootUsesRealStartAndReadsPauseBeforeAutoMusic() {
            AudioSdk.Shutdown(); using var pause = IAudioPauseHandler.Pause(); using var harness = new BootHarness(null, AudioSdk.Boot);
            int notifications = 0; Action counter = () => ++notifications; AudioSdk.ManagerReady += counter;
            harness.Start(); for (int frame = 0; frame < 90 && !harness.Completed.IsCompleted; frame++) { harness.Tick(); yield return null; }
            Assert.That(harness.Completed.IsCompleted, Is.True); Assert.That(AudioSdk.IsReady, Is.True); Assert.That(AudioSdk.manager.started, Is.True); Assert.That(notifications, Is.EqualTo(1));
            Assert.That(AudioSdk.PlaySfx(first).Code, Is.EqualTo(PlayCode.Accepted)); Assert.That(AudioSdk.manager.GetComponentsInChildren<AudioSource>().Where(source => source.resource).All(source => !source.isPlaying), Is.True);
            AudioSdk.ManagerReady -= counter;
        }
    }
}
#if UNITY_EDITOR
namespace RiseOn.Audio.Tests { internal sealed class AudioPreviewTestWindow : UnityEditor.EditorWindow { } }
#endif