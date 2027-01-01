using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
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
    /// claimed for their spread groups (ManualOrders.ReserveManualTarget), and so are the enemies that the shots in flight of those
    /// on autobattle are sure to kill (ReserveSureKills).
    /// A manually controlled character carries out its orders (ManualOrders) and without one, or standing by the ally it follows,
    /// attacks enemies by itself (AttackByItself), whether the player watches its group or not; every other character runs
    /// autobattle (spec 5.3): looped skill-bar skills and consumables first (LoopedSkills), then, while no enemy but a
    /// calm passive one (EnemyTemper) is near, the walk to a dead member of its group it could raise
    /// (LoopedSkills.TryFindBodyToWalkTo) and, while its AutoLoot is on, ground loot, then a reachable
    /// enemy of its location picked by the group's target mode (AutobattleTargets), else the one it goes round something after
    /// (ChaseMemory), else, idle, it keeps to its group's leader (defend and focus) or stands (spread). Who goes to raise a member
    /// or for loot spares calm passive enemies with its looped skills too (DecisionContext.SparesCalm). One whose walk to a body or
    /// loot is held up (PathState.IsStuck) or fails goes on as if that weren't there for a while (DroppedTarget) when it can attack;
    /// with nobody to attack or nothing to attack with it walks on and spares nobody. A member on its way back
    /// to its group (Rejoining) decides as a member that is not the leader in defend mode, whatever its group's mode:
    /// GroupLeaders makes it the leader only when every living member is on its way, and RejoinArrivalSystem, earlier in the
    /// tick, has already ended the way of that one. With more unreachable targets than DroppedTarget.Capacity, a walk toward a
    /// new target waits for the failed search's RepathTick (DecisionContext.IsWalkHeld). A character whose AutoAttack is off
    /// never uses its basic attack by itself: it fights at the reach of its looped attack skills and only waits there between them,
    /// as long as waiting would let one of them strike (LoopedSkills.TryFindAttackReach); without any it goes for nobody and keeps
    /// to its leader, in spread too, still picking a target for its other looped skills and, in focus, for its group. Autobattle
    /// looks for enemies and loot only within the character's own SearchRadius (edge distance from its body); a remembered enemy
    /// may be farther. An enemy the character's own shots in flight are sure to kill (SureKills) is left out of all it does by
    /// itself, remembered or not. So is a Dummy, which is no enemy near either.
    /// Every range is a SkillReach (CombatRules.ReachOf): melee range is checked through walls (as for enemies), a skill
    /// that needs a line (SkillBlob.NeedsLine) only with a clear one.
    /// A busy character (BusyUnits) gets no ActionIntent, potions included, until it is free again.
    /// </summary>
    [UpdateInGroup(typeof(SimInputGroup))]
    [UpdateAfter(typeof(EnemyDecisionSystem))]
    public partial struct CharacterDecisionSystem : ISystem
    {
        private EntityQuery _characters;
        private EntityQuery _enemies;
        private EntityQuery _bodies;
        private EntityQuery _groundItems;
        private EntityQuery _groups;
        private EntityQuery _projectiles;
        private SkillUsability _usability;
        private SkillLevels _levels;
        private SkillHits _hits;
        private BusyUnits _busy;
        private ChaseMemory _memory;
        private Stands _stands;
        private AutobattleTargets _targets;
        private LoopedSkills _loopedSkills;
        private ManualOrders _manualOrders;

        /// <summary>Read-only diagnostics: what the latest update's searches for a stand cost. Never used for work.</summary>
        public readonly StandSearchCounts LastStandSearches => _stands.Counts;

        /// <summary>What the next tick's searches for a stand depend on besides components (Stands.QueueTicks); for the state's hash.</summary>
        public readonly int StandQueueTicks => _stands.QueueTicks;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _characters = SystemAPI.QueryBuilder()
                .WithAll<Character, PersistentId, LocalTransform, BodyRadius, LocationId, Control>()
                .WithAll<SearchRadius, AutoAttack, AutoLoot>()
                .WithAll<GroupMember, SkillBarSlot, SkillCooldown, ActiveEffect, InventorySlot, EquipmentSlot>()
                .WithAllRW<ManualOrder, DroppedTarget>()
                .WithAllRW<ChasedTarget, ChosenStand>()
                .WithPresentRW<MoveIntent, ActionIntent>()
                .WithPresent<Swing>()
                .WithDisabled<Dead>()
                .Build();
            _enemies = SystemAPI.QueryBuilder()
                .WithAll<EnemyUnit, PersistentId, LocalTransform, BodyRadius, LocationId>()
                .WithDisabled<Dead>()
                .WithNone<Dummy>()
                .Build();
            _bodies = SystemAPI.QueryBuilder().WithAll<FallenBody, LocationId>().Build();
            _groundItems = SystemAPI.QueryBuilder().WithAll<GroundItem, PersistentId, LocalTransform, LocationId>().Build();
            _groups = SystemAPI.QueryBuilder().WithAll<Group, GroupMemberEntry>().Build();
            _projectiles = SystemAPI.QueryBuilder().WithAll<Projectile>().Build();
            _usability = new SkillUsability(ref state);
            _levels = new SkillLevels(ref state);
            _hits = new SkillHits(ref state);
            _busy = new BusyUnits(ref state);
            _memory = new ChaseMemory(ref state);
            _stands = new Stands(ref state);
            _targets = new AutobattleTargets();
            _loopedSkills = new LoopedSkills();
            _manualOrders = new ManualOrders();
            state.RequireForUpdate(_characters);
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<DecisionRules>();
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<EffectRules>();
            state.RequireForUpdate<ObservedGroup>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<LocationRegistry>();
            state.RequireForUpdate<LastTalk>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        [BurstCompile]
        public void OnDestroy(ref SystemState state)
        {
            _stands.Dispose();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of bodies and of the previous tick's physics world.
            state.CompleteDependency();
            _usability.Update(ref state);
            _levels.Update(ref state);
            _hits.Update(ref state);
            _busy.Update(ref state);
            var rules = SystemAPI.GetSingleton<DecisionRules>();
            var movement = SystemAPI.GetSingleton<MovementRules>();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            _memory.Update(ref state, rules, movement, tick);
            _stands.Update(ref state, rules, movement, tick, rules.StandCellsPerTick);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var radii = SystemAPI.GetComponentLookup<BodyRadius>(true);
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var teams = SystemAPI.GetComponentLookup<Team>(true);
            var groupMembers = SystemAPI.GetComponentLookup<GroupMember>(true);
            var healths = SystemAPI.GetComponentLookup<Health>(true);
            var stats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var groupEntries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var combat = SystemAPI.GetSingleton<CombatRules>();
            var collisionWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var line = new ShotLine(collisionWorld);
            var sensor = new UnitSensor(collisionWorld, movement.SensorMargin, persistentIds, dead, radii, transforms);
            var living = new LivingUnits(teams, dead, state.EntityManager);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var fallenReach = new FallenReach(fallen, SystemAPI.GetComponentLookup<FallenBody>(true), transforms, state.EntityManager);
            var enemyTargets = SystemAPI.GetComponentLookup<EnemyTarget>(true);
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var config = SystemAPI.GetSingleton<SimConfig>();
            var context = new DecisionContext
            {
                Entities = state.EntityManager,
                Rules = rules,
                Tick = tick,
                ReachDistance = movement.WaypointReachDistance,
                RetargetDistance = movement.RetargetDistance,
                LootSafeRadius = config.LootSafeRadius,
                Npcs = SystemAPI.GetComponentLookup<Npc>(true),
                TalkRule = new TalkRule(config),
                Passages = SystemAPI.GetComponentLookup<Passage>(true),
                PassageRule = new PassageRule(config),
                ObservedGroup = SystemAPI.GetSingleton<ObservedGroup>().Group,
                Content = content,
                Sensor = sensor,
                Usability = _usability,
                Levels = _levels,
                Hits = _hits,
                Combat = combat,
                EffectRules = SystemAPI.GetSingleton<EffectRules>(),
                Line = line,
                PersistentIds = persistentIds,
                Transforms = transforms,
                Radii = radii,
                Dead = dead,
                Dummies = SystemAPI.GetComponentLookup<Dummy>(true),
                FallenReach = fallenReach,
                Fallen = fallen,
                Teams = teams,
                Characters = SystemAPI.GetComponentLookup<Character>(true),
                Controls = SystemAPI.GetComponentLookup<Control>(true),
                GroupMembers = groupMembers,
                GroupEntries = groupEntries,
                SkillBars = SystemAPI.GetBufferLookup<SkillBarSlot>(true),
                Effects = SystemAPI.GetBufferLookup<ActiveEffect>(true),
                Paths = SystemAPI.GetComponentLookup<PathState>(true),
                Velocities = SystemAPI.GetComponentLookup<PhysicsVelocity>(true),
                GroundItems = SystemAPI.GetComponentLookup<GroundItem>(true),
                Inventories = SystemAPI.GetBufferLookup<InventorySlot>(true),
                Equipment = SystemAPI.GetBufferLookup<EquipmentSlot>(true),
                Healths = healths,
                Stats = stats,
                HealThresholds = SystemAPI.GetComponentLookup<HealThreshold>(true),
                Manas = SystemAPI.GetComponentLookup<Mana>(true),
                ManaThresholds = SystemAPI.GetComponentLookup<ManaThreshold>(true),
                SearchRadii = SystemAPI.GetComponentLookup<SearchRadius>(true),
                AutoAttacks = SystemAPI.GetComponentLookup<AutoAttack>(true),
                AutoLoots = SystemAPI.GetComponentLookup<AutoLoot>(true),
                Rejoining = SystemAPI.GetComponentLookup<Rejoining>(true),
                ManualOrders = SystemAPI.GetComponentLookup<ManualOrder>(),
                DroppedTargets = SystemAPI.GetComponentLookup<DroppedTarget>(),
                Memory = _memory,
                Stands = _stands,
                MoveIntents = SystemAPI.GetComponentLookup<MoveIntent>(),
                ActionIntents = SystemAPI.GetComponentLookup<ActionIntent>(),
                Swings = SystemAPI.GetComponentLookup<Swing>(true),
                Busy = _busy,
                Tactics = SystemAPI.GetComponentLookup<GroupTactics>(true),
                Picks = new TargetPick(enemyTargets, groupMembers),
                Temper = new EnemyTemper(SystemAPI.GetComponentLookup<EnemyUnit>(true), enemyTargets, SystemAPI.GetComponentLookup<LastAttacker>(true), content, rules, tick),
                HandTargets = new HandUseTarget(sensor, line, combat, transforms, radii, stats),
                Candidates = new NativeList<TargetCandidate>(16, Allocator.Temp),
                HitTargets = new NativeList<Entity>(8, Allocator.Temp),
                RefusedItems = new NativeList<ContentId>(16, Allocator.Temp),
            };
            var groups = _groups.ToEntityArray(Allocator.Temp);
            var groupData = SystemAPI.GetComponentLookup<Group>(true);
            context.Leaders = new GroupLeaders(groups.Length, Allocator.Temp);
            if (!_projectiles.IsEmpty)
            {
                CollectSureKills(ref state, ref context);
            }

            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            context.Stands.EnsureFits(context.Content, registry, locations);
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
                _bodies.SetSharedComponentFilter(filter);
                _groundItems.SetSharedComponentFilter(filter);
                var enemies = _enemies.ToEntityArray(Allocator.Temp);
                var items = _groundItems.ToEntityArray(Allocator.Temp);
                var characters = _characters.ToEntityArray(Allocator.Temp);
                characters.Sort(comparer);
                var map = new NavGridView(context.Content, location.ContentIndex, location.Origin);
                context.LocationIndex = location.Index;
                context.Stands.BeginLocation(filter);
                context.HasBodies = !_bodies.IsEmpty;
                context.HasGroundItems = items.Length > 0;
                context.Leaders.Fill(locationEntity, location.Index, groups, groupData, context.GroupEntries, living, context.Rejoining);
                for (int i = 0; i < characters.Length; i++)
                {
                    _manualOrders.ReserveManualTarget(characters[i], ref context);
                    ReserveSureKills(characters[i], ref context);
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
            _bodies.ResetFilter();
            _groundItems.ResetFilter();
            // The copy's search memory may have grown, and it counted on.
            _stands = context.Stands;
            context.Candidates.Dispose();
            context.HitTargets.Dispose();
            context.RefusedItems.Dispose();
            context.Leaders.Dispose();
            context.SureKills.Dispose();
            groups.Dispose();
            if (context.Refusals.IsCreated)
            {
                context.Refusals.Playback(state.EntityManager);
                context.Refusals.Dispose();
            }

            if (!context.Arrivals.IsEmpty)
            {
                context.Arrivals.Playback(state.EntityManager, ref SystemAPI.GetSingletonRW<LastTalk>().ValueRW);
            }
        }

        /// <summary>The one look of a tick at the shots in flight, in every location.</summary>
        private void CollectSureKills(ref SystemState state, ref DecisionContext context)
        {
            foreach (var projectile in SystemAPI.Query<RefRO<Projectile>>())
            {
                ref readonly var shot = ref projectile.ValueRO;
                // Enemies' shots leave nobody out.
                if (shot.SourceTeam == TeamKind.Players)
                {
                    context.SureKills.Add(shot, ref context.Hits, ref context.Content.Value, context.Combat);
                }
            }

            context.SureKills.Settle(context.Healths, SystemAPI.GetComponentLookup<LedOut>(true));
        }

        /// <summary>
        /// Spread: a character on autobattle claims the enemies its own shots are sure to kill before anyone decides, so it doesn't
        /// swap targets with a member that has another one. One under manual control claims only whom it is ordered to attack.
        /// </summary>
        private void ReserveSureKills(Entity character, ref DecisionContext context)
        {
            var kills = context.SureKills.Of(character);
            if (kills.Length == 0 || context.IsUnderOrders(character))
            {
                return;
            }

            var group = context.GroupMembers[character].Group;
            if (ModeOf(character, group, ref context) != GroupTargetMode.Spread)
            {
                return;
            }

            for (int i = 0; i < kills.Length; i++)
            {
                context.Leaders.Claim(group, kills[i], SpreadClaimKind.SureKill);
            }
        }

        /// <summary>The group's mode; on its way back to its group a character fights near the leader and walks to it, whatever that is.</summary>
        private GroupTargetMode ModeOf(Entity character, Entity group, ref DecisionContext context)
        {
            return !context.Rejoining.IsComponentEnabled(character) && context.Tactics.TryGetComponent(group, out var tactics)
                ? tactics.Mode
                : GroupTargetMode.Defend;
        }

        private void Decide(Entity character, in NavGridView map, NativeArray<Entity> enemies, NativeArray<Entity> items, ref DecisionContext context)
        {
            if (context.Content.Value.FindClass(context.Characters[character].ClassId) < 0)
            {
                // A class removed from content since the character was saved: nothing sensible to do.
                context.MoveIntents.SetComponentEnabled(character, false);
                return;
            }

            var basicAttackId = default(WeaponAttack).Of(context.Characters[character].ClassId, context.Equipment[character], ref context.Content.Value);
            ref var basicAttack = ref context.Content.Value.Skills[context.Content.Value.FindSkill(basicAttackId)];
            if (context.IsUnderOrders(character))
            {
                if (!_manualOrders.TryCarryOut(character, map, enemies, ref basicAttack, ref context))
                {
                    AttackByItself(character, map, enemies, ref basicAttack, ref context);
                }

                return;
            }

            var group = context.GroupMembers[character].Group;
            var mode = ModeOf(character, group, ref context);
            // Spread searches only from the character itself and, idle, stands: it keeps to no leader.
            var leader = mode == GroupTargetMode.Spread ? Entity.Null : ReachableLeader(character, group, map, ref context);
            bool usesBasicAttack = context.AutoAttacks[character].IsOn;
            var attackReach = default(SkillReach);
            bool waitsForSkills = !usesBasicAttack && _loopedSkills.TryFindAttackReach(character, ref context, out attackReach);
            if (!waitsForSkills)
            {
                attackReach = context.ReachOf(character, ref basicAttack, 1);
            }

            bool attacksByItself = usesBasicAttack || waitsForSkills;
            var target = FindTarget(character, group, mode, leader, map, enemies, attackReach, ref context, out bool isRemembered);
            if (context.Leaders.IsLeader(character, group))
            {
                context.Leaders.SetLeaderTarget(group, target);
            }

            bool canAttack = attacksByItself && target != Entity.Null;
            bool walksToBody = TryFindBody(character, map, canAttack, ref context, out var member, out var lying, out var raiseReach);
            bool mayLoot = !walksToBody && context.AutoLoots[character].IsOn && context.HasGroundItems && !context.IsThreatNear;
            bool isTargetCalm = (walksToBody || mayLoot) && target != Entity.Null && context.Temper.IsCalmPassive(target);
            // One search for loot a decision: before the skills only where they could strike or mind somebody calm, else after them.
            bool looksForLootFirst = mayLoot && (isTargetCalm || context.IsEnemyNear);
            var lootPosition = default(float2);
            bool walksToLoot = looksForLootFirst && TryFindLoot(character, map, items, canAttack, ref context, out lootPosition);
            // One that can't attack gives neither up: held up there, or with no way found, it uses what it has on the calm ones too.
            context.SparesCalm = (walksToBody && (canAttack || !context.IsStuckOnWayTo(character, context.Stands.PlaceToReach(character, member, lying.Position))))
                || (walksToLoot && (canAttack || !(context.IsStuckOnWayTo(character, lootPosition) || context.HasWalkFailedTo(character, lootPosition))));
            var struck = context.SparesCalm && isTargetCalm ? Entity.Null : target;
            if (mode == GroupTargetMode.Spread && attacksByItself)
            {
                ClaimForSpread(group, struck, ref context);
            }

            if (_loopedSkills.TryUseLoopedSkill(character, struck, ref context))
            {
                if (isRemembered)
                {
                    // Used on the way, also on the target itself: the character may walk on in this tick, so it is paid for.
                    context.Memory.Spend(character);
                }

                if (target != Entity.Null)
                {
                    context.Stands.ForgetWhenCovered(character, target, context.Body(target), context.Line);
                }

                return;
            }

            // The two walks elsewhere leave the memory as it is: the character follows nobody meanwhile.
            if (walksToBody)
            {
                context.WalkIntoReach(character, member, lying, raiseReach, map, true);
                return;
            }

            if (walksToLoot || (mayLoot && !looksForLootFirst && TryFindLoot(character, map, items, canAttack, ref context, out lootPosition)))
            {
                context.Stands.Forget(character);
                context.Move(character, lootPosition, 0f);
                return;
            }

            if (!attacksByItself)
            {
                // It has nothing to attack with by itself, so whom it picked is no reason to leave its group, spread or not.
                context.Memory.Forget(character);
                context.Stands.Forget(character);
                var followed = mode == GroupTargetMode.Spread ? ReachableLeader(character, group, map, ref context) : leader;
                context.KeepTo(character, followed, context.Rules.RegroupDistance, context.Rules.RegroupStopDistance);
                return;
            }

            if (target == Entity.Null)
            {
                context.Stands.Forget(character);
                context.KeepTo(character, leader, context.Rules.RegroupDistance, context.Rules.RegroupStopDistance);
                return;
            }

            bool mayWalk = !context.IsWalkHeld(character);
            bool isCovered = waitsForSkills
                ? context.WalkIntoReach(character, target, context.Body(target), attackReach, map, mayWalk)
                : context.Engage(character, target, ref basicAttack, map, mayWalk);
            KeepMemory(character, target, isCovered, isRemembered, ref context);
        }

        /// <summary>
        /// A character under manual control with neither an order nor a hand use, or standing by the ally it follows
        /// (ManualOrders.TryCarryOut): while its AutoAttack is on it goes for the enemy it attacked last or the nearest one
        /// (AutobattleTargets.FindNearestTarget), else the one it remembers, with its basic attack as an attack order does; with
        /// nobody, or off, it stands where it is. While it holds its place (ManualOrder.IsHoldingPlace) it attacks only whom it
        /// covers from there and remembers nobody. In spread it claims nobody.
        /// </summary>
        private void AttackByItself(Entity character, in NavGridView map, NativeArray<Entity> enemies, ref SkillBlob basicAttack, ref DecisionContext context)
        {
            var target = Entity.Null;
            bool isRemembered = false;
            if (context.AutoAttacks[character].IsOn)
            {
                var attackReach = context.ReachOf(character, ref basicAttack, 1);
                var order = context.ManualOrders[character];
                if (order.IsHoldingPlace)
                {
                    target = _targets.FindCoveredTarget(character, order.AutoTarget, map, enemies, attackReach, ref context);
                }
                else
                {
                    var picked = _targets.FindNearestTarget(character, order.AutoTarget, context.Rules.AutoAttackRadius, map, enemies, attackReach, ref context);
                    target = PickedOrRemembered(character, picked, Entity.Null, map, attackReach, ref context, out isRemembered);
                }
            }

            context.SetAutoTarget(character, target);
            if (target == Entity.Null)
            {
                context.Stay(character);
                return;
            }

            bool isCovered = context.Engage(character, target, ref basicAttack, map, !context.IsWalkHeld(character));
            KeepMemory(character, target, isCovered, isRemembered, ref context);
        }

        /// <summary>What a tick in which the character went for its target means for the memory of a chase.</summary>
        private void KeepMemory(Entity character, Entity target, bool isCovered, bool isRemembered, ref DecisionContext context)
        {
            if (isCovered)
            {
                // It stands within the reach it fights at: the way round is over.
                context.Memory.Forget(character);
            }
            else if (isRemembered)
            {
                context.Memory.Spend(character);
            }
            else
            {
                context.Memory.Remember(character, target, context.Body(character), context.Body(target).Position);
            }
        }

        /// <summary>
        /// The enemy the group's mode picks (AutobattleTargets.FindReachableTarget), else the one the character remembers
        /// (TryFindRemembered), which from there on counts as a picked one. Entity.Null without either.
        /// </summary>
        private Entity FindTarget(Entity character, Entity group, GroupTargetMode mode, Entity leader, in NavGridView map, NativeArray<Entity> enemies, in SkillReach attackReach, ref DecisionContext context, out bool isRemembered)
        {
            var picked = _targets.FindReachableTarget(character, group, mode, leader, map, enemies, attackReach, ref context);
            return PickedOrRemembered(character, picked, leader, map, attackReach, ref context, out isRemembered);
        }

        /// <summary>
        /// Keeps the enemy a character goes for from the group's other members. Not for one that attacks nobody by itself, nor for
        /// an enemy it spares now: the others would leave that one alone.
        /// </summary>
        private void ClaimForSpread(Entity group, Entity enemy, ref DecisionContext context)
        {
            if (enemy != Entity.Null && context.Leaders.ClaimOn(group, enemy) == SpreadClaimKind.None)
            {
                context.Leaders.Claim(group, enemy, SpreadClaimKind.Attacked);
            }
        }

        /// <summary>
        /// The picked enemy, which ends the memory of any other; with none, the one the character remembers
        /// (AutobattleTargets.TryFindRemembered). With neither, whatever was remembered is forgotten.
        /// </summary>
        private Entity PickedOrRemembered(Entity character, Entity picked, Entity leader, in NavGridView map, in SkillReach attackReach, ref DecisionContext context, out bool isRemembered)
        {
            isRemembered = false;
            if (picked != Entity.Null)
            {
                context.Memory.ForgetOthers(character, picked);
                return picked;
            }

            isRemembered = _targets.TryFindRemembered(character, leader, map, attackReach, ref context, out var target);
            if (!isRemembered)
            {
                context.Memory.Forget(character);
            }

            return target;
        }

        /// <summary>
        /// The group's leader in this location when the character is not the leader itself and can walk to it
        /// (DecisionContext.CanWalkTo); Entity.Null otherwise, so the leader itself and a member that can't reach it act
        /// on their own.
        /// </summary>
        private Entity ReachableLeader(Entity character, Entity group, in NavGridView map, ref DecisionContext context)
        {
            var leader = context.Leaders.LeaderOf(group);
            if (leader == Entity.Null || leader == character)
            {
                return Entity.Null;
            }

            return context.CanWalkTo(character, leader, map) ? leader : Entity.Null;
        }

        /// <summary>
        /// The dead member the character would go to raise now (LoopedSkills.TryFindBodyToWalkTo), only while no living enemy but
        /// calm passive ones is near (DecisionContext.IsThreatNear).
        /// </summary>
        private bool TryFindBody(Entity character, in NavGridView map, bool canAttack, ref DecisionContext context, out Entity member, out UnitBody lying, out SkillReach reach)
        {
            if (context.HasBodies && !context.IsThreatNear)
            {
                return _loopedSkills.TryFindBodyToWalkTo(character, map, canAttack, ref context, out member, out lying, out reach);
            }

            member = Entity.Null;
            lying = default;
            reach = default;
            return false;
        }

        /// <summary>
        /// Where the nearest reachable ground item (ties by PersistentId) lies within the character's search radius (edge distance
        /// from its body to the item) that its inventory can take. Asked only for a character whose AutoLoot is on, and only while no
        /// living enemy of the location but calm passive ones, within the search radius or not, is within LootSafeRadius
        /// (DecisionContext.IsThreatNear).
        /// A character that <paramref name="canAttack"/> drops one its walk is held up at or just failed to (DecisionContext.DropHeldUp) and
        /// looks for no loot at all while it waits: more may lie behind the same blocked way. One with nobody to attack walks there all the same.
        /// </summary>
        private bool TryFindLoot(Entity character, in NavGridView map, NativeArray<Entity> items, bool canAttack, ref DecisionContext context, out float2 lootPosition)
        {
            lootPosition = default;
            var loot = Entity.Null;
            var body = context.Body(character);
            float searchRadius = context.SearchRadii[character].Value;
            if (canAttack && context.HasDroppedItem(character))
            {
                return false;
            }

            var inventory = new InventoryEditor(context.Inventories[character], context.Content);
            // Asking the bag reads all its slots, so it is asked last and refuses a kind of item once.
            context.RefusedItems.Clear();
            var startCell = map.ToCell(body.Position);
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < items.Length; i++)
            {
                var position = context.Transforms[items[i]].Position.xy;
                float distance = math.distance(body.Position, position);
                if (distance > nearestDistance || body.EdgeDistanceTo(position) > searchRadius)
                {
                    continue;
                }

                bool isNearer = distance < nearestDistance || context.PersistentIds[items[i]].Value < context.PersistentIds[loot].Value;
                var itemId = context.GroundItems[items[i]].ItemId;
                if (!isNearer || context.RefusedItems.Contains(itemId) || !map.AreConnected(startCell, map.ToCell(position)))
                {
                    continue;
                }

                if (!inventory.CanAcceptAny(itemId))
                {
                    context.RefusedItems.Add(itemId);
                    continue;
                }

                loot = items[i];
                lootPosition = position;
                nearestDistance = distance;
            }

            if (loot != Entity.Null && canAttack && (context.IsStuckOnWayTo(character, lootPosition) || context.HasWalkJustFailedTo(character, lootPosition)))
            {
                context.DropHeldUp(character, loot);
                return false;
            }

            return loot != Entity.Null;
        }
    }
}
