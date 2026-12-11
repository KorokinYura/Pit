using System;
using Pit.Presentation;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Groups;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Pit.UI
{
    /// <summary>
    /// Registers the UI: its config, the scene's canvas, the window layer, the bottom bar and the group panel, driven by
    /// <see cref="UiLoop"/>. Install it after PresentationInstaller: late tickables run in registration order, and the UI
    /// reads what the presentation of the same frame settled. A window's <see cref="IWindowFactory"/> is registered here.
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
            builder.RegisterEntryPoint<WindowFocus>();
            builder.Register<RosterFocus>(Lifetime.Singleton);
            builder.Register<GroupReorders>(Lifetime.Singleton);
            builder.Register<GroupsWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register(CreateTooltip, Lifetime.Singleton);
            builder.Register<BottomBarReader>(Lifetime.Singleton);
            builder.Register(CreateBottomBar, Lifetime.Singleton);
            builder.Register<BottomBarController>(Lifetime.Singleton);
            builder.Register(CreateGroupPanel, Lifetime.Singleton);
            builder.Register<GroupPanelController>(Lifetime.Singleton);
            builder.RegisterEntryPoint<UiLoop>();
        }

        private Tooltip CreateTooltip(IObjectResolver resolver)
        {
            var tooltip = Object.Instantiate(_config.TooltipPrefab, _canvas.transform, false);
            tooltip.Attach(_config);
            return tooltip;
        }

        private BottomBarView CreateBottomBar(IObjectResolver resolver)
        {
            var bar = Object.Instantiate(_config.BottomBarPrefab, _canvas.transform, false);
            // Under every window.
            bar.transform.SetAsFirstSibling();
            bar.Attach(_config, resolver.Resolve<ContentAssetIndex>(), resolver.Resolve<Tooltip>());
            return bar;
        }

        private GroupPanelView CreateGroupPanel(IObjectResolver resolver)
        {
            // Resolved first, so the panel goes under the bar too.
            var bar = resolver.Resolve<BottomBarView>();
            var panel = Object.Instantiate(_config.GroupPanelPrefab, _canvas.transform, false);
            panel.transform.SetAsFirstSibling();
            panel.Attach(_config, resolver.Resolve<ContentAssetIndex>(), resolver.Resolve<Tooltip>(), ((RectTransform)bar.transform).rect.height);
            return panel;
        }
    }
}
