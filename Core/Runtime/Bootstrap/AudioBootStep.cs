using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RiseOn.Bootstrapper;
using UnityEngine;
namespace RiseOn.Audio {
    public sealed class AudioBootStep : BootStep {
        #if UNITY_EDITOR
        internal static Func<(BootStepSettings Settings, UnityEngine.Object Owner)> editorSettings;
#endif
        public override BootStepSettings Settings {
            get {
#if UNITY_EDITOR
                if (!Application.isPlaying && editorSettings != null) return editorSettings().Settings;
#endif
                return AudioSettings.Load().data.boot;
            }
        }
        public override UnityEngine.Object SettingsOwner {
            get {
#if UNITY_EDITOR
                if (!Application.isPlaying && editorSettings != null) return editorSettings().Owner;
#endif
                return AudioSettings.Load();
            }
        }
        public override bool CanRetry => true;
        public override void Declare(BootDeclaration declaration) { declaration.Stages<AudioStage>(); }
        public override IEnumerable<string> Validate() {
            string issue = null;
            try { AudioSettings.Load().data.Validate(); } catch (Exception error) { issue = error.Message; }
            if (issue != null) yield return issue;
        }
        public override async Task<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
            AudioSdk.Shutdown();
            context.Begin(AudioStage.Initialize);
            try {
                token.ThrowIfCancellationRequested();
                var settings = AudioSettings.Load(); settings.data.Validate();
                var host = new GameObject("RiseOn Audio"); UnityEngine.Object.DontDestroyOnLoad(host);
                var runner = host.AddComponent<AudioManager>(); AudioSdk.manager = runner;
                runner.Initialize(settings);
                // Start confirms Unity's mixer write boundary, independent of the boot caller's phase.
                while (!runner.started) { token.ThrowIfCancellationRequested(); await context.NextFrame(token); }
                token.ThrowIfCancellationRequested();
                runner.FinishBoot(AudioSdk.Initial);
                AudioSdk.NotifyReady(); context.Progress(1);
                return BootResult.Succeeded();
            } catch (OperationCanceledException) { AudioSdk.Shutdown(); throw; }
            catch (Exception error) {
                AudioSdk.Shutdown();
                return BootResult.Failed(new BootFailure("Audio", "Initialization", "Boot", "Audio setup failed", error.Message, new[] { BootAction.Retry }, exception: error));
            }
        }
    }
}