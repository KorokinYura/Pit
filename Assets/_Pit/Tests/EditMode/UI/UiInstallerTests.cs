using System;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Input;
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
            using var stage = new UiStage();
            var id = stage.Add(1010, WindowKind.Global);
            var builder = new ContainerBuilder();
            builder.RegisterInstance(stage.World);
            builder.Register<ViewDestroyer>(Lifetime.Singleton);
            builder.Register<Controls>(Lifetime.Singleton);
            builder.RegisterInstance<IWindowFactory>(stage.Factories[0]);
            new UiInstaller(stage.Config, stage.Canvas).Install(builder);
            var container = builder.Build();
            var window = (TestWindow)container.Resolve<WindowStack>().Open(id);

            container.Dispose();

            Assert.That(window.Closes, Is.EqualTo(1));
        }
    }
}
