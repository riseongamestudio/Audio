using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using RiseOn.Bootstrap;
using UnityEngine;
namespace RiseOn.Audio {
    public sealed class AudioBootStep : BootStep {
        public override BootStepSettings CreateDefaults() { var settings = new BootStepSettings { Options = new BootFailureOptions { Title = "Can't load the sound", Message = "Try again, or play without sound.", ContinueFromAttempt = 1 } }; settings.Stages.Add(new BootStageSettings("Initialize", "Preparing audio")); return settings; }
        public override bool CanRetry => true;
        public override void Declare(BootDeclaration declaration) { declaration.Stages<AudioStage>(); }
        public override async UniTask<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
            AudioSdk.Shutdown();
            context.Begin(AudioStage.Initialize);
            string problem = AudioSettings.Problem();
            if (problem != null) {
                // In the Editor PlayCheck reports this once. The build validator keeps it out of players, so there it is a real fault.
                if (!Application.isEditor) UnityEngine.Debug.LogError("Audio is off: " + problem);
                AudioSdk.TurnOff(); return BootResult.NotApplicable(problem, postcondition: true);
            }
            try {
                token.ThrowIfCancellationRequested();
                var settings = AudioSettings.Load();
                var host = new GameObject("RiseOn Audio"); UnityEngine.Object.DontDestroyOnLoad(host);
                var runner = host.AddComponent<AudioManager>(); AudioSdk.manager = runner;
                runner.Initialize(settings);
                // Start confirms Unity's mixer write boundary, independent of the boot caller's phase.
                while (!runner.started) { token.ThrowIfCancellationRequested(); await context.NextFrameAsync(token); }
                token.ThrowIfCancellationRequested();
                runner.FinishBoot(AudioSdk.Initial);
                AudioSdk.NotifyReady(); context.Progress(1);
                return BootResult.Succeeded();
            } catch (OperationCanceledException) { AudioSdk.Shutdown(); throw; }
            catch (Exception error) {
                AudioSdk.Shutdown();
                return BootResult.Failed(new BootFailure("Audio", "Initialization", "Boot", "Audio setup failed", error.Message, exception: error));
            }
        }
    }
}