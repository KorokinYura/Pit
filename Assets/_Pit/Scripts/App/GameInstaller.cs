using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Settings;
using Pit.UI;
using Unity.Entities;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Pit.App
{
    /// <summary>
    /// The simulation, the presentation and the UI, in the order the game installs them; shared by the scope and tests.
    /// The order matters: late tickables run in registration order, and the UI loop runs after the presentation loop.
    /// </summary>
    public sealed class GameInstaller : IInstaller
    {
        private readonly SimInstaller _sim;
        private readonly PresentationInstaller _presentation;
        private readonly UiInstaller _ui;

        public GameInstaller(World world, PresentationScene scene, PresentationConfig config, ContentCatalog catalog, DisplaySettings settings, UiConfig uiConfig, Canvas uiCanvas)
        {
            _sim = new SimInstaller(world);
            _presentation = new PresentationInstaller(scene, config, catalog, settings);
            _ui = new UiInstaller(uiConfig, uiCanvas);
        }

        public void Install(IContainerBuilder builder)
        {
            _sim.Install(builder);
            _presentation.Install(builder);
            _ui.Install(builder);
        }
    }
}
