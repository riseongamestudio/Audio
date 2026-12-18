﻿﻿using RiseOn.Core.Pause;
namespace RiseOn.Audio {
    internal sealed class AudioPauseHandler : IAudioPauseHandler {
        void IAudioPauseHandler.OnPause() { if (AudioSdk.manager) AudioSdk.manager.PauseVoices(); }
        void IAudioPauseHandler.OnResume() { if (AudioSdk.manager) AudioSdk.manager.ResumeVoices(); }
    }
}