using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Balance
{
    /// <summary>
    /// One balance run in progress, in its own world: the group is out farming, <see cref="Advance"/> plays it on in
    /// pieces (so a long run can let editor frames pass in between, which free the engine's per-frame temporary memory)
    /// and <see cref="Finish"/> measures it. Every tick it first queues the player's orders: a recall once the group is
    /// wiped out (every member dead, lying in the location until Recall), a send once it is back in the hub, and every
    /// few game minutes (and on the last tick) an unload of every character, so full inventories never cap the loot.
    /// With more than one character a fallen member is not sent back with a Rejoin (RejoinDelayTicks stays 0 and the
    /// game has no auto-Rejoin): only a wiped group is recalled and sent again, so the numbers of a multi-character
    /// scenario are lower bounds.
    /// </summary>
    public sealed class BalanceSession : IDisposable
    {
        private readonly SimTestWorld _sim;
        private readonly Entity _group;
        private readonly Entity[] _characters;
        private readonly ContentId _location;
        private readonly HashSet<Entity> _ownCharacters;
        private readonly XpTotals _xpTotals;
        private readonly EconomyRules _economy;
        private readonly IReadOnlyDictionary<ContentId, ItemDefinition> _items;
        private readonly float _hours;
        private readonly int _ticks;
        private readonly int _unloadEveryTicks;
        private readonly long _startXp;
        private readonly EntityQuery _deathEvents;
        private readonly Stopwatch _stopwatch = new Stopwatch();
        private int _tick;
        private long _kills;
        private long _deaths;

        public BalanceSession(SimTestWorld sim, Entity group, ContentId location, EconomyRules economy, XpTotals xpTotals, IReadOnlyDictionary<ContentId, ItemDefinition> items, float hours, int ticks, int unloadEveryTicks)
        {
            _sim = sim;
            _group = group;
            _location = location;
            _economy = economy;
            _xpTotals = xpTotals;
            _items = items;
            _hours = hours;
            _ticks = ticks;
            _unloadEveryTicks = unloadEveryTicks;
            var entities = sim.EntityManager;
            _characters = entities.GetBuffer<GroupMemberEntry>(group).AsNativeArray().ToArray().Select(member => member.Character).ToArray();
            _ownCharacters = new HashSet<Entity>(_characters);
            _startXp = TotalXp();
            _deathEvents = entities.CreateEntityQuery(ComponentType.ReadOnly<UnitDiedEvent>());
        }

        public bool IsDone => _tick >= _ticks;

        /// <summary>Plays up to <paramref name="maxTicks"/> more ticks of the run.</summary>
        public void Advance(int maxTicks)
        {
            int end = (int)Math.Min(_ticks, (long)_tick + maxTicks);
            while (_tick < end)
            {
                _tick++;
                QueueOrders(_tick % _unloadEveryTicks == 0 || _tick == _ticks);
                _stopwatch.Start();
                _sim.Tick();
                _stopwatch.Stop();
                CountDeaths();
            }
        }

        /// <summary>What the run measured, per game hour where the metric says so.</summary>
        public BalanceMetrics Finish()
        {
            if (!IsDone)
            {
                throw new InvalidOperationException($"The run has {_ticks - _tick} ticks left.");
            }

            var entities = _sim.EntityManager;
            double endLevel = _characters.Average(character => entities.GetComponentData<Character>(character).Level);
            return new BalanceMetrics(
                _sim.Gold / (double)_hours,
                (TotalXp() - _startXp) / (double)_hours,
                _kills / (double)_hours,
                StashSellValue() / (double)_hours,
                _deaths / (double)_hours,
                endLevel,
                _ticks > 0 ? _stopwatch.Elapsed.TotalMilliseconds / _ticks : 0);
        }

        public void Dispose()
        {
            _deathEvents.Dispose();
            _sim.Dispose();
        }

        /// <summary>The player's orders for the coming tick, handled in it as request entities.</summary>
        private void QueueOrders(bool unload)
        {
            var entities = _sim.EntityManager;
            if (entities.GetComponentData<Group>(_group).Location == Entity.Null)
            {
                // Recalled after a wipe: out again.
                Queue(new SendGroupRequest { Group = _group, LocationId = _location });
            }
            else if (_characters.All(character => entities.IsComponentEnabled<Fallen>(character)))
            {
                // Wiped out: every member lies dead in the location until a recall.
                Queue(new RecallGroupRequest { Group = _group });
            }

            if (unload)
            {
                foreach (var character in _characters)
                {
                    Queue(new UnloadInventoryRequest { Character = character });
                }
            }
        }

        /// <summary>The deaths of this tick: a victim that is one of the run's characters is a death, any other a kill.</summary>
        private void CountDeaths()
        {
            using var died = _deathEvents.ToComponentDataArray<UnitDiedEvent>(Allocator.Temp);
            foreach (var death in died)
            {
                if (_ownCharacters.Contains(death.Victim))
                {
                    _deaths++;
                }
                else
                {
                    _kills++;
                }
            }
        }

        private long TotalXp()
        {
            var entities = _sim.EntityManager;
            return _characters.Sum(character => _xpTotals.Of(entities.GetComponentData<Character>(character)));
        }

        private long StashSellValue()
        {
            long value = 0;
            foreach (var slot in _sim.EntityManager.GetBuffer<InventorySlot>(_sim.Stash))
            {
                if (!slot.ItemId.IsNone && _items.TryGetValue(slot.ItemId, out var item) && item.IsSellable)
                {
                    value += _economy.CalculateSellPrice(item.Price, slot.Count);
                }
            }

            return value;
        }

        private void Queue<T>(T request) where T : unmanaged, IComponentData
        {
            var entities = _sim.EntityManager;
            var entity = entities.CreateEntity();
            entities.AddComponentData(entity, request);
        }
    }
}
