using System.Collections.Generic;
using Pit.Presentation.Settings;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>A screen that switches at once and records every switch asked of it.</summary>
    public sealed class FakeScreen : IScreen
    {
        private readonly List<(FullScreenMode Mode, int2 WindowedSize)> _switches = new List<(FullScreenMode, int2)>();

        public FakeScreen(FullScreenMode mode, bool isEditor = false)
        {
            Mode = mode;
            IsEditor = isEditor;
        }

        public FullScreenMode Mode { get; set; }

        public bool IsEditor { get; }

        public bool IsFocused { get; set; } = true;

        public IReadOnlyList<(FullScreenMode Mode, int2 WindowedSize)> Switches => _switches;

        public void SetMode(FullScreenMode mode, int2 windowedSize)
        {
            _switches.Add((mode, windowedSize));
            Mode = mode;
        }
    }
}
