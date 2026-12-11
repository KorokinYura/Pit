using System;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>A window that counts what the window layer asks of it and can act on it.</summary>
    public sealed class TestWindow : IWindow
    {
        public TestWindow(WindowId id, WindowKind kind, WindowView view, Entity character, IWindowOpener windows)
        {
            Id = id;
            Kind = kind;
            View = view;
            Character = character;
            Windows = windows;
        }

        public WindowId Id { get; }

        public WindowKind Kind { get; }

        public Entity Character { get; }

        public WindowView View { get; }

        public IWindowOpener Windows { get; }

        /// <summary>What the window does when it is refreshed.</summary>
        public Action? Refreshed { get; set; }

        public int Refreshes { get; private set; }

        public int Closes { get; private set; }

        public void Refresh(float now)
        {
            Refreshes++;
            Refreshed?.Invoke();
        }

        public void Close()
        {
            Closes++;
        }
    }
}
