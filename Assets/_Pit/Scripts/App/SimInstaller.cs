using Pit.Commands;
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
            builder.Register<SimRequestWriter>(Lifetime.Singleton);
            // Finished by the save's session; a container without one (tests, tools) never finishes the load.
            builder.Register<LoadStatus>(Lifetime.Singleton);
            // Posted by the save's session, shown by the UI's save messages.
            builder.Register<SaveNotices>(Lifetime.Singleton);
            builder.Register<IGroupCommandSender, GroupCommandSender>(Lifetime.Singleton);
            builder.Register<IItemCommandSender, ItemCommandSender>(Lifetime.Singleton);
            builder.Register<IShopCommandSender, ShopCommandSender>(Lifetime.Singleton);
            builder.Register<ICraftCommandSender, CraftCommandSender>(Lifetime.Singleton);
            builder.Register<ICharacterCommandSender, CharacterCommandSender>(Lifetime.Singleton);
            builder.Register<IQuestCommandSender, QuestCommandSender>(Lifetime.Singleton);
            builder.Register<INewGameCommandSender, NewGameCommandSender>(Lifetime.Singleton);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            builder.Register<IDevCommandSender, DevCommandSender>(Lifetime.Singleton);
#endif
        }
    }
}
