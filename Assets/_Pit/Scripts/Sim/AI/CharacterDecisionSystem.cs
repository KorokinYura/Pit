using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Writes intents for living characters, per location in registry order; in a location the groups' leaders decide
    /// first, then the other characters, each by PersistentId, so a group shares its leader's pick and its spread claims
    /// of this tick (GroupLeaders); before any of them, the attack targets of the manually controlled characters are
    /// claimed for their spread groups (ReserveManualTarget).
    /// A manually controlled character of the observed group follows its ManualOrder, after a skill-bar slot used by hand
    /// that waits in it (TryHandUse); every other character runs
    /// autobattle (spec 5.3): looped skill-bar skills and consumables first, then ground loot while no enemy is near, then
    /// a reachable enemy of its location picked by the group's target mode (TargetPick), else, idle, it keeps to its
    /// group's leader (defend and focus) or stands (spread). A member on its way back after a Rejoin (Rejoining) decides as
    /// a member that is not the leader in defend mode, whatever its group's mode: GroupLeaders makes it the leader only when
    /// every living member is on its way, and RejoinArrivalSystem, earlier in the tick, has already ended the way of that
    /// one. An enemy its path to failed is dropped for a while
    /// (DropUnreachable); with more unreachable enemies than DroppedTarget.Capacity, a walk toward a new target waits for
    /// the failed search's RepathTick (IsWalkHeld).
    /// Autobattle looks for enemies and loot only within the character's own SearchRadius (edge distance from its body);
    /// manual orders ignore it. Target modes (DecisionRules.RegroupDistance, RegroupStopDistance): see
    /// CollectCandidates, TargetPick and KeepToLeader.
    /// An attack order on an enemy that cannot be reached keeps trying until the target dies or leaves; a move order
    /// ends on arrival or when no path leads to the point. Melee range is checked through walls (as for enemies).
    /// A swinging character (Swing enabled) gets no ActionIntent, potions included, until its swing has landed.
    /// </summary>
    [UpdateInGroup(typeof(SimInputGroup))]
    [UpdateAfter(typeof(EnemyDecisionSystem))]
    public partial struct CharacterDecisionSystem : ISystem
    {
        private EntityQuery _characters;
        private EntityQuery _enemies;
        private EntityQuery _groundItems;
        private EntityQuery _groups;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _characters = SystemAPI.QueryBuilder()
                .WithAll<Character, PersistentId, LocalTransform, BodyRadius, LocationId, Control, SearchRadius>()
                .WithAll<GroupMember, SkillBarSlot, SkillCooldown, ActiveEffect, InventorySlot>()
                .WithAllRW<ManualOrder, DroppedTarget>()
                .WithPresentRW<MoveIntent, ActionIntent>()
                .WithPresent<Swing>()
                .WithDisabled<Dead>()
                .Build();
            _enemies = SystemAPI.QueryBuilder()
                .WithAll<EnemyUnit, PersistentId, LocalTransform, BodyRadius, LocationId>()
                .WithDisabled<Dead>()
                .Build();
            _groundItems = SystemAPI.QueryBuilder().WithAll<GroundItem, PersistentId, LocalTransform, LocationId>().Build();
            _groups = SystemAPI.QueryBuilder().WithAll<Group, GroupMemberEntry>().Build();
            state.RequireForUpdate(_characters);
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<DecisionRules>();
            state.RequireForUpdate<ObservedGroup>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<LocationRegistry>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of bodies and of the previous tick's physics world.
            state.CompleteDependency();
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var radii = SystemAPI.GetComponentLookup<BodyRadius>(true);
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var teams = SystemAPI.GetComponentLookup<Team>(true);
            var groupMembers = SystemAPI.GetComponentLookup<GroupMember>(true);
            var healths = SystemAPI.GetComponentLookup<Health>(true);
            var stats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var groupEntries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var movement = SystemAPI.GetSingleton<MovementRules>();
            var sensor = new UnitSensor(SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld, movement.SensorMargin, persistentIds, dead, radii, transforms);
            var living = new LivingUnits(teams, dead, state.EntityManager);
            var context = new DecisionContext
            {
                Entities = state.EntityManager,
                Rules = SystemAPI.GetSingleton<DecisionRules>(),
                Tick = SystemAPI.GetSingleton<SimClock>().Tick,
                ReachDistance = movement.WaypointReachDistance,
                RetargetDistance = movement.RetargetDistance,
                LootSafeRadius = SystemAPI.GetSingleton<SimConfig>().LootSafeRadius,
                ObservedGroup = SystemAPI.GetSingleton<ObservedGroup>().Group,
                Content = SystemAPI.GetSingleton<ContentDatabase>().Blob,
                Sensor = sensor,
                PersistentIds = persistentIds,
                Transforms = transforms,
                Radii = radii,
                Dead = dead,
                Teams = teams,
                Characters = SystemAPI.GetComponentLookup<Character>(true),
                Controls = SystemAPI.GetComponentLookup<Control>(true),
                GroupMembers = groupMembers,
                GroupEntries = groupEntries,
                SkillBars = SystemAPI.GetBufferLookup<SkillBarSlot>(true),
                Cooldowns = SystemAPI.GetBufferLookup<SkillCooldown>(true),
                Effects = SystemAPI.GetBufferLookup<ActiveEffect>(true),
                Paths = SystemAPI.GetComponentLookup<PathState>(true),
                Velocities = SystemAPI.GetComponentLookup<PhysicsVelocity>(true),
                GroundItems = SystemAPI.GetComponentLookup<GroundItem>(true),
                Inventories = SystemAPI.GetBufferLookup<InventorySlot>(true),
                Healths = healths,
                Stats = stats,
                HealThresholds = SystemAPI.GetComponentLookup<HealThreshold>(true),
                SearchRadii = SystemAPI.GetComponentLookup<SearchRadius>(true),
                Rejoining = SystemAPI.GetComponentLookup<Rejoining>(true),
                ManualOrders = SystemAPI.GetComponentLookup<ManualOrder>(),
                DroppedTargets = SystemAPI.GetComponentLookup<DroppedTarget>(),
                MoveIntents = SystemAPI.GetComponentLookup<MoveIntent>(),
                ActionIntents = SystemAPI.GetComponentLookup<ActionIntent>(),
                Swings = SystemAPI.GetComponentLookup<Swing>(true),
                Tactics = SystemAPI.GetComponentLookup<GroupTactics>(true),
                Picks = new TargetPick(SystemAPI.GetComponentLookup<EnemyTarget>(true), groupMembers),
                HandTargets = new HandUseTarget(sensor, living, persistentIds, transforms, radii, healths, stats, groupMembers, groupEntries),
                Candidates = new NativeList<SensedUnit>(16, Allocator.Temp),
            };
            var groups = _groups.ToEntityArray(Allocator.Temp);
            var groupData = SystemAPI.GetComponentLookup<Group>(true);
            context.Leaders = new GroupLeaders(groups.Length, Allocator.Temp);

            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var comparer = new PersistentIdComparer(persistentIds);
            for (int index = 0; index < registry.Count; index++)
            {
                var locationEntity = registry.GetLocation(index);
                var location = locations[locationEntity];
                var filter = new LocationId { Index = location.Index };
                _characters.SetSharedComponentFilter(filter);
                if (_characters.IsEmpty)
                {
                    continue;
                }

                _enemies.SetSharedComponentFilter(filter);
                _groundItems.SetSharedComponentFilter(filter);
                var enemies = _enemies.ToEntityArray(Allocator.Temp);
                var items = _groundItems.ToEntityArray(Allocator.Temp);
                var characters = _characters.ToEntityArray(Allocator.Temp);
                characters.Sort(comparer);
                var map = new NavGridView(context.Content, location.ContentIndex, location.Origin);
                context.LocationIndex = location.Index;
                context.Leaders.Fill(locationEntity, location.Index, groups, groupData, context.GroupEntries, living, context.Rejoining);
                for (int i = 0; i < characters.Length; i++)
                {
                    ReserveManualTarget(characters[i], ref context);
                }

                // Two passes over the PersistentId order: the groups' leaders, then everyone else.
                for (int i = 0; i < characters.Length; i++)
                {
                    if (context.IsLeader(characters[i]))
                    {
                        Decide(characters[i], map, enemies, items, ref context);
                    }
                }

                for (int i = 0; i < characters.Length; i++)
                {
                    if (!context.IsLeader(characters[i]))
                    {
                        Decide(characters[i], map, enemies, items, ref context);
                    }
                }

                characters.Dispose();
                enemies.Dispose();
                items.Dispose();
            }

            _characters.ResetFilter();
            _enemies.ResetFilter();
            _groundItems.ResetFilter();
            context.Candidates.Dispose();
            context.Leaders.Dispose();
            groups.Dispose();
            if (context.Refusals.IsCreated)
            {
                context.Refusals.Playback(state.EntityManager);
                context.Refusals.Dispose();
            }
        }

        /// <summary>
        /// Spread: a manually controlled character that follows its orders (IsFollowingOrders) and is ordered to attack a
        /// living enemy of this location claims that enemy for its group before anyone decides, as an autobattle pick
        /// would, so the group's autobattle members take other enemies while any is left.
        /// </summary>
        private void ReserveManualTarget(Entity character, ref DecisionContext context)
        {
            var order = context.ManualOrders[character];
            if (order.Kind != ManualOrderKind.Attack || !context.IsFollowingOrders(character))
            {
                return;
            }

            var group = context.GroupMembers[character].Group;
            bool isSpread = context.Tactics.TryGetComponent(group, out var tactics) && tactics.Mode == GroupTargetMode.Spread;
            if (isSpread && IsLivingEnemyHere(character, order.Target, ref context))
            {
                context.Leaders.Claim(group, order.Target);
            }
        }

        private void Decide(Entity character, in NavGridView map, NativeArray<Entity> enemies, NativeArray<Entity> items, ref DecisionContext context)
        {
            int classIndex = context.Content.Value.FindClass(context.Characters[character].ClassId);
            if (classIndex < 0)
            {
                // A class removed from content since the character was saved: nothing sensible to do.
                context.MoveIntents.SetComponentEnabled(character, false);
                return;
            }

            ref var characterClass = ref context.Content.Value.Classes[classIndex];
            ref var basicAttack = ref context.Content.Value.Skills[context.Content.Value.FindSkill(characterClass.BasicAttackSkillId)];
            if (context.IsFollowingOrders(character))
            {
                FollowManualOrder(character, ref basicAttack, ref context);
                return;
            }

            // Orders and waiting hand uses belong to the observed manual character; one left from before must not resume later.
            var leftOrder = context.ManualOrders[character];
            if (leftOrder.Kind != ManualOrderKind.None || leftOrder.HasUse)
            {
                context.ManualOrders[character] = new ManualOrder();
            }

            var group = context.GroupMembers[character].Group;
            // On its way back after a Rejoin it fights near the leader and walks to it, whatever the group's mode.
            var mode = !context.Rejoining.IsComponentEnabled(character) && context.Tactics.TryGetComponent(group, out var tactics)
                ? tactics.Mode
                : GroupTargetMode.Defend;
            // Spread searches only from the character itself and, idle, stands: it keeps to no leader.
            var leader = mode == GroupTargetMode.Spread ? Entity.Null : ReachableLeader(character, group, map, ref context);
            var target = FindReachableTarget(character, group, mode, leader, map, enemies, basicAttack.Range, ref context);
            if (context.Leaders.IsLeader(character, group))
            {
                context.Leaders.SetLeaderTarget(group, target);
            }

            if (TryUseLoopedSkill(character, target, ref context))
            {
                return;
            }

            if (TryFindLoot(character, map, items, ref context, out var loot))
            {
                context.Move(character, context.Transforms[loot].Position.xy, 0f);
                return;
            }

            if (target == Entity.Null)
            {
                KeepToLeader(character, leader, ref context);
                return;
            }

            Engage(character, target, ref basicAttack, !IsWalkHeld(character, ref context), ref context);
        }

        /// <summary>
        /// The group's leader in this location when the character is not the leader itself and can walk to it
        /// (NavGridView.AreConnected); Entity.Null otherwise, so the leader itself and a member that can't reach it act
        /// on their own.
        /// </summary>
        private Entity ReachableLeader(Entity character, Entity group, in NavGridView map, ref DecisionContext context)
        {
            var leader = context.Leaders.LeaderOf(group);
            if (leader == Entity.Null || leader == character)
            {
                return Entity.Null;
            }

            var start = map.ToCell(context.Transforms[character].Position.xy);
            return map.AreConnected(start, map.ToCell(context.Transforms[leader].Position.xy)) ? leader : Entity.Null;
        }

        /// <summary>
        /// The enemy the group's target mode picks (TargetPick) among the candidates, sorted by edge distance (ties by
        /// PersistentId), that are within basic attack range or whose cell can be walked to; Entity.Null when there is none.
        /// </summary>
        private Entity FindReachableTarget(Entity character, Entity group, GroupTargetMode mode, Entity leader, in NavGridView map, NativeArray<Entity> enemies, float basicAttackRange, ref DecisionContext context)
        {
            var body = context.Body(character);
            DropUnreachable(character, body, enemies, basicAttackRange, ref context);
            CollectCandidates(character, body, enemies, basicAttackRange, leader, ref context);
            context.Candidates.Sort();
            var reach = new TargetReach(map, body.Position, basicAttackRange, context.Transforms);
            return context.Picks.Pick(mode, group, leader != Entity.Null, context.Candidates, reach, ref context.Leaders);
        }

        /// <summary>
        /// The candidates, unsorted: the living enemies of the location within the character's search radius (edge
        /// distance from its body), minus, with a <paramref name="leader"/> to keep to, those farther than the search
        /// radius + RegroupDistance from the leader's body, and minus its DroppedTarget until its RetryTick; an enemy
        /// within basic attack range is always one. Reach is left to the pick (TargetReach), which checks it only as far
        /// as it walks the sorted list. Also keeps the nearest distance to any living enemy of the location, the skipped
        /// ones included, for LootSafeRadius.
        /// </summary>
        private void CollectCandidates(Entity character, in UnitBody body, NativeArray<Entity> enemies, float basicAttackRange, Entity leader, ref DecisionContext context)
        {
            context.Candidates.Clear();
            float searchRadius = context.SearchRadii[character].Value;
            var dropped = context.DroppedTargets[character].Enemies;
            context.NearestEnemyDistance = float.MaxValue;
            bool keepsToLeader = leader != Entity.Null;
            var leaderBody = keepsToLeader ? context.Body(leader) : default;
            float leash = searchRadius + context.Rules.RegroupDistance;
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemyBody = context.Body(enemies[i]);
                float distance = body.EdgeDistanceTo(enemyBody);
                context.NearestEnemyDistance = math.min(context.NearestEnemyDistance, distance);
                bool isInReach = distance <= basicAttackRange;
                if (!isInReach && (distance > searchRadius || (keepsToLeader && leaderBody.EdgeDistanceTo(enemyBody) > leash) || IsDropped(dropped, enemies[i], context.Tick)))
                {
                    continue;
                }

                context.Candidates.Add(new SensedUnit
                {
                    Distance = distance,
                    Id = context.PersistentIds[enemies[i]].Value,
                    Unit = enemies[i],
                });
            }
        }

        /// <summary>Whether the enemy is among the dropped ones and its RetryTick has not come yet.</summary>
        private bool IsDropped(in FixedList64Bytes<DroppedEnemy> dropped, Entity enemy, uint tick)
        {
            for (int i = 0; i < dropped.Length; i++)
            {
                if (dropped[i].Enemy == enemy && tick < dropped[i].RetryTick)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Unreachable target: when the character's path search of the previous tick failed (PathState.SearchTick, so a
        /// failure counts once), the living enemy of the location out of basic attack range nearest the point it searched
        /// for, within RetargetDistance of it (ties by PersistentId), joins the character's DroppedTarget until
        /// UnreachableRetryTicks have passed (Remember); a drop that pushes out an entry still waiting sets
        /// DroppedTarget.HoldTick to the failed search's RepathTick. Runs before the candidates are collected, so the new
        /// drop and an entry it replaced count already in this decision, and no spread claim or focus target names a
        /// dropped enemy.
        /// </summary>
        private void DropUnreachable(Entity character, in UnitBody body, NativeArray<Entity> enemies, float basicAttackRange, ref DecisionContext context)
        {
            var path = context.Paths[character];
            if (!path.PathFailed || path.SearchTick + 1 != context.Tick)
            {
                return;
            }

            var nearest = Entity.Null;
            ulong nearestId = ulong.MaxValue;
            float nearestDistance = context.RetargetDistance;
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemyBody = context.Body(enemies[i]);
                if (body.EdgeDistanceTo(enemyBody) <= basicAttackRange)
                {
                    continue;
                }

                float distance = math.distance(enemyBody.Position, path.PlannedTarget);
                ulong id = context.PersistentIds[enemies[i]].Value;
                bool isNearer = nearest == Entity.Null
                    ? distance <= nearestDistance
                    : distance < nearestDistance || (distance == nearestDistance && id < nearestId);
                if (isNearer)
                {
                    nearest = enemies[i];
                    nearestId = id;
                    nearestDistance = distance;
                }
            }

            if (nearest == Entity.Null)
            {
                return;
            }

            var dropped = context.DroppedTargets[character];
            bool isWaitingPushedOut = Remember(ref dropped.Enemies, new DroppedEnemy
            {
                Enemy = nearest,
                RetryTick = context.Tick + (uint)context.Rules.UnreachableRetryTicks,
            }, context.Tick);
            if (isWaitingPushedOut)
            {
                dropped.HoldTick = path.RepathTick;
            }

            context.DroppedTargets[character] = dropped;
        }

        /// <summary>
        /// Adds the drop, or renews the enemy's entry if it has one; when all DroppedTarget.Capacity entries are taken, it
        /// replaces the one with the smallest RetryTick (the oldest drop, or one whose wait is over; ties: the first).
        /// True when the replaced entry was still waiting for its RetryTick.
        /// </summary>
        private bool Remember(ref FixedList64Bytes<DroppedEnemy> dropped, DroppedEnemy drop, uint tick)
        {
            int slot = -1;
            for (int i = 0; i < dropped.Length; i++)
            {
                if (dropped[i].Enemy == drop.Enemy)
                {
                    dropped[i] = drop;
                    return false;
                }

                if (slot < 0 || dropped[i].RetryTick < dropped[slot].RetryTick)
                {
                    slot = i;
                }
            }

            if (dropped.Length < DroppedTarget.Capacity)
            {
                dropped.Add(drop);
                return false;
            }

            bool isWaiting = tick < dropped[slot].RetryTick;
            dropped[slot] = drop;
            return isWaiting;
        }

        /// <summary>
        /// More unreachable enemies than DroppedTarget.Capacity: the last search failed and its drop pushed out an enemy
        /// still waiting (DroppedTarget.HoldTick), so no walk toward a new target starts before that search's RepathTick.
        /// </summary>
        private bool IsWalkHeld(Entity character, ref DecisionContext context)
        {
            return context.Paths[character].PathFailed && context.Tick < context.DroppedTargets[character].HoldTick;
        }

        /// <summary>
        /// Idle: a member with a leader to keep to walks to it while it is farther than RegroupDistance (edge distance),
        /// or while a walk it was already on has not yet brought it within RegroupStopDistance, and stops there;
        /// otherwise, and always for the leader itself and in spread, it stands. "Already on a walk" reads whether the
        /// character's MoveIntent from the last tick is still enabled: the only memory this rule has, so every other
        /// branch of Decide that leaves the character standing must disable it.
        /// </summary>
        private void KeepToLeader(Entity character, Entity leader, ref DecisionContext context)
        {
            if (leader != Entity.Null)
            {
                var leaderBody = context.Body(leader);
                float distance = context.Body(character).EdgeDistanceTo(leaderBody);
                bool isWalking = context.MoveIntents.IsComponentEnabled(character);
                if (!context.Rules.IsWithinRegroup(distance) || (isWalking && distance > context.Rules.RegroupStopDistance))
                {
                    // The stop distance is measured to the leader's center, so its radius is added to reach its edge.
                    context.Move(character, leaderBody.Position, context.Rules.RegroupStopDistance + leaderBody.Radius);
                    return;
                }
            }

            context.MoveIntents.SetComponentEnabled(character, false);
        }

        /// <summary>
        /// The nearest reachable ground item (ties by PersistentId) within the character's search radius (edge distance
        /// from its body to the item) that its inventory can take, but only while no living enemy of the location, within
        /// the search radius or not, is within LootSafeRadius. Reads the nearest enemy distance CollectCandidates just
        /// measured, so the check uses current positions rather than the previous tick's physics world.
        /// </summary>
        private bool TryFindLoot(Entity character, in NavGridView map, NativeArray<Entity> items, ref DecisionContext context, out Entity loot)
        {
            loot = Entity.Null;
            var body = context.Body(character);
            float searchRadius = context.SearchRadii[character].Value;
            bool isEnemyNear = context.NearestEnemyDistance <= context.LootSafeRadius;
            if (items.Length == 0 || isEnemyNear)
            {
                return false;
            }

            var inventory = new InventoryEditor(context.Inventories[character], context.Content);
            var startCell = map.ToCell(body.Position);
            float nearestDistance = float.MaxValue;
            ulong nearestId = ulong.MaxValue;
            for (int i = 0; i < items.Length; i++)
            {
                var position = context.Transforms[items[i]].Position.xy;
                float distance = math.distance(body.Position, position);
                ulong id = context.PersistentIds[items[i]].Value;
                bool isNearer = distance < nearestDistance || (distance == nearestDistance && id < nearestId);
                if (isNearer && body.EdgeDistanceTo(position) <= searchRadius && inventory.CanAcceptAny(context.GroundItems[items[i]].ItemId) && map.AreConnected(startCell, map.ToCell(position)))
                {
                    loot = items[i];
                    nearestDistance = distance;
                    nearestId = id;
                }
            }

            return loot != Entity.Null;
        }

        /// <summary>
        /// The first looped skill-bar slot that is worth using now: a ready skill (a Self buff the character lacks, a Self
        /// heal when the character is below its heal threshold, a Group buff or heal when any living member of the group
        /// lacks the effect or is below its threshold, an Ally effect for a group member in range that lacks it, or an
        /// Enemy skill on the target in range) or a consumable whose trigger holds (see TryUseConsumable).
        /// </summary>
        private bool TryUseLoopedSkill(Entity character, Entity target, ref DecisionContext context)
        {
            var bar = context.SkillBars[character];
            var cooldowns = new SkillCooldownEditor(context.Cooldowns[character]);
            for (int slot = 0; slot < bar.Length; slot++)
            {
                if (!bar[slot].IsLooped)
                {
                    continue;
                }

                if (!bar[slot].ItemId.IsNone)
                {
                    if (TryUseConsumable(character, bar[slot].ItemId, cooldowns, ref context))
                    {
                        return true;
                    }

                    continue;
                }

                var skillId = bar[slot].SkillId;
                if (skillId.IsNone || !cooldowns.IsReady(skillId, context.Tick))
                {
                    continue;
                }

                int skillIndex = context.Content.Value.FindSkill(skillId);
                if (skillIndex < 0)
                {
                    continue;
                }

                ref var skill = ref context.Content.Value.Skills[skillIndex];
                if (TryChooseSkillTarget(character, target, ref skill, ref context, out var skillTarget))
                {
                    context.Act(character, skillId, skillTarget);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Uses a consumable the inventory holds when its use skill is ready and its trigger holds: a buff whose effect is
        /// not active on the character, or a heal while health is below the character's HealThreshold. With none left the
        /// slot is skipped, and used again as soon as the item is back.
        /// </summary>
        private bool TryUseConsumable(Entity character, ContentId itemId, SkillCooldownEditor cooldowns, ref DecisionContext context)
        {
            int skillIndex = context.FindUseSkill(itemId, out int itemIndex);
            if (skillIndex < 0)
            {
                return false;
            }

            ref var skill = ref context.Content.Value.Skills[skillIndex];
            if (!cooldowns.IsReady(skill.Id, context.Tick) || !context.HasItem(character, itemId))
            {
                return false;
            }

            bool isWanted = context.Content.Value.Items[itemIndex].UseTrigger == ConsumableTrigger.LowHealth
                ? context.IsBelowHealThreshold(character)
                : !context.HasEffect(character, skill.EffectId);
            if (!isWanted)
            {
                return false;
            }

            context.Act(character, skill.Id, character, itemId);
            return true;
        }

        private bool TryChooseSkillTarget(Entity character, Entity target, ref SkillBlob skill, ref DecisionContext context, out Entity skillTarget)
        {
            skillTarget = Entity.Null;
            switch (skill.Target)
            {
                case SkillTarget.Self:
                    skillTarget = character;
                    return IsWanted(character, ref skill, ref context);

                case SkillTarget.Group:
                    skillTarget = character;
                    return IsWantedByGroup(character, ref skill, ref context);

                case SkillTarget.Ally:
                    return TryFindAllyInNeed(character, ref skill, ref context, out skillTarget);

                case SkillTarget.Enemy:
                    skillTarget = target;
                    return target != Entity.Null && context.Body(character).EdgeDistanceTo(context.Body(target)) <= skill.Range;

                default:
                    return false;
            }
        }

        /// <summary>
        /// Worth using on this unit: its effect is missing, or it heals and the unit is below its heal threshold. A skill
        /// with neither an effect nor a heal is always worth using.
        /// </summary>
        private bool IsWanted(Entity unit, ref SkillBlob skill, ref DecisionContext context)
        {
            bool hasEffect = !skill.EffectId.IsNone;
            bool heals = skill.Heals;
            return (!hasEffect && !heals)
                || (hasEffect && !context.HasEffect(unit, skill.EffectId))
                || (heals && context.IsBelowHealThreshold(unit));
        }

        /// <summary>
        /// A Group skill is worth using when it is worth using on the character itself or on any other living member of
        /// its group in the location (a unit there, not dead): one lacks the effect, or it heals and one is below its heal
        /// threshold.
        /// </summary>
        private bool IsWantedByGroup(Entity character, ref SkillBlob skill, ref DecisionContext context)
        {
            if (IsWanted(character, ref skill, ref context))
            {
                return true;
            }

            var group = context.GroupMembers[character].Group;
            if (!context.GroupEntries.HasBuffer(group))
            {
                return false;
            }

            var members = context.GroupEntries[group];
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (member != character && context.Transforms.HasComponent(member) && !context.Dead.IsComponentEnabled(member) && IsWanted(member, ref skill, ref context))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The first member of the character's group (itself included) in range and alive here that the skill is worth
        /// using on: its effect is missing, or it heals and the member is below its heal threshold.
        /// </summary>
        private bool TryFindAllyInNeed(Entity character, ref SkillBlob skill, ref DecisionContext context, out Entity ally)
        {
            ally = Entity.Null;
            var group = context.GroupMembers[character].Group;
            if (!context.GroupEntries.HasBuffer(group))
            {
                return false;
            }

            var body = context.Body(character);
            var members = context.GroupEntries[group];
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (!context.Transforms.HasComponent(member) || context.Dead.IsComponentEnabled(member) || !IsWanted(member, ref skill, ref context))
                {
                    continue;
                }

                if (body.EdgeDistanceTo(context.Body(member)) <= skill.Range)
                {
                    ally = member;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Basic attack when in range and ready, hold when in range on cooldown, otherwise walk into range, or stand when
        /// <paramref name="mayWalk"/> is false (IsWalkHeld).
        /// </summary>
        private void Engage(Entity character, Entity target, ref SkillBlob basicAttack, bool mayWalk, ref DecisionContext context)
        {
            var targetBody = context.Body(target);
            if (context.Body(character).EdgeDistanceTo(targetBody) <= basicAttack.Range)
            {
                context.MoveIntents.SetComponentEnabled(character, false);
                if (new SkillCooldownEditor(context.Cooldowns[character]).IsReady(basicAttack.Id, context.Tick))
                {
                    context.Act(character, basicAttack.Id, target);
                }

                return;
            }

            if (!mayWalk)
            {
                context.MoveIntents.SetComponentEnabled(character, false);
                return;
            }

            // The stop distance is measured to the target's center, so its radius is added to reach its edge.
            context.Move(character, targetBody.Position, basicAttack.Range + targetBody.Radius);
        }

        private void FollowManualOrder(Entity character, ref SkillBlob basicAttack, ref DecisionContext context)
        {
            var order = context.ManualOrders[character];
            bool isAttacking = order.Kind == ManualOrderKind.Attack && IsLivingEnemyHere(character, order.Target, ref context);
            var group = context.GroupMembers[character].Group;
            if (isAttacking && context.Leaders.IsLeader(character, group))
            {
                // A watched manual leader's attack order is its group's focus target, also in a tick it uses a slot.
                context.Leaders.SetLeaderTarget(group, order.Target);
            }

            if (TryHandUse(character, order, isAttacking ? order.Target : Entity.Null, ref context))
            {
                return;
            }

            switch (order.Kind)
            {
                case ManualOrderKind.Move:
                    FollowMoveOrder(character, order.Position, ref context);
                    return;

                case ManualOrderKind.Attack:
                    if (isAttacking)
                    {
                        Engage(character, order.Target, ref basicAttack, true, ref context);
                        return;
                    }

                    // The target died or left: the order is done.
                    context.EndOrder(character);
                    context.MoveIntents.SetComponentEnabled(character, false);
                    return;

                default:
                    // No order: never move, but hit an enemy that is already in reach.
                    context.MoveIntents.SetComponentEnabled(character, false);
                    var cooldowns = new SkillCooldownEditor(context.Cooldowns[character]);
                    if (cooldowns.IsReady(basicAttack.Id, context.Tick)
                        && context.Sensor.TryFindNearest(context.Body(character), basicAttack.Range, CollisionLayers.Enemy, character, out var enemy))
                    {
                        context.Act(character, basicAttack.Id, enemy);
                    }

                    return;
            }
        }

        /// <summary>
        /// The skill-bar slot used by hand that waits in the order: once the character is not swinging and the skill (an
        /// item's use skill) is ready, it is used on the target HandUseTarget picks, an item on the character itself; true
        /// when it is used in this tick. With no target, or none of the item left by then, it is refused with the reason.
        /// Either way it waits no more; the order beside it stays.
        /// </summary>
        private bool TryHandUse(Entity character, in ManualOrder order, Entity attackTarget, ref DecisionContext context)
        {
            if (!order.HasUse || context.Swings.IsComponentEnabled(character))
            {
                return false;
            }

            bool usesItem = !order.UseItemId.IsNone;
            int skillIndex = usesItem ? context.FindUseSkill(order.UseItemId, out _) : context.Content.Value.FindSkill(order.UseSkillId);
            if (skillIndex < 0)
            {
                // Removed from content since the slot was filled.
                context.RefuseUse(character, "This slot can't be used.");
                return false;
            }

            ref var skill = ref context.Content.Value.Skills[skillIndex];
            if (!new SkillCooldownEditor(context.Cooldowns[character]).IsReady(skill.Id, context.Tick))
            {
                return false;
            }

            if (usesItem && !context.HasItem(character, order.UseItemId))
            {
                context.RefuseUse(character, "None left.");
                return false;
            }

            var target = usesItem ? character : context.HandTargets.Pick(character, context.LocationIndex, attackTarget, ref skill);
            if (target == Entity.Null)
            {
                context.RefuseUse(character, "No target in range.");
                return false;
            }

            if (order.Kind == ManualOrderKind.None)
            {
                // No order: never move, whatever walk was left from autobattle.
                context.MoveIntents.SetComponentEnabled(character, false);
            }

            context.ClearUse(character);
            context.Act(character, skill.Id, target, order.UseItemId);
            return true;
        }

        /// <summary>Walks to the ordered point; the order ends on arrival, when stuck covering it, or when no path leads there.</summary>
        private void FollowMoveOrder(Entity character, float2 position, ref DecisionContext context)
        {
            // A body stuck while covering the point also counts: the exact spot may be too close to a wall to stand on.
            var path = context.Paths[character];
            var body = context.Body(character);
            float distance = math.distance(body.Position, position);
            bool isStuck = math.length(context.Velocities[character].Linear) < context.ReachDistance;
            bool arrived = distance <= context.ReachDistance || (distance <= body.Radius && isStuck);
            bool unreachable = path.PathFailed && math.distance(path.PlannedTarget, position) <= context.ReachDistance;
            if (arrived || unreachable)
            {
                context.EndOrder(character);
                context.MoveIntents.SetComponentEnabled(character, false);
                return;
            }

            context.Move(character, position, 0f);
        }

        private bool IsLivingEnemyHere(Entity character, Entity target, ref DecisionContext context)
        {
            // A recalled or destroyed target is no living unit any more.
            return new LivingUnits(context.Teams, context.Dead, context.Entities).IsAliveIn(target, context.LocationIndex)
                && context.Teams[target].Value != context.Teams[character].Value;
        }

        /// <summary>Per-update values, lookups and scratch memory shared by every character decided this tick.</summary>
        private struct DecisionContext
        {
            public EntityManager Entities;
            public DecisionRules Rules;
            public int LocationIndex;
            public uint Tick;
            public float ReachDistance;
            /// <summary>MovementRules.RetargetDistance: how near the goal of a failed search an enemy is dropped (DropUnreachable).</summary>
            public float RetargetDistance;
            public float LootSafeRadius;
            public Entity ObservedGroup;
            public BlobAssetReference<ContentBlob> Content;
            public UnitSensor Sensor;
            public ComponentLookup<PersistentId> PersistentIds;
            public ComponentLookup<LocalTransform> Transforms;
            public ComponentLookup<BodyRadius> Radii;
            public ComponentLookup<Dead> Dead;
            public ComponentLookup<Team> Teams;
            public ComponentLookup<Character> Characters;
            public ComponentLookup<Control> Controls;
            public ComponentLookup<GroupMember> GroupMembers;
            public BufferLookup<GroupMemberEntry> GroupEntries;
            public BufferLookup<SkillBarSlot> SkillBars;
            public BufferLookup<SkillCooldown> Cooldowns;
            public BufferLookup<ActiveEffect> Effects;
            public ComponentLookup<PathState> Paths;
            /// <summary>Velocities after the last physics step, i.e. how the body actually moved.</summary>
            public ComponentLookup<PhysicsVelocity> Velocities;
            public ComponentLookup<GroundItem> GroundItems;
            public BufferLookup<InventorySlot> Inventories;
            public ComponentLookup<Health> Healths;
            public ComponentLookup<FinalStats> Stats;
            public ComponentLookup<HealThreshold> HealThresholds;
            public ComponentLookup<SearchRadius> SearchRadii;
            public ComponentLookup<Rejoining> Rejoining;
            public ComponentLookup<ManualOrder> ManualOrders;
            public ComponentLookup<DroppedTarget> DroppedTargets;
            public ComponentLookup<MoveIntent> MoveIntents;
            public ComponentLookup<ActionIntent> ActionIntents;
            public ComponentLookup<Swing> Swings;
            public ComponentLookup<GroupTactics> Tactics;
            public TargetPick Picks;
            public HandUseTarget HandTargets;
            /// <summary>This tick's refused hand uses, played back at the end of OnUpdate; created by the first one.</summary>
            public EntityCommandBuffer Refusals;
            /// <summary>The leaders of the location being decided, and what their groups share this tick.</summary>
            public GroupLeaders Leaders;
            public NativeList<SensedUnit> Candidates;
            /// <summary>Edge distance to the nearest living enemy of the location, beyond the search radius too; float.MaxValue with none.</summary>
            public float NearestEnemyDistance;

            public bool IsLeader(Entity character)
            {
                return Leaders.IsLeader(character, GroupMembers[character].Group);
            }

            /// <summary>Manually controlled and in the observed group: it follows its ManualOrder instead of autobattle.</summary>
            public bool IsFollowingOrders(Entity character)
            {
                return ObservedGroup != Entity.Null && GroupMembers[character].Group == ObservedGroup && Controls[character].Mode == ControlMode.Manual;
            }

            public UnitBody Body(Entity unit)
            {
                return new UnitBody(Transforms[unit].Position.xy, Radii[unit].Value);
            }

            /// <summary>An effect id of none counts as missing, so a skill without an effect is always worth using.</summary>
            public bool HasEffect(Entity unit, ContentId effectId)
            {
                if (effectId.IsNone)
                {
                    return false;
                }

                var effects = Effects[unit];
                for (int i = 0; i < effects.Length; i++)
                {
                    if (effects[i].EffectId == effectId)
                    {
                        return true;
                    }
                }

                return false;
            }

            /// <summary>Health * 100 below MaxHp * HealThreshold.Percent; false for a unit without them.</summary>
            public bool IsBelowHealThreshold(Entity unit)
            {
                if (!Healths.HasComponent(unit) || !Stats.HasComponent(unit) || !HealThresholds.HasComponent(unit))
                {
                    return false;
                }

                return (long)Healths[unit].Current * 100 < (long)Stats[unit].Value.MaxHp * HealThresholds[unit].Percent;
            }

            /// <summary>The index of the skill a consumable uses; -1 when the content has no such item or skill.</summary>
            public int FindUseSkill(ContentId itemId, out int itemIndex)
            {
                itemIndex = Content.Value.FindItem(itemId);
                return itemIndex < 0 ? -1 : Content.Value.FindSkill(Content.Value.Items[itemIndex].UseSkillId);
            }

            public bool HasItem(Entity character, ContentId itemId)
            {
                return new InventoryEditor(Inventories[character], Content).CountOf(itemId) > 0;
            }

            public void Act(Entity unit, ContentId skillId, Entity target)
            {
                Act(unit, skillId, target, default);
            }

            /// <summary>
            /// An intent that also uses up one <paramref name="itemId"/> (none for a plain skill). A swinging unit starts
            /// nothing new, so it gets none.
            /// </summary>
            public void Act(Entity unit, ContentId skillId, Entity target, ContentId itemId)
            {
                if (Swings.IsComponentEnabled(unit))
                {
                    return;
                }

                ActionIntents[unit] = new ActionIntent { SkillId = skillId, Target = target, ItemId = itemId };
                ActionIntents.SetComponentEnabled(unit, true);
            }

            /// <summary>Ends the move or attack order; a waiting hand use goes on waiting.</summary>
            public void EndOrder(Entity character)
            {
                var order = ManualOrders[character];
                ManualOrders[character] = new ManualOrder { UseSkillId = order.UseSkillId, UseItemId = order.UseItemId };
            }

            /// <summary>Ends the waiting hand use; the move or attack order goes on.</summary>
            public void ClearUse(Entity character)
            {
                var order = ManualOrders[character];
                order.UseSkillId = default;
                order.UseItemId = default;
                ManualOrders[character] = order;
            }

            public void RefuseUse(Entity character, in FixedString128Bytes reason)
            {
                ClearUse(character);
                if (!Refusals.IsCreated)
                {
                    Refusals = new EntityCommandBuffer(Allocator.Temp);
                }

                new CommandRejections(Refusals).Reject(reason);
            }

            public void Move(Entity unit, float2 targetPosition, float stopDistance)
            {
                MoveIntents[unit] = new MoveIntent { TargetPosition = targetPosition, StopDistance = stopDistance };
                MoveIntents.SetComponentEnabled(unit, true);
            }
        }
    }
}
