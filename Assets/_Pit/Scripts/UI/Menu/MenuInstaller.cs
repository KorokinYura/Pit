using System;
using System.Linq;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Settings;
using Pit.UI.Common;
using Pit.UI.Settings;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Pit.UI.Menu
{
    /// <summary>
    /// Registers the main menu, driven by <see cref="MenuLoop"/>. The settings, their store and last category, the slots, the flow and the
    /// way out of the application come from the app's scope.
    /// </summary>
    public sealed class MenuInstaller : IInstaller
    {
        private readonly PresentationConfig _presentation;
        private readonly ContentCatalog _catalog;
        private readonly UiConfig _config;
        private readonly Canvas _canvas;
        private readonly CreditsAsset _credits;

        public MenuInstaller(PresentationConfig presentation, ContentCatalog catalog, UiConfig config, Canvas canvas, CreditsAsset credits)
        {
            _presentation = presentation;
            _catalog = catalog;
            _config = config;
            _canvas = canvas;
            _credits = credits;
        }

        public void Install(IContainerBuilder builder)
        {
            if (!_canvas.TryGetComponent<CanvasScaler>(out var scaler))
            {
                throw new InvalidOperationException($"The menu's canvas '{_canvas.name}' needs a CanvasScaler.");
            }

            if (!_canvas.TryGetComponent<CanvasGroup>(out var clicks))
            {
                throw new InvalidOperationException($"The menu's canvas '{_canvas.name}' needs a CanvasGroup.");
            }

            builder.RegisterInstance(_presentation);
            builder.RegisterInstance(_catalog);
            builder.RegisterInstance(_config);
            builder.RegisterInstance(scaler);
            builder.RegisterInstance(clicks);
            builder.RegisterInstance(_credits);
            builder.Register<ILinkOpener, UnityLinkOpener>(Lifetime.Singleton);
            builder.Register<ContentAssetIndex>(Lifetime.Singleton);
            builder.Register<IScreen, UnityScreen>(Lifetime.Singleton);
            builder.Register<ScreenMode>(Lifetime.Singleton);
            builder.RegisterEntryPoint<Controls>().AsSelf();
            builder.Register<UiScale>(Lifetime.Singleton);
            builder.Register(CreateTooltip, Lifetime.Singleton);
            builder.Register(CreateConfirmDialog, Lifetime.Singleton);
            builder.Register<SettingsCatalog>(Lifetime.Singleton);
            builder.Register(CreateSettings, Lifetime.Singleton);
            builder.Register<SettingsEdits>(Lifetime.Singleton);
            builder.Register(CreateMenu, Lifetime.Singleton);
            builder.Register<MenuController>(Lifetime.Singleton);
            builder.RegisterInstance(_canvas);
            builder.Register<MenuPlaces>(Lifetime.Singleton);
            builder.RegisterEntryPoint<MenuLoop>();
        }

        private Tooltip CreateTooltip(IObjectResolver resolver)
        {
            var tooltip = Object.Instantiate(_config.TooltipPrefab, _canvas.transform, false);
            tooltip.Attach(_config);
            return tooltip;
        }

        private ConfirmDialog CreateConfirmDialog(IObjectResolver resolver)
        {
            var dialog = Object.Instantiate(_config.ConfirmDialogPrefab, _canvas.transform, false);
            dialog.Attach(_config, resolver.Resolve<Controls>(), resolver.Resolve<Tooltip>());
            return dialog;
        }

        /// <summary>The game's settings window.</summary>
        private SettingsView CreateSettings(IObjectResolver resolver)
        {
            var prefab = _config.WindowPrefabs.Single(window => window.Id == WindowId.Settings).Prefab;
            var view = Object.Instantiate(prefab, _canvas.transform, false).GetComponent<SettingsView>();
            view.Attach(_config, resolver.Resolve<Tooltip>(), resolver.Resolve<SettingsCatalog>().Categories);
            view.HideExits();
            return view;
        }

        private MenuView CreateMenu(IObjectResolver resolver)
        {
            var menu = Object.Instantiate(_config.MenuPrefab, _canvas.transform, false);
            // Its background is under everything.
            menu.transform.SetAsFirstSibling();
            menu.Attach(_config, resolver.Resolve<Tooltip>());
            return menu;
        }
    }
}
