using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Loot;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Per-update values, lookups and scratch memory shared by every character CharacterDecisionSystem decides this tick
    /// and by the parts it decides with (AutobattleTargets, LoopedSkills, ManualOrders), and the intents they write. It is
    /// large: pass it by ref. Enemies have their own, EnemyDecisionContext.
    /// </summary>
    internal struct DecisionContext
    {
        public EntityManager Entities;
        public DecisionRules Rules;
        public int LocationIndex;
        public uint Tick;
        public float ReachDistance;
        /// <summary>MovementRules.RetargetDistance: how near the goal of a failed search an enemy is dropped (AutobattleTargets).</summary>
        public float RetargetDistance;
        public float LootSafeRadius;
        public Entity ObservedGroup;
        public BlobAssetReference<ContentBlob> Content;
        public UnitSensor Sensor;
        public SkillUsability Usability;
        /// <summary>The level a use counts at, so the level its buff would land at.</summary>
        public SkillLevels Levels;
        /// <summary>The targets a hand use would start on (SkillHits.CollectStartTargets), as the swing start finds them.</summary>
        public SkillHits Hits;
        public CombatRules Combat;
        /// <summary>Asked only through SkillReach.Covers: every question is a ray.</summary>
        public ShotLine Line;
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
        public BufferLookup<ActiveEffect> Effects;
        public ComponentLookup<PathState> Paths;
        /// <summary>Velocities after the last physics step, i.e. how the body actually moved.</summary>
        public ComponentLookup<PhysicsVelocity> Velocities;
        public ComponentLookup<GroundItem> GroundItems;
        public BufferLookup<InventorySlot> Inventories;
        /// <summary>What decides a character's basic attack (WeaponAttack).</summary>
        public BufferLookup<EquipmentSlot> Equipment;
        public ComponentLookup<Health> Healths;
        public ComponentLookup<Mana> Manas;
        public ComponentLookup<FinalStats> Stats;
        public ComponentLookup<HealThreshold> HealThresholds;
        public ComponentLookup<ManaThreshold> ManaThresholds;
        public ComponentLookup<SearchRadius> SearchRadii;
        public ComponentLookup<BasicAttackUse> BasicAttackUses;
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
        public NativeList<TargetCandidate> Candidates;
        /// <summary>Scratch for Hits' target lists.</summary>
        public NativeList<Entity> HitTargets;
        /// <summary>Edge distance to the nearest living enemy of the location, beyond the search radius too; float.MaxValue with none.</summary>
        public float NearestEnemyDistance;

        /// <summary>
        /// A living enemy of the location, a target or not, is within LootSafeRadius of the character being decided on
        /// autobattle (NearestEnemyDistance, measured from current positions just before by AutobattleTargets).
        /// </summary>
        public bool IsEnemyNear => NearestEnemyDistance <= LootSafeRadius;

        public bool IsLeader(Entity character)
        {
            return Leaders.IsLeader(character, GroupMembers[character].Group);
        }

        /// <summary>Manually controlled and in the observed group: it follows its ManualOrder instead of autobattle.</summary>
        public bool IsFollowingOrders(Entity character)
        {
            return ObservedGroup != Entity.Null && GroupMembers[character].Group == ObservedGroup && Controls[character].Mode == ControlMode.Manual;
        }

        /// <summary>The members a Group or Ally skill reaches, from this context's lookups.</summary>
        public GroupReach Reach => new GroupReach(new LivingUnits(Teams, Dead, Entities), Transforms, Radii, Entities);

        public UnitBody Body(Entity unit)
        {
            return new UnitBody(Transforms[unit].Position.xy, Radii[unit].Value);
        }

        /// <summary>How far the skill reaches in this unit's hands (CombatRules.ReachOf with its final stats).</summary>
        public SkillReach ReachOf(Entity unit, ref SkillBlob skill)
        {
            return Combat.ReachOf(ref skill, Stats.GetRefRO(unit).ValueRO.Value);
        }

        /// <summary>
        /// Whether an application of the effect at <paramref name="level"/> is worth casting on the unit
        /// (ExclusiveEffects.WouldGain): it holds neither the effect nor one of its group at that level or higher, so the
        /// unit would take it and it is no equal recast before the held one ends. An effect id of none counts as missing,
        /// so a skill without an effect is always worth using.
        /// </summary>
        public bool WantsEffect(Entity unit, ContentId effectId, int level)
        {
            return effectId.IsNone || default(ExclusiveEffects).WouldGain(Effects[unit], effectId, level, ref Content.Value);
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

        /// <summary>Mana * 100 below MaxMana * ManaThreshold.Percent; false for a unit without them.</summary>
        public bool IsBelowManaThreshold(Entity unit)
        {
            if (!Manas.HasComponent(unit) || !Stats.HasComponent(unit) || !ManaThresholds.HasComponent(unit))
            {
                return false;
            }

            return (long)Manas[unit].Current * 100 < (long)Stats[unit].Value.MaxMana * ManaThresholds[unit].Percent;
        }

        /// <summary>
        /// Nothing refuses the skill now (SkillUsability); <paramref name="itemId"/> is the consumable used up, none for a
        /// plain skill.
        /// </summary>
        public bool CanUse(Entity unit, ref SkillBlob skill, ContentId itemId)
        {
            return Usability.Check(unit, ref skill, itemId, Content, Tick) == SkillUseResult.None;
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
            Act(unit, skillId, target, itemId, default);
        }

        /// <summary>
        /// The same with a place an aimed skill goes to instead of a target (<paramref name="aim"/>, within its reach; none for any
        /// other use).
        /// </summary>
        public void Act(Entity unit, ContentId skillId, Entity target, ContentId itemId, in SkillAim aim)
        {
            if (Swings.IsComponentEnabled(unit))
            {
                return;
            }

            ActionIntents[unit] = new ActionIntent { SkillId = skillId, Target = target, ItemId = itemId, Aim = aim };
            ActionIntents.SetComponentEnabled(unit, true);
        }

        /// <summary>Ends the move or attack order; a waiting hand use goes on waiting.</summary>
        public void EndOrder(Entity character)
        {
            var order = ManualOrders[character];
            ManualOrders[character] = new ManualOrder { UseSkillId = order.UseSkillId, UseItemId = order.UseItemId, UseAim = order.UseAim };
        }

        /// <summary>Ends the waiting hand use; the move or attack order goes on.</summary>
        public void ClearUse(Entity character)
        {
            var order = ManualOrders[character];
            order.UseSkillId = default;
            order.UseItemId = default;
            order.UseAim = default;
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

        /// <summary>
        /// Basic attack when its reach covers the target and it is usable, hold when it covers it and is not usable, otherwise
        /// Approach.
        /// </summary>
        public void Engage(Entity character, Entity target, ref SkillBlob basicAttack, bool mayWalk)
        {
            if (Approach(character, target, ReachOf(character, ref basicAttack), mayWalk) && CanUse(character, ref basicAttack, default))
            {
                Act(character, basicAttack.Id, target);
            }
        }

        /// <summary>
        /// Stands when the reach covers the target, and then answers true; otherwise walks into range, and for a shot in range
        /// with its line blocked on toward the target until the line opens; or stands when <paramref name="mayWalk"/> is false
        /// (CharacterDecisionSystem.IsWalkHeld).
        /// </summary>
        public bool Approach(Entity character, Entity target, in SkillReach reach, bool mayWalk)
        {
            var body = Body(character);
            var targetBody = Body(target);
            bool isCovered = reach.Covers(body, targetBody, Line);
            if (isCovered || !mayWalk)
            {
                MoveIntents.SetComponentEnabled(character, false);
                return isCovered;
            }

            Move(character, targetBody.Position, reach.StopDistanceTo(body, targetBody));
            return false;
        }
    }
}
