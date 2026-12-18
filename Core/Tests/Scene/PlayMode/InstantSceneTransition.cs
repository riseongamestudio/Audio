﻿﻿using System.Threading;
using System.Threading.Tasks;
using RiseOn.Scene;

namespace RiseOn.Audio.Scene.Tests {
    internal sealed class InstantSceneTransition : SceneTransition {
        private bool covered;
        public override SceneTransitionKind Kind => SceneTransitionKind.Cover;
        public override bool IsCovered => covered;
        public override Task ExitAsync(SceneContext context, CancellationToken token) { covered = true; return Task.CompletedTask; }
        public override Task EnterAsync(SceneContext context, CancellationToken token) { covered = false; return Task.CompletedTask; }
    }
}