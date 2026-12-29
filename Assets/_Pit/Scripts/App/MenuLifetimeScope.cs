using System;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.UI;
using Pit.UI.Menu;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Pit.App
{
    /// <summary>The main menu's scope, in Menu.unity: a child of <see cref="AppLifetimeScope"/> without a game or its world.</summary>
    public sealed class MenuLifetimeScope : LifetimeScope
    {
        [SerializeField]
        private PresentationConfig _presentationConfig = null!;
        [SerializeField]
        private ContentCatalog _contentCatalog = null!;
        [SerializeField]
        private UiConfig _uiConfig = null!;
        [SerializeField]
        private Canvas _uiCanvas = null!;
        [SerializeField]
        private CreditsAsset _credits = null!;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_presentationConfig == null || _contentCatalog == null || _uiConfig == null || _uiCanvas == null || _credits == null)
            {
                throw new InvalidOperationException("MenuLifetimeScope needs its presentation config, content catalog, UI config, UI canvas and credits set in Menu.unity.");
            }

            new MenuInstaller(_presentationConfig, _contentCatalog, _uiConfig, _uiCanvas, _credits).Install(builder);
        }
    }
}
