using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Executes each living unit's ActionIntent once by starting a swing: a unit still swinging, charging or pushed (BusyUnits)
    /// gets Swinging; otherwise SkillUsability says whether the user can use the skill now (its cooldown, its mana, the intent's item), then
    /// SkillHits whether the skill reaches a target now (self, an enemy or ally in range, no nearer than the skill's MinRange
    /// (TooClose) and with a clear line there for a skill that needs one, any enemy around or in the cone toward the intent's target, whose
    /// direction the swing keeps, or the user's group in its location; a use at a place, ActionIntent.Aim, needs nobody, only such a
    /// clear line there) and, for a buff and nothing more, whether any of them would take it (StrongerEffectActive when
    /// none would: exclusive buffs), before any cooldown, mana or item is spent. A usable intent starts the cooldown, takes the
    /// skill's mana cost (not given back when the hit is wasted; a user without mana, an enemy, pays none), uses up one item and
    /// enables the user's Swing, whose impact comes after the skill's ImpactTicks scaled by the user's AttackSpeed (basic attack,
    /// Physical) or CastSpeed (Magic), or at once for an intent with an item; SkillImpactSystem lands it. The swing counts at the
    /// level SkillLevels gives when it starts (the item's EffectPriority for an intent with an item, whose use skill has one
    /// level): the cooldown and the cost are that level's, and Swing.Level keeps it for the impact. What the user's upgrades add
    /// to the skill is asked then too (SkillUpgrades) and kept in Swing.HitsLeft and Swing.ExtraAreaRadius. A basic attack with a
    /// weapon in each hand has two hits (Swing.IsDual), with the hands' parts of the attack fixed here, and
    /// is slower by StatRules.CalculatePairTicks, its cooldown too.
    /// A charge (SkillBlob.IsCharge) needs a way its user's body fits through, spends the same, and enables the user's Charge
    /// instead of the Swing: ChargeSystem starts the blow on arrival.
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
        private ComponentLookup<Charge> _charges;
        private BusyUnits _busy;
        private ComponentLookup<Mana> _mana;
        private ComponentLookup<HeldWeapons> _weapons;
        private BufferLookup<SkillCooldown> _cooldowns;
        private BufferLookup<InventorySlot> _inventories;
        private SkillUsability _usability;
        private SkillLevels _levels;
        private SkillUpgrades _upgrades;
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
            state.RequireForUpdate<EffectRules>();
            state.RequireForUpdate<StatRules>();
            state.RequireForUpdate<RegenRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
            state.RequireForUpdate<MovementRules>();

            _persistentIds = state.GetComponentLookup<PersistentId>(true);
            _finalStats = state.GetComponentLookup<FinalStats>(true);
            _actionIntents = state.GetComponentLookup<ActionIntent>();
            _lastResults = state.GetComponentLookup<LastSkillResult>();
            _swings = state.GetComponentLookup<Swing>();
            _charges = state.GetComponentLookup<Charge>();
            _busy = new BusyUnits(ref state);
            _mana = state.GetComponentLookup<Mana>();
            _weapons = state.GetComponentLookup<HeldWeapons>(true);
            _cooldowns = state.GetBufferLookup<SkillCooldown>();
            _inventories = state.GetBufferLookup<InventorySlot>();
            _usability = new SkillUsability(ref state);
            _levels = new SkillLevels(ref state);
            _upgrades = new SkillUpgrades(ref state);
            _hits = new SkillHits(ref state);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of bodies and of the previous tick's physics world.
            state.CompleteDependency();
            UpdateLookups(ref state);

            var rules = SystemAPI.GetSingleton<CombatRules>();
            var effectRules = SystemAPI.GetSingleton<EffectRules>();
            var statRules = SystemAPI.GetSingleton<StatRules>();
            var regen = SystemAPI.GetSingleton<RegenRules>();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            float deltaTime = SystemAPI.Time.DeltaTime;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var collisionWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var line = new ShotLine(collisionWorld);
            var sensor = new UnitSensor(
                collisionWorld,
                SystemAPI.GetSingleton<MovementRules>().SensorMargin,
                _persistentIds,
                SystemAPI.GetComponentLookup<Dead>(true),
                SystemAPI.GetComponentLookup<BodyRadius>(true),
                SystemAPI.GetComponentLookup<LocalTransform>(true));
            var targets = new NativeList<Entity>(8, Allocator.Temp);

            var users = _users.ToEntityArray(Allocator.Temp);
            users.Sort(new PersistentIdComparer(_persistentIds));
            for (int i = 0; i < users.Length; i++)
            {
                var user = users[i];
                var intent = _actionIntents[user];
                var result = Use(user, intent, content, rules, effectRules, statRules, regen, line, sensor, tick, deltaTime, ref targets);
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
            _charges.Update(ref state);
            _busy.Update(ref state);
            _mana.Update(ref state);
            _weapons.Update(ref state);
            _cooldowns.Update(ref state);
            _inventories.Update(ref state);
            _usability.Update(ref state);
            _levels.Update(ref state);
            _upgrades.Update(ref state);
            _hits.Update(ref state);
        }

        private SkillUseResult Use(Entity user, in ActionIntent intent, BlobAssetReference<ContentBlob> content, in CombatRules rules, in EffectRules effectRules, in StatRules statRules, in RegenRules regen, in ShotLine line, UnitSensor sensor, uint tick, float deltaTime, ref NativeList<Entity> targets)
        {
            if (_busy.IsBusy(user))
            {
                return SkillUseResult.Swinging;
            }

            int skillIndex = content.Value.FindSkill(intent.SkillId);
            if (skillIndex < 0)
            {
                return SkillUseResult.InvalidTarget;
            }

            ref var skill = ref content.Value.Skills[skillIndex];
            var refusal = _usability.Check(user, ref skill, intent.ItemId, content, tick);
            if (refusal != SkillUseResult.None)
            {
                return refusal;
            }

            int level = _levels.LevelOfUse(user, ref skill, intent.ItemId, ref content.Value);
            var result = _hits.CollectStartTargets(user, intent.Target, intent.Aim, ref skill, level, content, rules, effectRules, line, sensor, ref targets);
            if (result != SkillUseResult.Used)
            {
                return result;
            }

            bool usesItem = !intent.ItemId.IsNone;
            var userStats = _finalStats[user].Value;
            int cooldownTicks = rules.CalculateCooldownTicks(skill.AtLevel(level).CooldownTicks, skill.IsBasicAttack, userStats.AttackSpeed);
            int mainHandShare = skill.IsBasicBlow && _weapons.TryGetComponent(user, out var weapons) ? statRules.MainHandShareOf(weapons) : 0;
            bool isDual = mainHandShare > 0;
            if (isDual)
            {
                cooldownTicks = statRules.CalculatePairTicks(cooldownTicks);
            }

            new SkillCooldownEditor(_cooldowns[user]).SetReadyTick(skill.Id, tick + (uint)cooldownTicks);
            SpendMana(user, skill.AtLevel(level).ManaCost, userStats.MaxMana, regen);
            if (usesItem)
            {
                new InventoryEditor(_inventories[user], content).TryRemove(intent.ItemId, 1);
            }

            if (skill.IsCharge)
            {
                _charges[user] = new Charge
                {
                    Target = intent.Target,
                    SkillId = skill.Id,
                    Level = level,
                    EndTick = tick + (uint)rules.CalculateChargeTicks(_hits.EdgeDistanceBetween(user, intent.Target), skill.ChargeSpeed, deltaTime),
                };
                _charges.SetComponentEnabled(user, true);
                return SkillUseResult.Used;
            }

            // A consumable stays instant; an attack's swing is timed by attack speed, a magic skill's cast by cast speed.
            int speed = rules.SwingSpeedOf(userStats, skill.IsBasicAttack, skill.Kind);
            int impactTicks = usesItem ? 0 : rules.CalculateImpactTicks(skill.ImpactTicks, speed);
            if (isDual)
            {
                impactTicks = statRules.CalculatePairTicks(impactTicks);
            }

            var bonus = _upgrades.Of(user, ref skill, content);
            _swings[user] = new Swing
            {
                SkillId = skill.Id,
                Target = intent.Target,
                Aim = intent.Aim,
                ItemId = intent.ItemId,
                StartTick = tick,
                ImpactTick = tick + (uint)impactTicks,
                Level = level,
                Direction = _hits.DirectionOf(user, intent.Target, intent.Aim, ref skill),
                // The bake gives a basic attack one hit and no upgrades.
                HitsLeft = isDual ? 1 : skill.HitCount + bonus.Hits - 1,
                ExtraAreaRadius = bonus.AreaRadius,
                EffectUpgradeId = bonus.EffectUpgradeId,
                MainHandShare = mainHandShare,
                FollowsTarget = !intent.Aim.IsPlace && skill.OutlivesTarget(bonus.AreaRadius),
            };
            _swings.SetComponentEnabled(user, true);
            return SkillUseResult.Used;
        }

        /// <summary>Written only for a cost, so a free skill doesn't mark the mana as changed; a unit without mana pays nothing.</summary>
        private void SpendMana(Entity user, int cost, int maxMana, in RegenRules regen)
        {
            if (cost > 0 && _mana.TryGetComponent(user, out var mana))
            {
                _mana[user] = regen.Spend(mana, cost, maxMana);
            }
        }
    }
}
