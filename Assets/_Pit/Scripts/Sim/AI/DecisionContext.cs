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
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Per-update values, lookups and scratch memory shared by every character CharacterDecisionSystem decides this tick
    /// and by the parts it decides with (AutobattleTargets, LoopedSkills, RaiseTargets, ManualOrders), and the intents they
    /// write. It is large: pass it by ref. Enemies have their own, EnemyDecisionContext.
    /// </summary>
    internal struct DecisionContext
    {
        public EntityManager Entities;
        public DecisionRules Rules;
        public int LocationIndex;
        public uint Tick;
        public float ReachDistance;
        /// <summary>MovementRules.RetargetDistance: how near the goal of a failed search a target is dropped (AutobattleTargets, RaiseTargets).</summary>
        public float RetargetDistance;
        public float LootSafeRadius;
        /// <summary>The group the player watches: only its refused hand uses are told (RefuseUse) and only its talks kept (Arrivals), what anyone does never depends on it.</summary>
        public Entity ObservedGroup;
        public BlobAssetReference<ContentBlob> Content;
        public UnitSensor Sensor;
        /// <summary>Whom each character's own shots in flight are sure to kill: it doesn't go for them by itself.</summary>
        public SureKills SureKills;
        public SkillUsability Usability;
        /// <summary>The level a use counts at, so the level its buff would land at.</summary>
        public SkillLevels Levels;
        /// <summary>The targets a use would start on (SkillHits.CollectStartTargets), as the swing start finds them: asked for a hand use and for autobattle's force wave (LoopedSkills.TryFindAnyoneAround).</summary>
        public SkillHits Hits;
        public CombatRules Combat;
        public EffectRules EffectRules;
        /// <summary>Asked only through SkillReach (Covers, HasClearLine): every question is a ray.</summary>
        public ShotLine Line;
        public ComponentLookup<PersistentId> PersistentIds;
        public ComponentLookup<LocalTransform> Transforms;
        public ComponentLookup<BodyRadius> Radii;
        public ComponentLookup<Dead> Dead;
        /// <summary>For whom a character finds without the location's list of enemies, which has no Dummy.</summary>
        public ComponentLookup<Dummy> Dummies;
        /// <summary>Whether a dead member's body can be raised, and where it lies.</summary>
        public FallenReach FallenReach;
        public ComponentLookup<Fallen> Fallen;
        /// <summary>Whether any dead member's body lies in the location: without one nobody looks for whom to raise.</summary>
        public bool HasBodies;
        /// <summary>Whether any item lies on the ground in the location: without one nobody looks for loot.</summary>
        public bool HasGroundItems;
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
        public ComponentLookup<AutoAttack> AutoAttacks;
        public ComponentLookup<AutoLoot> AutoLoots;
        public ComponentLookup<Rejoining> Rejoining;
        public ComponentLookup<ManualOrder> ManualOrders;
        public ComponentLookup<DroppedTarget> DroppedTargets;
        /// <summary>Whom a character goes round something after.</summary>
        public ChaseMemory Memory;
        /// <summary>Where a character uses its skill from instead of going round something. The system takes it back at the end of its update.</summary>
        public Stands Stands;
        public ComponentLookup<MoveIntent> MoveIntents;
        public ComponentLookup<ActionIntent> ActionIntents;
        /// <summary>A swing itself, for who reads what it lands (RaiseTargets); whether a unit may start something is Busy's answer.</summary>
        public ComponentLookup<Swing> Swings;
        public BusyUnits Busy;
        public ComponentLookup<GroupTactics> Tactics;
        public TargetPick Picks;
        public EnemyTemper Temper;
        public HandUseTarget HandTargets;
        /// <summary>This tick's refused hand uses, played back at the end of OnUpdate; created by the first one.</summary>
        public EntityCommandBuffer Refusals;
        /// <summary>Whom an approach order leads to.</summary>
        public ComponentLookup<Npc> Npcs;
        public TalkRule TalkRule;
        /// <summary>Where an approach order leads to, if to no NPC.</summary>
        public ComponentLookup<Passage> Passages;
        public PassageRule PassageRule;
        /// <summary>This tick's talks and uses of passages, played back at the end of OnUpdate.</summary>
        public Arrivals Arrivals;
        /// <summary>The leaders of the location being decided, and what their groups share this tick.</summary>
        public GroupLeaders Leaders;
        public NativeList<TargetCandidate> Candidates;
        /// <summary>Scratch for Hits' target lists.</summary>
        public NativeList<Entity> HitTargets;
        /// <summary>Scratch for the search for loot: the kinds of item the character's bag has no room for.</summary>
        public NativeList<ContentId> RefusedItems;
        /// <summary>Edge distance to the nearest living enemy of the location, beyond the search radius too; float.MaxValue with none.</summary>
        public float NearestEnemyDistance;
        /// <summary>
        /// A living enemy of the location, a target or not, that is no calm passive one (EnemyTemper) is within LootSafeRadius: the
        /// character walks neither to a body nor to loot. Kept with NearestEnemyDistance, but only for a character on autobattle while
        /// HasBodies or HasGroundItems; false for any other.
        /// </summary>
        public bool IsThreatNear;
        /// <summary>
        /// The character being decided on autobattle walks to a body or to loot, so its looped skills strike no calm passive enemy
        /// and a buff that costs mana doesn't count one as near (LoopedSkills). Nobody else is within LootSafeRadius then
        /// (IsThreatNear). False while that walk gets nowhere and the character has nothing else to do. Set before they are asked.
        /// </summary>
        public bool SparesCalm;

        /// <summary>
        /// A living enemy of the location, a target or not, is within LootSafeRadius of the character being decided on
        /// autobattle (NearestEnemyDistance, measured from current positions just before by AutobattleTargets), calm or not; the
        /// walks to a body and to loot ask IsThreatNear instead.
        /// </summary>
        public bool IsEnemyNear => NearestEnemyDistance <= LootSafeRadius;

        public bool IsLeader(Entity character)
        {
            return Leaders.IsLeader(character, GroupMembers[character].Group);
        }

        /// <summary>
        /// Manually controlled, whether its group is observed or not: it carries out its ManualOrder, or attacks by itself
        /// (AutoAttack), instead of autobattle.
        /// </summary>
        public bool IsUnderOrders(Entity character)
        {
            return Controls[character].Mode == ControlMode.Manual;
        }

        /// <summary>Whether the NPC stands in the location being decided and near enough to the character to talk.</summary>
        public bool CanTalkTo(Entity character, Entity npc)
        {
            return Npcs.HasComponent(npc)
                && TalkRule.CanTalk(Entities.GetSharedComponent<LocationId>(npc).Index == LocationIndex, Body(character), Transforms[npc].Position.xy);
        }

        /// <summary>Whether the passage is in the location being decided and the character near enough to go through.</summary>
        public bool IsAtPassage(Entity character, Entity passage)
        {
            return Passages.HasComponent(passage)
                && PassageRule.IsAt(Entities.GetSharedComponent<LocationId>(passage).Index == LocationIndex, Body(character), Transforms[passage].Position.xy);
        }

        /// <summary>The members a Group or Ally skill reaches, from this context's lookups.</summary>
        public GroupReach Reach => new GroupReach(new LivingUnits(Teams, Dead, Entities), Transforms, Radii, Entities);

        /// <summary>Which of two members a heal goes to first, from this context's lookups.</summary>
        public HealthShares HealthShares => new HealthShares(Healths, Stats, PersistentIds);

        /// <summary>Which of two members a gift of mana goes to first, from this context's lookups.</summary>
        public ManaShares ManaShares => new ManaShares(Manas, Stats, PersistentIds);

        public UnitBody Body(Entity unit)
        {
            return new UnitBody(Transforms[unit].Position.xy, Radii[unit].Value);
        }

        /// <summary>How far the skill reaches at this level in this unit's hands (CombatRules.ReachOf with its final stats).</summary>
        public SkillReach ReachOf(Entity unit, ref SkillBlob skill, int level)
        {
            return Combat.ReachOf(ref skill, level, Stats.GetRefRO(unit).ValueRO.Value);
        }

        /// <summary>
        /// Whether an application of the effect at <paramref name="level"/> is worth casting on the unit
        /// (ExclusiveEffects.WouldGain): it holds neither the effect nor one of its group at that level or higher, so the
        /// unit would take it and it is no equal recast before the held one ends. Healing over time is worth it for a unit below
        /// its heal threshold that holds none of it, whoever's and of whatever level. An effect id of none counts as missing,
        /// so a skill without an effect is always worth using.
        /// </summary>
        public bool WantsEffect(Entity unit, ContentId effectId, int level)
        {
            if (HealsOverTime(effectId))
            {
                return IsBelowHealThreshold(unit) && default(ExclusiveEffects).IndexOfRival(Effects[unit], effectId, ref Content.Value) < 0;
            }

            return effectId.IsNone || default(ExclusiveEffects).WouldGain(Effects[unit], effectId, level, ref Content.Value);
        }

        /// <summary>Whether the effect's hits heal (EffectBlob.HitsHeal); false for none and for one not in the content.</summary>
        public bool HealsOverTime(ContentId effectId)
        {
            int index = effectId.IsNone ? -1 : Content.Value.FindEffect(effectId);
            return index >= 0 && Content.Value.Effects[index].HitsHeal;
        }

        /// <summary>Health * 100 below MaxHp * HealThreshold.Percent; false for a unit without them.</summary>
        public bool IsBelowHealThreshold(Entity unit)
        {
            if (!Healths.HasComponent(unit) || !Stats.HasComponent(unit) || !HealThresholds.HasComponent(unit))
            {
                return false;
            }

            // Read in place: the indexer would copy the whole StatBlock.
            return (long)Healths[unit].Current * 100 < (long)Stats.GetRefRO(unit).ValueRO.Value.MaxHp * HealThresholds[unit].Percent;
        }

        /// <summary>Mana * 100 below MaxMana * ManaThreshold.Percent; false for a unit without them.</summary>
        public bool IsBelowManaThreshold(Entity unit)
        {
            if (!Manas.HasComponent(unit) || !Stats.HasComponent(unit) || !ManaThresholds.HasComponent(unit))
            {
                return false;
            }

            // Read in place: the indexer would copy the whole StatBlock.
            return (long)Manas[unit].Current * 100 < (long)Stats.GetRefRO(unit).ValueRO.Value.MaxMana * ManaThresholds[unit].Percent;
        }

        /// <summary>
        /// Nothing refuses the skill now (SkillUsability); <paramref name="itemId"/> is the consumable used up, none for a
        /// plain skill.
        /// </summary>
        public bool CanUse(Entity unit, ref SkillBlob skill, ContentId itemId)
        {
            return Usability.Check(unit, ref skill, itemId, Content, Tick) == SkillUseResult.None;
        }

        /// <summary>
        /// The character's path search of the previous tick failed (PathState.SearchTick, so a failure counts once);
        /// <paramref name="searchedFor"/> is the point it searched a way to.
        /// </summary>
        public bool HasWalkJustFailed(Entity character, out float2 searchedFor)
        {
            var path = Paths[character];
            searchedFor = path.PlannedTarget;
            return path.PathFailed && path.SearchTick + 1 == Tick;
        }

        /// <summary>The character's last path search failed, however long ago, and it was for a way to this place.</summary>
        public bool HasWalkFailedTo(Entity character, float2 place)
        {
            ref readonly var path = ref Paths.GetRefRO(character).ValueRO;
            return path.PathFailed && math.distance(path.PlannedTarget, place) <= RetargetDistance;
        }

        /// <summary>The path search of the previous tick failed, and it was for a way to this place.</summary>
        public bool HasWalkJustFailedTo(Entity character, float2 place)
        {
            return HasWalkJustFailed(character, out var searchedFor) && math.distance(searchedFor, place) <= RetargetDistance;
        }

        /// <summary>The character's walk to this place gets no farther (PathState.IsStuck).</summary>
        public bool IsStuckOnWayTo(Entity character, float2 place)
        {
            ref readonly var path = ref Paths.GetRefRO(character).ValueRO;
            return path.IsStuck && math.distance(path.PlannedTarget, place) <= RetargetDistance;
        }

        /// <summary>
        /// More unreachable targets than DroppedTarget.Capacity: the last search failed and its drop pushed out one still waiting
        /// (DroppedTarget.HoldTick), so no walk toward a new target starts before that search's RepathTick.
        /// </summary>
        public bool IsWalkHeld(Entity character)
        {
            return Paths[character].PathFailed && Tick < DroppedTargets[character].HoldTick;
        }

        /// <summary>Whether the target is among a character's dropped ones (DroppedTarget.Entries) and its RetryTick has not come yet.</summary>
        public bool IsDropped(in FixedList64Bytes<DroppedEntry> dropped, Entity target)
        {
            for (int i = 0; i < dropped.Length; i++)
            {
                if (dropped[i].Target == target && Tick < dropped[i].RetryTick)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>One of the items the character dropped (DropHeldUp) still waits and lies there.</summary>
        public bool HasDroppedItem(Entity character)
        {
            var dropped = DroppedTargets[character].Entries;
            for (int i = 0; i < dropped.Length; i++)
            {
                if (Tick < dropped[i].RetryTick && GroundItems.HasComponent(dropped[i].Target))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The character doesn't walk to the target again until UnreachableRetryTicks have passed (DroppedTarget); a drop that
        /// pushes out an entry still waiting sets DroppedTarget.HoldTick to the failed search's RepathTick.
        /// </summary>
        public void Drop(Entity character, Entity target)
        {
            Drop(character, target, Rules.UnreachableRetryTicks);
        }

        /// <summary>The same for a body or an item the character's walk to is held up at (IsStuckOnWayTo), or an item it fails to, until HeldUpRetryTicks have passed.</summary>
        public void DropHeldUp(Entity character, Entity target)
        {
            Drop(character, target, Rules.HeldUpRetryTicks);
        }

        private void Drop(Entity character, Entity target, int ticks)
        {
            var dropped = DroppedTargets[character];
            if (Remember(ref dropped.Entries, new DroppedEntry { Target = target, RetryTick = Tick + (uint)ticks }))
            {
                dropped.HoldTick = Paths[character].RepathTick;
            }

            DroppedTargets[character] = dropped;
        }

        public void Act(Entity unit, ContentId skillId, Entity target)
        {
            Act(unit, skillId, target, default);
        }

        /// <summary>
        /// An intent that also uses up one <paramref name="itemId"/> (none for a plain skill). A swinging, charging or pushed
        /// unit (BusyUnits) starts nothing new, so it gets none.
        /// </summary>
        public void Act(Entity unit, ContentId skillId, Entity target, ContentId itemId)
        {
            Act(unit, skillId, target, itemId, default);
        }

        /// <summary>
        /// The same with what the player pointed at (<paramref name="aim"/>): a place an aimed skill goes to instead of a target,
        /// within its reach but for a cone, which only points there, or the target itself, named by hand; none for any other use.
        /// </summary>
        public void Act(Entity unit, ContentId skillId, Entity target, ContentId itemId, in SkillAim aim)
        {
            if (Busy.IsBusy(unit))
            {
                return;
            }

            ActionIntents[unit] = new ActionIntent { SkillId = skillId, Target = target, ItemId = itemId, Aim = aim };
            ActionIntents.SetComponentEnabled(unit, true);
        }

        /// <summary>Ends the move, attack, follow or approach order; a waiting hand use goes on waiting.</summary>
        public void EndOrder(Entity character)
        {
            var order = ManualOrders[character];
            order.Kind = default;
            order.Position = default;
            order.Target = default;
            ManualOrders[character] = order;
        }

        /// <summary>
        /// The character holds its place no more (ManualOrder.IsHoldingPlace): its auto-attack may walk up to enemies.
        /// </summary>
        public void EndHold(Entity character)
        {
            var order = ManualOrders[character];
            order.IsHoldingPlace = false;
            ManualOrders[character] = order;
        }

        /// <summary>
        /// The order remembers whom the character attacks by itself (Entity.Null: nobody), and a leader's is its group's focus
        /// target.
        /// </summary>
        public void SetAutoTarget(Entity character, Entity target)
        {
            var order = ManualOrders[character];
            if (order.AutoTarget != target)
            {
                order.AutoTarget = target;
                ManualOrders[character] = order;
            }

            var group = GroupMembers[character].Group;
            if (Leaders.IsLeader(character, group))
            {
                Leaders.SetLeaderTarget(group, target);
            }
        }

        /// <summary>Ends the waiting hand use, and with it the stand it was walked to; the order beside it goes on.</summary>
        public void ClearUse(Entity character)
        {
            var order = ManualOrders[character];
            order.UseSkillId = default;
            order.UseItemId = default;
            order.UseAim = default;
            order.UseTick = default;
            order.UseWalk = default;
            order.IsWayBlocked = false;
            ManualOrders[character] = order;
            Stands.Forget(character);
        }

        /// <summary>Ends the waiting hand use; the player is told why only while the character's group is the observed one.</summary>
        public void RefuseUse(Entity character, in FixedString128Bytes reason)
        {
            ClearUse(character);
            if (GroupMembers[character].Group != ObservedGroup)
            {
                return;
            }

            if (!Refusals.IsCreated)
            {
                Refusals = new EntityCommandBuffer(Allocator.Temp);
            }

            new CommandRejections(Refusals).Reject(reason);
        }

        /// <summary>The character walks nowhere, and the place it was to fight from is forgotten.</summary>
        public void Stay(Entity character)
        {
            Stands.Forget(character);
            MoveIntents.SetComponentEnabled(character, false);
        }

        public void Move(Entity unit, float2 targetPosition, float stopDistance)
        {
            MoveIntents[unit] = new MoveIntent { TargetPosition = targetPosition, StopDistance = stopDistance };
            MoveIntents.SetComponentEnabled(unit, true);
        }

        /// <summary>Whether a way over the map leads from the character to the other unit (NavGridView.AreConnected).</summary>
        public bool CanWalkTo(Entity character, Entity other, in NavGridView map)
        {
            return map.AreConnected(map.ToCell(Transforms[character].Position.xy), map.ToCell(Transforms[other].Position.xy));
        }

        /// <summary>
        /// Walks to the other unit while farther than <paramref name="distance"/> from it, or while a walk the character was already
        /// on has not yet brought it within <paramref name="stopDistance"/> (edge distances). Near enough, or with nobody to keep to
        /// (Entity.Null), it stands, and the answer is false. "Already on a walk" reads whether the character's MoveIntent from the
        /// last tick is still enabled: the only memory this rule has, so every other decision that leaves the character standing
        /// must disable it.
        /// </summary>
        public bool KeepTo(Entity character, Entity other, float distance, float stopDistance)
        {
            if (other != Entity.Null)
            {
                var body = Body(other);
                float away = Body(character).EdgeDistanceTo(body);
                if (away > distance || (away > stopDistance && MoveIntents.IsComponentEnabled(character)))
                {
                    // The stop distance is measured to the other's center, so its radius is added to reach its edge.
                    Move(character, body.Position, stopDistance + body.Radius);
                    return true;
                }
            }

            MoveIntents.SetComponentEnabled(character, false);
            return false;
        }

        /// <summary>
        /// Basic attack when its reach covers the target and it is usable, hold when it covers it and is not usable, otherwise
        /// WalkIntoReach, whose answer it gives: whether the reach covers the target.
        /// </summary>
        public bool Engage(Entity character, Entity target, ref SkillBlob basicAttack, in NavGridView map, bool mayWalk)
        {
            bool isCovered = WalkIntoReach(character, target, Body(target), ReachOf(character, ref basicAttack, 1), map, mayWalk);
            if (isCovered && CanUse(character, ref basicAttack, default))
            {
                Act(character, basicAttack.Id, target);
            }

            return isCovered;
        }

        /// <summary>Stands.WalkIntoReach along this context's lines. It may not walk while IsWalkHeld.</summary>
        public bool WalkIntoReach(Entity character, Entity target, in UnitBody targetBody, in SkillReach reach, in NavGridView map, bool mayWalk)
        {
            return Stands.WalkIntoReach(character, target, targetBody, reach, map, Line, mayWalk);
        }

        /// <summary>
        /// Adds the drop, or renews the target's entry if it has one; when all DroppedTarget.Capacity entries are taken, it
        /// replaces the one with the smallest RetryTick (the wait that ends first, or one that is over; ties: the first).
        /// True when the replaced entry was still waiting for its RetryTick.
        /// </summary>
        private bool Remember(ref FixedList64Bytes<DroppedEntry> dropped, DroppedEntry drop)
        {
            int slot = -1;
            for (int i = 0; i < dropped.Length; i++)
            {
                if (dropped[i].Target == drop.Target)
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

            bool isWaiting = Tick < dropped[slot].RetryTick;
            dropped[slot] = drop;
            return isWaiting;
        }
    }
}
