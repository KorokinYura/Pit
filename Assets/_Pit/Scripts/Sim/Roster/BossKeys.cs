using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// The boss keys a group can go in with: those in its living members' bags, in its order, then those in the stash; a lock holds
    /// none back. What is counted is what an entry takes from (BossRuns). It only reads, through the EntityManager, so the
    /// systems and the windows ask the same call.
    /// </summary>
    public readonly struct BossKeys
    {
        private readonly EntityManager _entities;
        private readonly Entity _stash;

        public BossKeys(EntityManager entities, Entity stash)
        {
            _entities = entities;
            _stash = stash;
        }

        public int CountFor(Entity group, ContentId key)
        {
            int count = CountIn(_stash, key);
            var members = _entities.GetBuffer<GroupMemberEntry>(group, true);
            for (int i = 0; i < members.Length; i++)
            {
                count += CountInBag(members[i].Character, key);
            }

            return count;
        }

        /// <summary>Whose bag, or the stash, an entry takes the next key from; false when there is none.</summary>
        public bool TryFindOwner(Entity group, ContentId key, out Entity owner)
        {
            var members = _entities.GetBuffer<GroupMemberEntry>(group, true);
            for (int i = 0; i < members.Length; i++)
            {
                owner = members[i].Character;
                if (CountInBag(owner, key) > 0)
                {
                    return true;
                }
            }

            owner = _stash;
            return CountIn(_stash, key) > 0;
        }

        private int CountInBag(Entity member, ContentId key)
        {
            return _entities.IsComponentEnabled<Fallen>(member) ? 0 : CountIn(member, key);
        }

        private int CountIn(Entity owner, ContentId key)
        {
            return new InventoryEditor(_entities.GetBuffer<InventorySlot>(owner, true), default).CountOf(key);
        }
    }
}
