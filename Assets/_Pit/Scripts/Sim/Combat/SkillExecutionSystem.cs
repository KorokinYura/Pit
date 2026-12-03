using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Executes each living unit's ActionIntent once: checks the cooldown and, for an intent with an item, that the
    /// skill is the item's use skill (else InvalidTarget) and the user's inventory holds one (else NoItem); resolves the skill's targets (self, an enemy or ally in range, or the
    /// user's group in its location), then requests damage, heals and effects for every target, starts the cooldown and
    /// uses up one item. A damaging hit may crit, rolled per target with the user's crit stats for the attack (the basic
    /// attack pair for its basic attack, else the pair of the skill's DamageKind); heals and effects never crit.
    /// The outcome goes to LastSkillResult; the intent is always disabled.
    /// Units are processed by PersistentId, so the result is deterministic.
    /// Rules callers rely on: an unknown skill gives InvalidTarget; whether the user owns the skill is not checked
    /// (AI and orders only issue the user's own skills); Group skills ignore Range and reach only the user for a unit
    /// without a group; an Ally skill may target the user itself.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(UnitMovementSystem))]
    public partial struct SkillExecutionSystem : ISystem
    {
        private EntityQuery _users;
        private ComponentLookup<PersistentId> _persistentIds;
        private ComponentLookup<Team> _teams;
        private ComponentLookup<LocalTransform> _transforms;
        private ComponentLookup<BodyRadius> _radii;
        private ComponentLookup<FinalStats> _finalStats;
        private ComponentLookup<Dead> _dead;
        private ComponentLookup<ActionIntent> _actionIntents;
        private ComponentLookup<LastSkillResult> _lastResults;
        private ComponentLookup<Character> _characters;
        private ComponentLookup<EnemyUnit> _enemies;
        private ComponentLookup<GroupMember> _groupMembers;
        private BufferLookup<GroupMemberEntry> _groupEntries;
        private BufferLookup<SkillCooldown> _cooldowns;
        private BufferLookup<InventorySlot> _inventories;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _users = SystemAPI.QueryBuilder()
                .WithAll<PersistentId, Team, LocalTransform, BodyRadius, FinalStats, LocationId>()
                .WithAllRW<ActionIntent, LastSkillResult>()
                .WithAllRW<SkillCooldown>()
                .WithDisabled<Dead>()
                .Build();
            state.RequireForUpdate(_users);
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SimRandom>();

            _persistentIds = state.GetComponentLookup<PersistentId>(true);
            _teams = state.GetComponentLookup<Team>(true);
            _transforms = state.GetComponentLookup<LocalTransform>(true);
            _radii = state.GetComponentLookup<BodyRadius>(true);
            _finalStats = state.GetComponentLookup<FinalStats>(true);
            _dead = state.GetComponentLookup<Dead>(true);
            _actionIntents = state.GetComponentLookup<ActionIntent>();
            _lastResults = state.GetComponentLookup<LastSkillResult>();
            _characters = state.GetComponentLookup<Character>(true);
            _enemies = state.GetComponentLookup<EnemyUnit>(true);
            _groupMembers = state.GetComponentLookup<GroupMember>(true);
            _groupEntries = state.GetBufferLookup<GroupMemberEntry>(true);
            _cooldowns = state.GetBufferLookup<SkillCooldown>();
            _inventories = state.GetBufferLookup<InventorySlot>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            UpdateLookups(ref state);

            var rules = SystemAPI.GetSingleton<CombatRules>();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var targets = new NativeList<Entity>(8, Allocator.Temp);

            var users = _users.ToEntityArray(Allocator.Temp);
            users.Sort(new PersistentIdComparer(_persistentIds));
            for (int i = 0; i < users.Length; i++)
            {
                var user = users[i];
                var intent = _actionIntents[user];
                var result = Use(ref state, user, intent, content, rules, tick, ref random, ref targets, ref commands);
                _lastResults[user] = new LastSkillResult { Value = result, SkillId = intent.SkillId };
                _actionIntents.SetComponentEnabled(user, false);
            }

            users.Dispose();
            targets.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private void UpdateLookups(ref SystemState state)
        {
            _persistentIds.Update(ref state);
            _teams.Update(ref state);
            _transforms.Update(ref state);
            _radii.Update(ref state);
            _finalStats.Update(ref state);
            _dead.Update(ref state);
            _actionIntents.Update(ref state);
            _lastResults.Update(ref state);
            _characters.Update(ref state);
            _enemies.Update(ref state);
            _groupMembers.Update(ref state);
            _groupEntries.Update(ref state);
            _cooldowns.Update(ref state);
            _inventories.Update(ref state);
        }

        private SkillUseResult Use(ref SystemState state, Entity user, in ActionIntent intent, BlobAssetReference<ContentBlob> content, in CombatRules rules, uint tick, ref SimRandom random, ref NativeList<Entity> targets, ref EntityCommandBuffer commands)
        {
            int skillIndex = content.Value.FindSkill(intent.SkillId);
            if (skillIndex < 0)
            {
                return SkillUseResult.InvalidTarget;
            }

            ref var skill = ref content.Value.Skills[skillIndex];
            var cooldowns = new SkillCooldownEditor(_cooldowns[user]);
            if (!cooldowns.IsReady(skill.Id, tick))
            {
                return SkillUseResult.OnCooldown;
            }

            bool usesItem = !intent.ItemId.IsNone;
            if (usesItem)
            {
                // An item casts only its own use skill, so a potion is never spent on another skill.
                int itemIndex = content.Value.FindItem(intent.ItemId);
                if (itemIndex < 0 || content.Value.Items[itemIndex].UseSkillId != skill.Id)
                {
                    return SkillUseResult.InvalidTarget;
                }

                if (!_inventories.HasBuffer(user) || new InventoryEditor(_inventories[user], content).CountOf(intent.ItemId) <= 0)
                {
                    return SkillUseResult.NoItem;
                }
            }

            var result = CollectTargets(ref state, user, intent.Target, ref skill, ref targets);
            if (result != SkillUseResult.Used)
            {
                return result;
            }

            var userStats = _finalStats[user].Value;
            bool isBasicAttack = skill.Id == BasicAttackOf(user, content);
            var crit = CritOf(userStats, isBasicAttack, skill.DamageKind);
            for (int i = 0; i < targets.Length; i++)
            {
                var target = targets[i];
                if (skill.DamagePercent > 0)
                {
                    int amount = rules.CalculateDamage(userStats.Attack, skill.DamagePercent, _finalStats[target].Value.Defense);
                    if (rules.RollCrit(ref random, crit.x))
                    {
                        amount = rules.ApplyCrit(amount, crit.y);
                    }

                    var damage = commands.CreateEntity();
                    commands.AddComponent(damage, new DamageRequest { Target = target, Source = user, Amount = amount });
                }

                if (skill.Heals)
                {
                    int amount = rules.CalculateHeal(_finalStats[target].Value.MaxHp, skill.HealPercent, skill.HealAmount);
                    var heal = commands.CreateEntity();
                    commands.AddComponent(heal, new HealRequest { Target = target, Source = user, Amount = amount });
                }

                if (!skill.EffectId.IsNone)
                {
                    var effect = commands.CreateEntity();
                    commands.AddComponent(effect, new ApplyEffectRequest { Target = target, Source = user, EffectId = skill.EffectId, ChancePermille = skill.EffectChancePermille });
                }
            }

            int cooldownTicks = rules.CalculateCooldownTicks(skill.CooldownTicks, isBasicAttack, userStats.AttackSpeed);
            cooldowns.SetReadyTick(skill.Id, tick + (uint)cooldownTicks);
            if (usesItem)
            {
                new InventoryEditor(_inventories[user], content).TryRemove(intent.ItemId, 1);
            }

            return SkillUseResult.Used;
        }

        /// <summary>Fills <paramref name="targets"/> for the skill; returns Used when there is at least one valid target in range.</summary>
        private SkillUseResult CollectTargets(ref SystemState state, Entity user, Entity chosenTarget, ref SkillBlob skill, ref NativeList<Entity> targets)
        {
            targets.Clear();
            switch (skill.Target)
            {
                case SkillTarget.Self:
                    targets.Add(user);
                    return SkillUseResult.Used;

                case SkillTarget.Group:
                    CollectGroup(ref state, user, ref targets);
                    return SkillUseResult.Used;

                case SkillTarget.Enemy:
                case SkillTarget.Ally:
                    return CollectChosenTarget(ref state, user, chosenTarget, ref skill, ref targets);

                default:
                    return SkillUseResult.InvalidTarget;
            }
        }

        /// <summary>The chosen unit when it is alive in the user's location, on the side the skill wants and in range.</summary>
        private SkillUseResult CollectChosenTarget(ref SystemState state, Entity user, Entity chosenTarget, ref SkillBlob skill, ref NativeList<Entity> targets)
        {
            bool wantsEnemy = skill.Target == SkillTarget.Enemy;
            if (!IsAliveInLocationOf(ref state, user, chosenTarget) || (_teams[chosenTarget].Value != _teams[user].Value) != wantsEnemy)
            {
                return SkillUseResult.InvalidTarget;
            }

            if (Body(user).EdgeDistanceTo(Body(chosenTarget)) > skill.Range)
            {
                return SkillUseResult.OutOfRange;
            }

            targets.Add(chosenTarget);
            return SkillUseResult.Used;
        }

        /// <summary>The user and every living member of its group in the same location; an enemy has no group.</summary>
        private void CollectGroup(ref SystemState state, Entity user, ref NativeList<Entity> targets)
        {
            if (!_groupMembers.HasComponent(user) || !_groupEntries.HasBuffer(_groupMembers[user].Group))
            {
                targets.Add(user);
                return;
            }

            var members = _groupEntries[_groupMembers[user].Group];
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (member == user || IsAliveInLocationOf(ref state, user, member))
                {
                    targets.Add(member);
                }
            }
        }

        /// <summary>A unit that exists, is not dead and is in the user's location.</summary>
        private bool IsAliveInLocationOf(ref SystemState state, Entity user, Entity other)
        {
            if (!_teams.HasComponent(other) || _dead.IsComponentEnabled(other))
            {
                return false;
            }

            var entities = state.EntityManager;
            return entities.GetSharedComponent<LocationId>(other).Index == entities.GetSharedComponent<LocationId>(user).Index;
        }

        private UnitBody Body(Entity unit)
        {
            return new UnitBody(_transforms[unit].Position.xy, _radii[unit].Value);
        }

        /// <summary>The crit chance (x) and power (y) of an attack: the basic attack pair, else the skill kind's pair.</summary>
        private int2 CritOf(in StatBlock stats, bool isBasicAttack, SkillDamageKind kind)
        {
            if (isBasicAttack)
            {
                return new int2(stats.BasicCritChance, stats.BasicCritPower);
            }

            return kind == SkillDamageKind.Magic
                ? new int2(stats.MagicCritChance, stats.MagicCritPower)
                : new int2(stats.PhysicalCritChance, stats.PhysicalCritPower);
        }

        /// <summary>The class basic attack of a character or the definition basic attack of an enemy; none otherwise.</summary>
        private ContentId BasicAttackOf(Entity unit, BlobAssetReference<ContentBlob> content)
        {
            if (_characters.HasComponent(unit))
            {
                int classIndex = content.Value.FindClass(_characters[unit].ClassId);
                return classIndex < 0 ? default : content.Value.Classes[classIndex].BasicAttackSkillId;
            }

            if (_enemies.HasComponent(unit))
            {
                int enemyIndex = content.Value.FindEnemy(_enemies[unit].DefinitionId);
                return enemyIndex < 0 ? default : content.Value.Enemies[enemyIndex].BasicAttackSkillId;
            }

            return default;
        }
    }
}
