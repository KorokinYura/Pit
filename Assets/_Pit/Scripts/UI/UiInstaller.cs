using System;
using Pit.UI.Common;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;

namespace Pit.UI
{
    /// <summary>
    /// Registers the UI: its config, the scene's canvas and the window layer, driven by <see cref="UiLoop"/>. Install it
    /// after PresentationInstaller: late tickables run in registration order, and the UI reads what the presentation of
    /// the same frame settled. A window's <see cref="IWindowFactory"/> is registered here.
    /// </summary>
    public sealed class UiInstaller : IInstaller
    {
        private readonly UiConfig _config;
        private readonly Canvas _canvas;

        public UiInstaller(UiConfig config, Canvas canvas)
        {
            _config = config;
            _canvas = canvas;
        }

        public void Install(IContainerBuilder builder)
        {
            if (!_canvas.TryGetComponent<CanvasScaler>(out var scaler))
            {
                throw new InvalidOperationException($"The UI canvas '{_canvas.name}' needs a CanvasScaler.");
            }

            builder.RegisterInstance(_config);
            builder.RegisterInstance(_canvas);
            builder.RegisterInstance(scaler);
            builder.Register<UiScale>(Lifetime.Singleton);
            builder.Register<WindowStack>(Lifetime.Singleton);
            builder.RegisterEntryPoint<UiLoop>();
        }
    }
}
