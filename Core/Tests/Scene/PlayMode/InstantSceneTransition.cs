using System.Threading;
using Cysharp.Threading.Tasks;
using RiseOn.Scene;

namespace RiseOn.Audio.Scene.Tests {
    internal sealed class InstantSceneTransition : SceneTransition {
        private bool covered;
        public override SceneTransitionKind Kind => SceneTransitionKind.Cover;
        public override bool IsCovered => covered;
        public override UniTask CoverAsync(SceneContext context, CancellationToken token) { covered = true; return UniTask.CompletedTask; }
        public override UniTask RevealAsync(SceneContext context, CancellationToken token) { covered = false; return UniTask.CompletedTask; }
    }
}