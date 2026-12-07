using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Executes each living unit's ActionIntent once by starting a swing: a unit still swinging gets Swinging; otherwise
    /// it checks the cooldown and, for an intent with an item, that the skill is the item's use skill (else InvalidTarget)
    /// and the user's inventory holds one (else NoItem); then that the skill reaches a target now (SkillHits: self, an
    /// enemy or ally in range, or the user's group in its location). A usable intent starts the cooldown, uses up one item
    /// and enables the user's Swing, whose impact comes after the skill's ImpactTicks scaled by the user's AttackSpeed
    /// (basic attack, Physical) or CastSpeed (Magic), or at once for an intent with an item; SkillImpactSystem lands it.
    /// The outcome goes to LastSkillResult; the intent is always disabled.
    /// Units are processed by PersistentId, so the result is deterministic.
    /// Rules callers rely on: an unknown skill gives InvalidTarget; whether the user owns the skill is not checked
    /// (AI and orders only issue the user's own skills).
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(UnitMovementSystem))]
    public partial struct SkillExecutionSystem : ISystem
    {
        private EntityQuery _users;
        private ComponentLookup<PersistentId> _persistentIds;
        private ComponentLookup<FinalStats> _finalStats;
        private ComponentLookup<ActionIntent> _actionIntents;
        private ComponentLookup<LastSkillResult> _lastResults;
        private ComponentLookup<Swing> _swings;
        private BufferLookup<SkillCooldown> _cooldowns;
        private BufferLookup<InventorySlot> _inventories;
        private SkillHits _hits;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _users = SystemAPI.QueryBuilder()
                .WithAll<PersistentId, Team, LocalTransform, BodyRadius, FinalStats, LocationId>()
                .WithAllRW<ActionIntent, LastSkillResult>()
                .WithAllRW<SkillCooldown>()
                .WithPresentRW<Swing>()
                .WithDisabled<Dead>()
                .Build();
            state.RequireForUpdate(_users);
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();

            _persistentIds = state.GetComponentLookup<PersistentId>(true);
            _finalStats = state.GetComponentLookup<FinalStats>(true);
            _actionIntents = state.GetComponentLookup<ActionIntent>();
            _lastResults = state.GetComponentLookup<LastSkillResult>();
            _swings = state.GetComponentLookup<Swing>();
            _cooldowns = state.GetBufferLookup<SkillCooldown>();
            _inventories = state.GetBufferLookup<InventorySlot>();
            _hits = new SkillHits(ref state);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            UpdateLookups(ref state);

            var rules = SystemAPI.GetSingleton<CombatRules>();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var targets = new NativeList<Entity>(8, Allocator.Temp);

            var users = _users.ToEntityArray(Allocator.Temp);
            users.Sort(new PersistentIdComparer(_persistentIds));
            for (int i = 0; i < users.Length; i++)
            {
                var user = users[i];
                var intent = _actionIntents[user];
                var result = Use(user, intent, content, rules, tick, ref targets);
                _lastResults[user] = new LastSkillResult { Value = result, SkillId = intent.SkillId };
                _actionIntents.SetComponentEnabled(user, false);
            }

            users.Dispose();
            targets.Dispose();
        }

        private void UpdateLookups(ref SystemState state)
        {
            _persistentIds.Update(ref state);
            _finalStats.Update(ref state);
            _actionIntents.Update(ref state);
            _lastResults.Update(ref state);
            _swings.Update(ref state);
            _cooldowns.Update(ref state);
            _inventories.Update(ref state);
            _hits.Update(ref state);
        }

        private SkillUseResult Use(Entity user, in ActionIntent intent, BlobAssetReference<ContentBlob> content, in CombatRules rules, uint tick, ref NativeList<Entity> targets)
        {
            if (_swings.IsComponentEnabled(user))
            {
                return SkillUseResult.Swinging;
            }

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

            var result = _hits.CollectTargets(user, intent.Target, ref skill, ref targets);
            if (result != SkillUseResult.Used)
            {
                return result;
            }

            var userStats = _finalStats[user].Value;
            bool isBasicAttack = _hits.IsBasicAttack(user, skill.Id, content);
            int cooldownTicks = rules.CalculateCooldownTicks(skill.CooldownTicks, isBasicAttack, userStats.AttackSpeed);
            cooldowns.SetReadyTick(skill.Id, tick + (uint)cooldownTicks);
            if (usesItem)
            {
                new InventoryEditor(_inventories[user], content).TryRemove(intent.ItemId, 1);
            }

            // A consumable stays instant; an attack's swing is timed by attack speed, a magic skill's cast by cast speed.
            int speed = rules.SwingSpeedOf(userStats, isBasicAttack, skill.Kind);
            int impactTicks = usesItem ? 0 : rules.CalculateImpactTicks(skill.ImpactTicks, speed);
            _swings[user] = new Swing { SkillId = skill.Id, Target = intent.Target, ItemId = intent.ItemId, StartTick = tick, ImpactTick = tick + (uint)impactTicks };
            _swings.SetComponentEnabled(user, true);
            return SkillUseResult.Used;
        }
    }
}
