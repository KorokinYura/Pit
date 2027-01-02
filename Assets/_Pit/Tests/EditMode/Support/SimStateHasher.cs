using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Crafting;
using Pit.Sim.Discovery;
using Pit.Sim.Economy;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Movement;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A 64-bit FNV-1a hash of the gameplay state: tick, gold, the active character limit, the stash, every character
    /// (level, xp, control mode, skill bar, inventory with locks, equipment, known skills with their levels, switched-on toggles with their sleep, heal and mana thresholds, search distance, the basic attack setting, appearance, fallen and the tick of its last fall, its body's location, position and rise, on its way back to its group, health, mana with its fraction, position, swing, manual order, the counter that waits since a parry),
    /// every group (target mode, location, members in order), the opened locations, the learned recipes, the enemies met with their kills, the drops and items found, every item instance (item, enhancement level), the buyback list, the quest log with progress per objective,
    /// every enemy (location, health, position, effects, cooldowns, swing, last attacker with the tick of its hit, its target, whether it was led out and the healing not shown yet, how often it called others), every call for enemies that waits, every projectile in flight, those of frozen locations too, since when each location is empty and frozen, the run in each boss location, spawn slot timers, every ground item, the random
    /// state and the id allocator and the watched group; entities ordered by PersistentId, slots by index. Positions are
    /// compared bit for bit; a unit's effects count with their level and strength, its swing with its level, aim,
    /// direction, hits left, hit index, extra area, main hand share and whether it follows its target, its manual order with the use that waits and its aim.
    /// Two runs with equal hashes played out the same.
    /// </summary>
    public sealed class SimStateHasher
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        private ulong _hash;

        public ulong Hash(SimTestWorld sim)
        {
            _hash = OffsetBasis;
            Add((ulong)sim.CurrentTick);
            Add(sim.GetSingleton<PlayerWallet>().Gold);
            Add(sim.GetSingleton<PlayerWallet>().FreeHires);
            Add(sim.GetSingleton<PlayerWallet>().HiredCount);
            Add((ulong)sim.GetSingleton<SimRandom>().Value.state);
            Add(sim.GetSingleton<PersistentIdAllocator>().NextValue);
            var world = sim.World.Unmanaged;
            Add(world.GetUnsafeSystemRef<EnemyDecisionSystem>(world.GetExistingUnmanagedSystem<EnemyDecisionSystem>()).StandQueueTicks);
            Add(world.GetUnsafeSystemRef<CharacterDecisionSystem>(world.GetExistingUnmanagedSystem<CharacterDecisionSystem>()).StandQueueTicks);
            Add(ObservedGroupId(sim));
            AddPlayerState(sim);
            foreach (var character in SortedByPersistentId<Character>(sim))
            {
                var data = sim.EntityManager.GetComponentData<Character>(character);
                Add(data.Level);
                Add((ulong)data.Xp);
                AddInventory(sim, character);
                var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(character);
                Add(equipment.Length);
                foreach (var slot in equipment)
                {
                    Add(slot.ItemId.Value);
                    Add(slot.IsLocked ? 1 : 0);
                    Add(InstanceId(sim, slot.Instance));
                }

                var skills = sim.EntityManager.GetBuffer<KnownSkill>(character);
                Add(skills.Length);
                foreach (var skill in skills)
                {
                    Add(skill.SkillId.Value);
                    Add(skill.Level);
                }

                var toggles = sim.EntityManager.GetBuffer<ActiveToggle>(character);
                Add(toggles.Length);
                foreach (var toggle in toggles)
                {
                    Add(toggle.SkillId.Value);
                    Add(toggle.IsAsleep ? 1 : 0);
                }

                Add((int)sim.EntityManager.GetComponentData<Control>(character).Mode);
                var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(character);
                Add(bar.Length);
                foreach (var slot in bar)
                {
                    Add(slot.SkillId.Value);
                    Add(slot.ItemId.Value);
                    Add(slot.IsLooped ? 1 : 0);
                }

                Add(sim.EntityManager.GetComponentData<HealThreshold>(character).Percent);
                Add(sim.EntityManager.GetComponentData<ManaThreshold>(character).Percent);
                Add((ulong)math.asuint(sim.EntityManager.GetComponentData<SearchRadius>(character).Value));
                Add(sim.EntityManager.GetComponentData<AutoAttack>(character).IsOn ? 1 : 0);
                Add(sim.EntityManager.GetComponentData<AutoLoot>(character).IsOn ? 1 : 0);
                var look = sim.EntityManager.GetComponentData<Appearance>(character);
                Add((int)look.Body);
                Add(look.Hair.Value);
                Add(look.Beard.Value);
                Add(look.Skin.Value);
                bool isFallen = sim.EntityManager.IsComponentEnabled<Fallen>(character);
                Add(isFallen ? 1 : 0);
                Add((ulong)sim.EntityManager.GetComponentData<Fallen>(character).Tick);
                AddBody(sim, character, isFallen);
                Add(sim.EntityManager.IsComponentEnabled<Rejoining>(character) ? 1 : 0);
                var counter = sim.EntityManager.GetComponentData<Counter>(character);
                Add(sim.EntityManager.IsComponentEnabled<Counter>(character) ? 1 : 0);
                Add(IdOf(sim, counter.Target));
                Add((ulong)counter.StartTick);
                AddUnitState(sim, character);
            }

            foreach (var group in SortedByPersistentId<Group>(sim))
            {
                Add(sim.EntityManager.GetComponentData<PersistentId>(group).Value);
                Add((ulong)TargetModeOf(sim, group));
                var name = sim.EntityManager.GetComponentData<GroupName>(group).Value;
                Add(name.Length);
                for (int i = 0; i < name.Length; i++)
                {
                    Add((ulong)name[i]);
                }

                var location = sim.EntityManager.GetComponentData<Group>(group).Location;
                Add(location == Entity.Null ? -1 : sim.EntityManager.GetComponentData<Location>(location).Index);
                var members = sim.EntityManager.GetBuffer<GroupMemberEntry>(group);
                Add(members.Length);
                foreach (var member in members)
                {
                    Add(IdOf(sim, member.Character));
                }
            }

            foreach (var instance in SortedByPersistentId<ItemInstance>(sim))
            {
                Add(InstanceId(sim, instance));
                Add(sim.EntityManager.GetComponentData<ItemInstance>(instance).ItemId.Value);
                Add(sim.EntityManager.HasComponent<Enhancement>(instance) ? sim.EntityManager.GetComponentData<Enhancement>(instance).Level : 0);
            }

            foreach (var enemy in SortedByPersistentId<EnemyUnit>(sim))
            {
                Add(sim.EntityManager.GetSharedComponent<LocationId>(enemy).Index);
                AddUnitState(sim, enemy);
                var attacker = sim.EntityManager.GetComponentData<LastAttacker>(enemy);
                Add(IdOf(sim, attacker.Unit));
                Add((ulong)attacker.Tick);
                Add(IdOf(sim, sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value));
                Add(sim.EntityManager.IsComponentEnabled<LedOut>(enemy) ? 1 : 0);
                Add(sim.EntityManager.GetComponentData<LedOut>(enemy).Unshown);
                if (sim.EntityManager.HasComponent<SummonState>(enemy))
                {
                    Add(sim.EntityManager.GetComponentData<SummonState>(enemy).Used);
                }
            }

            AddSummons(sim);
            AddProjectiles(sim);
            foreach (var location in SortedByLocationIndex(sim))
            {
                Add(sim.EntityManager.GetComponentData<Location>(location).DefinitionId.Value);
                var rest = sim.EntityManager.GetComponentData<LocationRest>(location);
                Add((ulong)rest.LeftTick);
                Add((ulong)rest.FrozenTick);
                Add(sim.EntityManager.IsComponentEnabled<Frozen>(location) ? 1 : 0);
                if (sim.EntityManager.HasComponent<BossRun>(location))
                {
                    var run = sim.EntityManager.GetComponentData<BossRun>(location);
                    Add(sim.EntityManager.IsComponentEnabled<BossRun>(location) ? 1 : 0);
                    Add(IdOf(sim, run.Group));
                    Add(run.ReturnIndex);
                    Add((ulong)run.EndTick);
                }

                foreach (var slot in sim.EntityManager.GetBuffer<SpawnSlotState>(location))
                {
                    Add(slot.Zone);
                    Add(slot.Cell.x);
                    Add(slot.Cell.y);
                    Add((ulong)slot.RespawnTick);
                    Add(slot.AliveEnemy == Entity.Null ? 0 : 1);
                }
            }

            foreach (var entity in SortedByPersistentId<GroundItem>(sim))
            {
                var item = sim.EntityManager.GetComponentData<GroundItem>(entity);
                Add(sim.EntityManager.GetComponentData<PersistentId>(entity).Value);
                Add(sim.EntityManager.GetSharedComponent<LocationId>(entity).Index);
                Add(item.ItemId.Value);
                Add(item.Count);
                Add((ulong)item.DespawnTick);
                AddPosition(sim.EntityManager.GetComponentData<LocalTransform>(entity).Position.xy);
            }

            return _hash;
        }

        /// <summary>
        /// The player's state outside characters: the active character limit, the open locations, the learned recipes, the stash, the
        /// buyback list and the quest log; each is skipped until the first tick creates it. Buffer lengths are hashed too, so an element can't shift
        /// from one list into the next unnoticed.
        /// </summary>
        private void AddPlayerState(SimTestWorld sim)
        {
            var entities = sim.EntityManager;
            if (TryGetSingletonEntity<ActiveCharacterLimit>(sim, out var limit))
            {
                Add(entities.GetComponentData<ActiveCharacterLimit>(limit).Value);
            }

            if (TryGetSingletonEntity<OpenedLocations>(sim, out var openedLocations))
            {
                // Sorted: which are open is the state, the order they opened in is not.
                var ids = new List<int>();
                foreach (var location in entities.GetBuffer<OpenedLocation>(openedLocations, true))
                {
                    ids.Add(location.LocationId.Value);
                }

                ids.Sort();
                Add(ids.Count);
                ids.ForEach(id => Add(id));
            }

            if (TryGetSingletonEntity<LastRunStart>(sim, out var lastRunStart))
            {
                Add((ulong)entities.GetComponentData<LastRunStart>(lastRunStart).Tick);
            }

            if (TryGetSingletonEntity<LearnedRecipes>(sim, out var learnedRecipes))
            {
                // Sorted, as the open locations.
                var ids = new List<int>();
                foreach (var recipe in entities.GetBuffer<LearnedRecipe>(learnedRecipes, true))
                {
                    ids.Add(recipe.RecipeId.Value);
                }

                ids.Sort();
                Add(ids.Count);
                ids.ForEach(id => Add(id));
            }

            if (TryGetSingletonEntity<Discoveries>(sim, out var discoveries))
            {
                // Sorted, as the open locations.
                AddPairs(entities.GetBuffer<MetEnemy>(discoveries, true).AsNativeArray().Select(met => (met.EnemyId.Value, met.Kills)));
                AddPairs(entities.GetBuffer<FoundDrop>(discoveries, true).AsNativeArray().Select(drop => (drop.EnemyId.Value, drop.ItemId.Value)));
                AddPairs(entities.GetBuffer<FoundItem>(discoveries, true).AsNativeArray().Select(item => (item.ItemId.Value, 0)));
            }

            if (TryGetSingletonEntity<SharedStash>(sim, out var stash))
            {
                AddInventory(sim, stash);
            }

            if (TryGetSingletonEntity<BuybackList>(sim, out var buyback))
            {
                var entries = entities.GetBuffer<BuybackEntry>(buyback);
                Add(entities.GetComponentData<BuybackList>(buyback).LastSaleId);
                Add(entries.Length);
                foreach (var entry in entries)
                {
                    Add(entry.SaleId);
                    Add(entry.ItemId.Value);
                    Add(entry.Count);
                    Add(InstanceId(sim, entry.Instance));
                    Add(entry.Price);
                }
            }

            if (TryGetSingletonEntity<QuestLog>(sim, out var questLog))
            {
                var active = entities.GetBuffer<ActiveQuest>(questLog);
                Add(active.Length);
                foreach (var quest in active)
                {
                    Add(quest.QuestId.Value);
                    for (int objective = 0; objective < ActiveQuest.MaxObjectives; objective++)
                    {
                        Add(quest.Progress[objective]);
                    }
                }

                var completed = entities.GetBuffer<CompletedQuest>(questLog);
                Add(completed.Length);
                foreach (var quest in completed)
                {
                    Add(quest.QuestId.Value);
                }
            }
        }

        /// <summary>A list whose order is no part of the state.</summary>
        private void AddPairs(IEnumerable<(int First, int Second)> pairs)
        {
            var sorted = pairs.OrderBy(pair => pair).ToList();
            Add(sorted.Count);
            foreach (var (first, second) in sorted)
            {
                Add(first);
                Add(second);
            }
        }

        /// <summary>Every inventory slot of an owner (a character or the stash) with its lock and instance.</summary>
        private void AddInventory(SimTestWorld sim, Entity owner)
        {
            var slots = sim.EntityManager.GetBuffer<InventorySlot>(owner);
            Add(slots.Length);
            foreach (var slot in slots)
            {
                Add(slot.ItemId.Value);
                Add(slot.Count);
                Add(slot.IsLocked ? 1 : 0);
                Add(InstanceId(sim, slot.Instance));
            }
        }

        /// <summary>
        /// A fallen character's body: whether it has one, and where it lies (location, exact position) and when it
        /// gets up and with how much (0 while it lies). A body has no
        /// PersistentId, so it is reached through its character.
        /// </summary>
        private void AddBody(SimTestWorld sim, Entity character, bool isFallen)
        {
            var entities = sim.EntityManager;
            var body = isFallen ? entities.GetComponentData<Fallen>(character).Body : Entity.Null;
            bool hasBody = body != Entity.Null && entities.Exists(body);
            Add(hasBody ? 1 : 0);
            if (!hasBody)
            {
                return;
            }

            Add(entities.GetSharedComponent<LocationId>(body).Index);
            AddPosition(entities.GetComponentData<LocalTransform>(body).Position.xy);
            var fallenBody = entities.GetComponentData<FallenBody>(body);
            Add(fallenBody.RiseTick);
            Add(fallenBody.RisePercent);
        }

        /// <summary>The calls for enemies that wait for the next tick, by their callers' ids, their number first.</summary>
        private void AddSummons(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SummonRequest>());
            using var requests = query.ToComponentDataArray<SummonRequest>(Allocator.Temp);
            Add(requests.Length);
            foreach (var request in requests.ToArray().OrderBy(request => IdOf(sim, request.Caller)))
            {
                Add(IdOf(sim, request.Caller));
                Add(request.EnemyId.Value);
                Add(request.Count);
                Add((ulong)math.asuint(request.MinDistance));
                Add((ulong)math.asuint(request.MaxDistance));
            }
        }

        /// <summary>
        /// The projectiles in flight, in the order the simulation handles them (launch tick, the shooter's id, the target's, the skill's): where
        /// each is and everything it carries. A projectile has no PersistentId; its number is hashed first.
        /// </summary>
        private void AddProjectiles(SimTestWorld sim)
        {
            var entities = sim.EntityManager;
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<Projectile>().WithOptions(EntityQueryOptions.IncludeDisabledEntities).Build(entities);
            using var flying = query.ToEntityArray(Allocator.Temp);
            Add(flying.Length);
            foreach (var entity in flying.ToArray().OrderBy(e => entities.GetComponentData<Projectile>(e).LaunchTick).ThenBy(e => entities.GetComponentData<Projectile>(e).SourceId).ThenBy(e => entities.GetComponentData<Projectile>(e).TargetId).ThenBy(e => entities.GetComponentData<Projectile>(e).SkillId.Value))
            {
                var projectile = entities.GetComponentData<Projectile>(entity);
                Add((ulong)projectile.LaunchTick);
                Add(projectile.SourceId);
                Add(IdOf(sim, projectile.Source));
                Add((int)projectile.SourceTeam);
                Add(IdOf(sim, projectile.Target));
                Add(projectile.TargetId);
                AddPosition(projectile.TargetPlace);
                Add(projectile.SkillId.Value);
                Add(projectile.Level);
                Add(projectile.AttackShare);
                foreach (StatType stat in Enum.GetValues(typeof(StatType)))
                {
                    // Only modifiers name a base stat; the block holds none.
                    if (default(BaseStatBlock).Holds(stat))
                    {
                        continue;
                    }

                    Add(projectile.SourceStats.Get(stat));
                }

                Add(projectile.Crit.x);
                Add(projectile.Crit.y);
                Add((ulong)math.asuint(projectile.AreaRadius));
                Add(projectile.EffectUpgradeId.Value);
                Add(projectile.LastStep ? 1 : 0);
                Add(entities.GetSharedComponent<LocationId>(entity).Index);
                AddPosition(entities.GetComponentData<LocalTransform>(entity).Position.xy);
            }
        }

        /// <summary>The PersistentId of the watched group; 0 for the hub view or before the first tick.</summary>
        private ulong ObservedGroupId(SimTestWorld sim)
        {
            if (!TryGetSingletonEntity<ObservedGroup>(sim, out var observed))
            {
                return 0;
            }

            var group = sim.EntityManager.GetComponentData<ObservedGroup>(observed).Group;
            return sim.EntityManager.HasComponent<PersistentId>(group) ? sim.EntityManager.GetComponentData<PersistentId>(group).Value : 0;
        }

        /// <summary>A group's target mode; Defend for a group without <see cref="GroupTactics"/>, as the decisions read it.</summary>
        private GroupTargetMode TargetModeOf(SimTestWorld sim, Entity group)
        {
            return sim.EntityManager.HasComponent<GroupTactics>(group) ? sim.EntityManager.GetComponentData<GroupTactics>(group).Mode : GroupTargetMode.Defend;
        }

        /// <summary>An instance's PersistentId, 0 for a plain item; entity indices never enter the hash.</summary>
        private ulong InstanceId(SimTestWorld sim, Entity instance)
        {
            return instance == Entity.Null ? 0 : sim.EntityManager.GetComponentData<PersistentId>(instance).Value;
        }

        private bool TryGetSingletonEntity<T>(SimTestWorld sim, out Entity entity) where T : unmanaged, IComponentData
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            return query.TryGetSingletonEntity<T>(out entity);
        }

        /// <summary>
        /// Skill cooldowns of any unit or character (a character keeps them in the hub), then health, death, a character's mana
        /// with its fraction, exact position, effects (with their level, strength and source), a character's launched shots that are away, stun, push (enabled, velocity, end tick), swing (enabled, skill, target's PersistentId, start and impact
        /// ticks, level, direction, hits left, hit index, extra area, a pair's main hand share, whether it follows its target, aim) and manual order, with the aim of its waiting use, of
        /// a unit in a location.
        /// </summary>
        private void AddUnitState(SimTestWorld sim, Entity unit)
        {
            var entities = sim.EntityManager;
            Add(entities.GetComponentData<PersistentId>(unit).Value);
            // A character keeps its cooldowns in the hub too (they survive leaving a location), so they count everywhere.
            if (entities.HasBuffer<SkillCooldown>(unit))
            {
                foreach (var cooldown in entities.GetBuffer<SkillCooldown>(unit))
                {
                    Add(cooldown.SkillId.Value);
                    Add((ulong)cooldown.ReadyTick);
                }
            }

            if (!entities.HasComponent<LocalTransform>(unit))
            {
                return;
            }

            Add(entities.GetComponentData<Health>(unit).Current);
            Add(entities.IsComponentEnabled<Dead>(unit) ? 1 : 0);
            // Only a character has them.
            if (entities.HasComponent<Mana>(unit))
            {
                var mana = entities.GetComponentData<Mana>(unit);
                Add(mana.Current);
                Add(mana.Fraction);
            }

            AddPosition(entities.GetComponentData<LocalTransform>(unit).Position.xy);
            foreach (var effect in entities.GetBuffer<ActiveEffect>(unit))
            {
                Add(effect.EffectId.Value);
                Add(effect.RemainingTicks);
                Add(effect.Level);
                Add(effect.PowerPercent);
                Add(effect.HitDamage);
                Add(IdOf(sim, effect.Source));
                Add((ulong)effect.AppliedTick);
            }

            // Only a character has it.
            if (entities.HasBuffer<AwayShot>(unit))
            {
                foreach (var away in entities.GetBuffer<AwayShot>(unit))
                {
                    Add(away.EffectId.Value);
                    Add(away.Place);
                    Add((ulong)away.LaunchTick);
                    Add((ulong)away.BackTick);
                }
            }

            Add(entities.IsComponentEnabled<Stunned>(unit) ? 1 : 0);
            var push = entities.GetComponentData<Push>(unit);
            Add(entities.IsComponentEnabled<Push>(unit) ? 1 : 0);
            AddPosition(push.Velocity);
            Add((ulong)push.EndTick);
            var swing = entities.GetComponentData<Swing>(unit);
            Add(entities.IsComponentEnabled<Swing>(unit) ? 1 : 0);
            Add(swing.SkillId.Value);
            Add(IdOf(sim, swing.Target));
            AddAim(sim, swing.Aim);
            Add((ulong)swing.StartTick);
            Add((ulong)swing.ImpactTick);
            Add(swing.Level);
            AddPosition(swing.Direction);
            Add(swing.HitsLeft);
            Add(swing.HitIndex);
            Add((ulong)math.asuint(swing.ExtraAreaRadius));
            Add(swing.EffectUpgradeId.Value);
            Add(swing.MainHandShare);
            Add(swing.FollowsTarget ? 1 : 0);
            var chased = entities.GetComponentData<ChasedTarget>(unit);
            Add(IdOf(sim, chased.Unit));
            Add((ulong)math.asuint(chased.WalkLeft));
            Add((ulong)chased.RememberedTick);
            var stand = entities.GetComponentData<ChosenStand>(unit);
            Add(IdOf(sim, stand.Target));
            AddPosition(stand.TargetPosition);
            Add((ulong)stand.SeenTick);
            AddPosition(new float2(stand.Reach.Range, stand.Reach.MinRange));
            Add((stand.Reach.NeedsLine ? 1 : 0) + (stand.Reach.IsBodyWide ? 2 : 0));
            Add((int)stand.Answer);
            AddPosition(stand.Place);
            Add((ulong)stand.AskAgainTick);
            Add(stand.WaitTicks);
            Add(stand.Turns);
            Add(stand.Steps);
            Add(stand.HasFailedPlace ? 1 : 0);
            AddPosition(stand.FailedPlace);

            if (entities.HasComponent<LastBlow>(unit))
            {
                Add((ulong)entities.GetComponentData<LastBlow>(unit).Tick);
            }

            if (entities.HasComponent<ManualOrder>(unit))
            {
                var order = entities.GetComponentData<ManualOrder>(unit);
                Add((int)order.Kind);
                AddPosition(order.Position);
                Add(IdOf(sim, order.Target));
                Add(order.UseSkillId.Value);
                Add(order.UseItemId.Value);
                AddAim(sim, order.UseAim);
                Add((ulong)order.UseTick);
                Add((int)order.UseWalk);
                Add(order.IsWayBlocked ? 1 : 0);
                Add(IdOf(sim, order.AutoTarget));
                Add(order.IsHoldingPlace ? 1 : 0);
            }

            // A character has it, and an enemy with a skill for it.
            if (entities.HasComponent<Charge>(unit))
            {
                var charge = entities.GetComponentData<Charge>(unit);
                Add(entities.IsComponentEnabled<Charge>(unit) ? 1 : 0);
                Add(IdOf(sim, charge.Target));
                Add(charge.SkillId.Value);
                Add(charge.Level);
                Add((ulong)charge.EndTick);
                Add(charge.IsCancelled ? 1 : 0);
            }
        }

        private void AddAim(SimTestWorld sim, SkillAim aim)
        {
            Add((int)aim.Kind);
            Add(IdOf(sim, aim.Unit));
            AddPosition(aim.Place);
        }

        /// <summary>An entity's PersistentId; 0 for one without it (none, or destroyed).</summary>
        private ulong IdOf(SimTestWorld sim, Entity entity)
        {
            return sim.EntityManager.HasComponent<PersistentId>(entity) ? sim.EntityManager.GetComponentData<PersistentId>(entity).Value : 0;
        }

        /// <summary>Bit-exact: the same build on the same machine must produce the very same floats.</summary>
        private void AddPosition(float2 position)
        {
            var bits = math.asuint(position);
            Add((ulong)bits.x);
            Add((ulong)bits.y);
        }

        private List<Entity> SortedByLocationIndex(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Location>());
            using var entities = query.ToEntityArray(Allocator.Temp);
            var sorted = new List<Entity>(entities.ToArray());
            sorted.Sort((a, b) => sim.EntityManager.GetComponentData<Location>(a).Index.CompareTo(sim.EntityManager.GetComponentData<Location>(b).Index));
            return sorted;
        }

        private List<Entity> SortedByPersistentId<T>(SimTestWorld sim) where T : unmanaged, IComponentData
        {
            // Whoever waits in a frozen location counts too.
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<T, PersistentId>().WithOptions(EntityQueryOptions.IncludeDisabledEntities).Build(sim.EntityManager);
            using var entities = query.ToEntityArray(Allocator.Temp);
            var sorted = new List<Entity>(entities.ToArray());
            sorted.Sort((a, b) => sim.EntityManager.GetComponentData<PersistentId>(a).Value.CompareTo(sim.EntityManager.GetComponentData<PersistentId>(b).Value));
            return sorted;
        }

        private void Add(long value)
        {
            Add((ulong)value);
        }

        private void Add(ulong value)
        {
            for (int i = 0; i < 8; i++)
            {
                _hash ^= (value >> (i * 8)) & 0xFF;
                _hash *= Prime;
            }
        }
    }
}
