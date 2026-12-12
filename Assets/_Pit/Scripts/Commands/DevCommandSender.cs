#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Commands
{
    public sealed class DevCommandSender : IDevCommandSender
    {
        private readonly SimRequestWriter _writer;

        public DevCommandSender(SimRequestWriter writer)
        {
            _writer = writer;
        }

        public void GiveItem(Entity character, ContentId item, int count)
        {
            _writer.Write(new GiveItemRequest { Character = character, ItemId = item, Count = count });
        }

        public void GiveGold(int amount)
        {
            _writer.Write(new GiveGoldRequest { Amount = amount });
        }
    }
}
#endif
