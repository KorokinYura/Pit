#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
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

        public void GiveXp(Entity character, long amount)
        {
            _writer.Write(new GiveXpRequest { Character = character, Amount = amount });
        }

        public void KillEnemies(Entity group, Entity killer)
        {
            _writer.Write(new KillEnemiesRequest { Group = group, Killer = killer });
        }

        public void HealGroup(Entity group)
        {
            _writer.Write(new HealGroupRequest { Group = group });
        }

        public void OpenLocations()
        {
            _writer.Write(new OpenLocationsRequest());
        }
    }
}
#endif
