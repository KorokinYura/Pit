using Unity.Entities;
using VContainer;
using VContainer.Unity;

namespace Pit.App
{
    /// <summary>Registers the simulation world and the services that talk to it; shared by the scope and tests.</summary>
    public sealed class SimInstaller : IInstaller
    {
        private readonly World _world;

        public SimInstaller(World world)
        {
            _world = world;
        }

        public void Install(IContainerBuilder builder)
        {
            builder.RegisterInstance(_world);
            builder.Register<ISimCommandSender, SimCommandSender>(Lifetime.Singleton);
        }
    }
}
