using System;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Presentation.Settings;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Windowing;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    public sealed class UiInstallerTests
    {
        [Test]
        public void CanvasWithoutScaler_Throws()
        {
            using var stage = new UiStage();
            var bare = new GameObject("Bare", typeof(Canvas));
            try
            {
                var installer = new UiInstaller(stage.Config, bare.GetComponent<Canvas>());

                Assert.That(() => installer.Install(new ContainerBuilder()), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("CanvasScaler"));
            }
            finally
            {
                Object.DestroyImmediate(bare);
            }
        }

        [Test]
        public void ScopeDisposed_ClosesOpenWindows()
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            var id = stage.Add(1010, WindowKind.Global);
            var builder = new ContainerBuilder();
            // The UI loop reads the whole game, so what the game installs goes in too.
            new GameInstaller(sim.World, rig.Scene, rig.Config, rig.Catalog, new DisplaySettings(), stage.Config, stage.Canvas).Install(builder);
            // SaveInstaller's, which these containers leave out (TavernOnNewGame reads it).
            builder.Register<LoadStatus>(Lifetime.Singleton);
            builder.RegisterInstance<IWindowFactory>(stage.Factories[0]);
            var container = builder.Build();
            var window = (TestWindow)container.Resolve<WindowStack>().Open(id);

            container.Dispose();

            Assert.That(window.Closes, Is.EqualTo(1));
        }
    }
}
