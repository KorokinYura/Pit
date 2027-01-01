using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Everything the player has and what decides it, as it was when constructed: gold, free hires, the stash, every character's bag and
    /// worn items slot by slot, item instances with their levels, the buyback list, the quest log and the random state. A
    /// refused command must leave all of it as it was.
    /// </summary>
    public sealed class Belongings
    {
        private readonly SimTestWorld _sim;
        private readonly long _gold;
        private readonly int _freeHires;
        private readonly int _hiredCount;
        private readonly uint _random;
        private readonly InventorySlot[] _stash;
        private readonly InventorySlot[] _bags;
        private readonly EquipmentSlot[] _worn;
        private readonly (Entity, ItemInstance, int)[] _instances;
        private readonly BuybackEntry[] _buyback;
        private readonly ActiveQuest[] _active;
        private readonly ContentId[] _completed;

        public Belongings(SimTestWorld sim)
        {
            _sim = sim;
            _gold = sim.Gold;
            _freeHires = sim.FreeHires;
            _hiredCount = sim.HiredCount;
            _random = RandomState;
            _stash = SlotsOf<InventorySlot>(sim.Stash);
            _bags = OfCharacters<InventorySlot>();
            _worn = OfCharacters<EquipmentSlot>();
            _instances = Instances();
            _buyback = sim.BuybackList;
            _active = sim.ActiveQuests;
            _completed = sim.CompletedQuests;
        }

        private uint RandomState => _sim.GetSingleton<SimRandom>().Value.state;

        /// <summary>The latest tick refused one command with this reason and changed nothing.</summary>
        public void AssertRefused(string reason)
        {
            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { reason }));
            AssertUnchanged();
        }

        public void AssertUnchanged()
        {
            Assert.That(_sim.Gold, Is.EqualTo(_gold), "gold");
            Assert.That(_sim.FreeHires, Is.EqualTo(_freeHires), "free hires");
            Assert.That(_sim.HiredCount, Is.EqualTo(_hiredCount), "ever hired");
            Assert.That(SlotsOf<InventorySlot>(_sim.Stash), Is.EqualTo(_stash), "the stash, slot by slot");
            Assert.That(OfCharacters<InventorySlot>(), Is.EqualTo(_bags), "the bags, slot by slot");
            Assert.That(OfCharacters<EquipmentSlot>(), Is.EqualTo(_worn), "the worn items, slot by slot");
            Assert.That(Instances(), Is.EqualTo(_instances), "the item instances");
            Assert.That(_sim.BuybackList, Is.EqualTo(_buyback), "the buyback list");
            Assert.That(_sim.ActiveQuests, Is.EqualTo(_active), "the taken quests");
            Assert.That(_sim.CompletedQuests, Is.EqualTo(_completed), "the completed quests");
            Assert.That(RandomState, Is.EqualTo(_random), "the random state");
        }

        private T[] SlotsOf<T>(Entity owner) where T : unmanaged, IBufferElementData
        {
            return _sim.EntityManager.GetBuffer<T>(owner, true).AsNativeArray().ToArray();
        }

        private T[] OfCharacters<T>() where T : unmanaged, IBufferElementData
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>());
            using var characters = query.ToEntityArray(Allocator.Temp);
            return characters.ToArray().SelectMany(character => SlotsOf<T>(character)).ToArray();
        }

        private (Entity, ItemInstance, int)[] Instances()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ItemInstance>());
            using var instances = query.ToEntityArray(Allocator.Temp);
            return instances.ToArray()
                .Select(instance => (instance, _sim.EntityManager.GetComponentData<ItemInstance>(instance), LevelOf(instance)))
                .ToArray();
        }

        private int LevelOf(Entity instance)
        {
            return _sim.EntityManager.HasComponent<Enhancement>(instance) ? _sim.EntityManager.GetComponentData<Enhancement>(instance).Level : 0;
        }
    }
}
