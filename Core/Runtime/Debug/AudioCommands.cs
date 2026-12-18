﻿﻿using System.Collections.Generic;
using System.Linq;
using RiseOn.Debug;
using UnityEngine;
namespace RiseOn.Audio {
    internal static partial class AudioCommands {
        private static readonly List<SfxHandle> sfx = new();
        private static readonly List<MusicHandle> music = new();
        private static DebugResult Available() { return AudioSdk.IsReady ? DebugResult.Success() : DebugResult.Unavailable("AudioBootStep has not finished."); }
        private static IReadOnlyList<DebugChoice<int>> Sounds() { return AudioSdk.IsReady ? AudioSdk.manager.config.sfx.Select((entry,index) => new DebugChoice<int>(entry.key,index)).ToArray() : System.Array.Empty<DebugChoice<int>>(); }
        private static IReadOnlyList<DebugChoice<int>> Songs() { return AudioSdk.IsReady ? AudioSdk.manager.config.music.Select((entry,index) => new DebugChoice<int>(entry.key,index)).ToArray() : System.Array.Empty<DebugChoice<int>>(); }
        [DebugAction("Show status", Category="Audio", Availability=nameof(Available))]
        private static DebugResult Status() { return DebugResult.Success(AudioSdk.manager.Inspect()); }
        [DebugAction("Play SFX", Category="Audio", Availability=nameof(Available))]
        private static DebugResult Play([DebugParameter(Choices=nameof(Sounds))] int sound) {
            var result=AudioSdk.PlaySfx(AudioSdk.manager.config.sfx[sound].sound);
            sfx.RemoveAll(handle => !handle.IsActive);
            if (result.Status is PlayStatus.Accepted) sfx.Add(result.Handle);
            return DebugResult.Success(result.Status.ToString());
        }
        [DebugAction("Stop SFX resource", Category="Audio", Availability=nameof(Available))]
        private static DebugResult Stop([DebugParameter(Choices=nameof(Sounds))] int sound) { AudioSdk.StopSfx(AudioSdk.manager.config.sfx[sound].sound); return DebugResult.Success(); }
        [DebugAction("Push music", Category="Audio", Availability=nameof(Available))]
        private static DebugResult Push([DebugParameter(Choices=nameof(Songs))] int song) { music.Add(AudioSdk.PushMusic(AudioSdk.manager.config.music[song].sound)); return DebugResult.Success("Debug music entries: "+music.Count); }
        [DebugAction("Dispose last debug music", Category="Audio", Availability=nameof(Available))]
        private static DebugResult DisposeMusic() { if (music.Count is 0) return DebugResult.Unavailable("No debug-owned music entry."); int last=music.Count-1; music[last].Dispose(); music.RemoveAt(last); return DebugResult.Success(); }
        [DebugAction("Set volume", Category="Audio", Availability=nameof(Available))]
        private static DebugResult Volume(AudioGroup group,float value01) { AudioSdk.SetVolume(group,value01); AudioSdk.SaveSettings(); return DebugResult.Success(); }
        [DebugAction("Stop debug handles", Category="Audio", Availability=nameof(Available))]
        private static DebugResult Clear() { ReleaseOwned(); return DebugResult.Success(); }
        private static void ReleaseOwned() {
            var sounds=sfx.ToArray();var songs=music.ToArray();sfx.Clear();music.Clear();
            var errors=new List<System.Exception>();
            foreach(var handle in sounds) { try { handle.Stop(); } catch(System.Exception error) { errors.Add(error); } }
            foreach(var handle in songs) { try { handle.Dispose(); } catch(System.Exception error) { errors.Add(error); } }
            if(errors.Count>0)throw new System.AggregateException("Could not release all debug-owned audio handles.",errors);
        }
        private static void PanelChanged() { if(!DebugToolsSdk.IsOpen) ReleaseOwned(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void ObservePanel() { DebugToolsSdk.StateChanged-=PanelChanged;DebugToolsSdk.StateChanged+=PanelChanged; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { sfx.Clear(); music.Clear(); }
    }
}