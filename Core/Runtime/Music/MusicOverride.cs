﻿﻿using UnityEngine;
namespace RiseOn.Audio {
    public class MusicOverride : MonoBehaviour {
        [SerializeField] private Music music;
        private MusicHandle handle;
        protected virtual void OnEnable() { handle = AudioSdk.PushMusic(music); }
        protected virtual void OnDisable() { handle.Dispose(); handle = default; }
        protected virtual void OnDestroy() { handle.Dispose(); handle = default; }
    }
}