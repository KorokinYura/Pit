using Pit.App;
using Pit.Presentation.Settings;
using Pit.UI.Settings;
using VContainer;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The game's container as PitLifetimeScope builds it, over a test's world, rig and UI: GameInstaller, and in place of
    /// what the scope registers beside it a settings store that writes no file, the default settings, the settings' last category and an exit that quits
    /// nothing. A test registers more on <see cref="Builder"/> before it builds.
    /// </summary>
    public sealed class GameContainer
    {
        public GameContainer(SimTestWorld sim, PresentationRig rig, UiStage stage)
        {
            new GameInstaller(sim.World, rig.Scene, rig.Config, rig.Catalog, Settings, stage.Config, stage.Canvas).Install(Builder);
            Builder.RegisterInstance<ISettingsStore>(Store);
            Builder.RegisterInstance(new SettingsDefaults(TestSettings.Make()));
            Builder.RegisterInstance(new SettingsPage());
            Builder.RegisterInstance<IGameExit>(Exit);
        }

        public ContainerBuilder Builder { get; } = new ContainerBuilder();

        /// <summary>The live settings the game installs.</summary>
        public GameSettings Settings { get; } = TestSettings.Make();

        public RecordingSettingsStore Store { get; } = new RecordingSettingsStore();

        public RecordingGameExit Exit { get; } = new RecordingGameExit();
    }
}
