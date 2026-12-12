using System;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>Makes <see cref="TestWindow"/>s of one id and kind.</summary>
    public sealed class TestWindowFactory : IWindowFactory
    {
        private readonly WindowKind _kind;

        public TestWindowFactory(WindowId id, WindowKind kind)
        {
            Id = id;
            _kind = kind;
        }

        public WindowId Id { get; }

        /// <summary>Set to make <see cref="Create"/> throw it.</summary>
        public Exception? Failure { get; set; }

        /// <summary>Set to make <see cref="Prepare"/> throw it.</summary>
        public Exception? PrepareFailure { get; set; }

        /// <summary>How many views were prepared: made, as each opening doesn't.</summary>
        public int Prepares { get; private set; }

        /// <summary>The view prepared last.</summary>
        public WindowView? Prepared { get; private set; }

        public void Prepare(WindowView view)
        {
            if (PrepareFailure != null)
            {
                throw PrepareFailure;
            }

            Prepares++;
            Prepared = view;
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            if (Failure != null)
            {
                throw Failure;
            }

            return new TestWindow(Id, _kind, view, character, windows);
        }
    }
}
