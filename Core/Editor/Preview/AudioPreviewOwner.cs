﻿﻿using System;

namespace RiseOn.Audio.Editor {
    /// <summary>Owns drawer previews created while a settings page is drawing.</summary>
    public sealed class AudioPreviewOwner {
        internal static AudioPreviewOwner current;

        /// <summary>Binds this owner until the returned drawing scope is disposed.</summary>
        public IDisposable Bind() { return new Binding(this); }

        /// <summary>Stops only this owner's sessions. The owner can be bound again.</summary>
        public void Stop() { AudioPreview.Stop(this); }

        private sealed class Binding : IDisposable {
            private readonly AudioPreviewOwner previous;
            private bool disposed;

            internal Binding(AudioPreviewOwner owner) { previous = current; current = owner; }

            public void Dispose() {
                if (disposed) return;
                disposed = true;
                current = previous;
            }
        }
    }
}