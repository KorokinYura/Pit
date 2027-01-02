using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Applies the player's control requests: changes to a known control mode always (resetting the manual order and a waiting
    /// hand use), skill-bar slots and consumables of the bag used by hand and stop, move, follow, attack and approach orders
    /// only for a manually controlled character of the observed group that is in a location; anything else is rejected. An
    /// order goes on when the player watches another group. An accepted move, follow or approach order breaks off a basic
    /// attack (ActionBreaker; its cooldown stays spent), and waits for a skill or a charge to end; a stop breaks off these too;
    /// an attack order or a mode change breaks nothing. A use by hand is kept in the ManualOrder beside the order until
    /// CharacterDecisionSystem uses it: in the same tick, for a busy character (BusyUnits) once it is free, or when it has
    /// walked up to the one the player named; an order that comes meanwhile drops a skill and takes a consumable's walk away
    /// (SetOrder). Mode changes are applied first, then stops, then uses by hand, then move, follow, attack and approach orders
    /// in turn, so all can arrive in the same tick and the last stays; a stop ends only what was before the tick. Each kind is
    /// handled in character PersistentId order, then by its content, so entity indices never decide anything: of several mode
    /// changes or orders of a kind for one character in one tick the last in that order stays, of several uses by hand the
    /// first, a skill-bar slot's before the bag's (ApplyHandUses).
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(ObserveGroupSystem))]
    public partial struct ManualCommandSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _modeRequests;
        private EntityQuery _stopRequests;
        private EntityQuery _useRequests;
        private EntityQuery _bagUseRequests;
        private EntityQuery _moveRequests;
        private EntityQuery _followRequests;
        private EntityQuery _attackRequests;
        private EntityQuery _approachRequests;
        private SkillUsability _usability;
        private BusyUnits _busy;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder()
                .WithAny<SetControlModeRequest, ManualStopRequest, UseSkillBarSlotRequest, ManualMoveRequest, ManualFollowRequest, ManualAttackRequest>()
                .WithAny<ManualApproachRequest, UseBagItemRequest>()
                .Build();
            _modeRequests = SystemAPI.QueryBuilder().WithAll<SetControlModeRequest>().Build();
            _stopRequests = SystemAPI.QueryBuilder().WithAll<ManualStopRequest>().Build();
            _useRequests = SystemAPI.QueryBuilder().WithAll<UseSkillBarSlotRequest>().Build();
            _bagUseRequests = SystemAPI.QueryBuilder().WithAll<UseBagItemRequest>().Build();
            _moveRequests = SystemAPI.QueryBuilder().WithAll<ManualMoveRequest>().Build();
            _followRequests = SystemAPI.QueryBuilder().WithAll<ManualFollowRequest>().Build();
            _attackRequests = SystemAPI.QueryBuilder().WithAll<ManualAttackRequest>().Build();
            _approachRequests = SystemAPI.QueryBuilder().WithAll<ManualApproachRequest>().Build();
            _usability = new SkillUsability(ref state);
            _busy = new BusyUnits(ref state);
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ObservedGroup>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<SharedStash>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            _usability.Update(ref state);
            _busy.Update(ref state);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var observedGroup = SystemAPI.GetSingleton<ObservedGroup>().Group;

            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var actions = new ActionBreaker(SystemAPI.GetComponentLookup<Swing>(), SystemAPI.GetComponentLookup<Charge>());
            ApplyModes(ref state, persistentIds, ref rejections);
            ApplyStops(ref state, observedGroup, persistentIds, ref actions, ref rejections);
            ApplyHandUses(ref state, observedGroup, persistentIds, ref rejections);
            ApplyMoves(ref state, observedGroup, persistentIds, ref actions, ref rejections);
            ApplyFollows(ref state, observedGroup, persistentIds, living, ref actions, ref rejections);
            ApplyAttacks(ref state, observedGroup, persistentIds, living, ref rejections);
            ApplyApproaches(ref state, observedGroup, persistentIds, ref actions, ref rejections);
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Changes to a known control mode; each resets the character's order and what it remembers.</summary>
        private void ApplyModes(ref SystemState state, ComponentLookup<PersistentId> persistentIds, ref CommandRejections rejections)
        {
            var modes = _modeRequests.ToComponentDataArray<SetControlModeRequest>(Allocator.Temp);
            var keys = new NativeList<OrderKey>(modes.Length, Allocator.Temp);
            for (int i = 0; i < modes.Length; i++)
            {
                keys.Add(new OrderKey(modes[i].Character, (ulong)modes[i].Mode, default, i, persistentIds));
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                var request = modes[keys[k].Index];
                if (!SystemAPI.HasComponent<Control>(request.Character))
                {
                    rejections.Reject("Character does not exist.");
                    continue;
                }

                // Every value of the ControlMode enum: a new mode must be added here, or it is rejected.
                if (request.Mode != ControlMode.Auto && request.Mode != ControlMode.Manual)
                {
                    rejections.Reject("Unknown control mode.");
                    continue;
                }

                SystemAPI.SetComponent(request.Character, new Control { Mode = request.Mode });
                if (SystemAPI.HasComponent<ManualOrder>(request.Character))
                {
                    StartAnew(ref state, request.Character, new ManualOrder());
                    // An order that waited for a cast has set out for its place already, and a looped skill may be all it decides now.
                    SystemAPI.SetComponentEnabled<MoveIntent>(request.Character, false);
                }
            }

            modes.Dispose();
            keys.Dispose();
        }

        /// <summary>
        /// Stop orders: each breaks off what the character does, a cast or a charge too, and leaves it neither an order nor a hand use.
        /// It holds the place it stands at, as after a move order; a push goes on.
        /// </summary>
        private void ApplyStops(ref SystemState state, Entity observedGroup, ComponentLookup<PersistentId> persistentIds, ref ActionBreaker actions, ref CommandRejections rejections)
        {
            var stops = _stopRequests.ToComponentDataArray<ManualStopRequest>(Allocator.Temp);
            var keys = new NativeList<OrderKey>(stops.Length, Allocator.Temp);
            for (int i = 0; i < stops.Length; i++)
            {
                keys.Add(new OrderKey(stops[i].Character, 0, default, i, persistentIds));
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                var character = stops[keys[k].Index].Character;
                if (!CanTakeOrders(ref state, character, observedGroup, ref rejections))
                {
                    continue;
                }

                StartAnew(ref state, character, new ManualOrder { IsHoldingPlace = true });
                actions.Break(character);
            }

            stops.Dispose();
            keys.Dispose();
        }

        /// <summary>
        /// Skill-bar slots and the bag's consumables used by hand, by character PersistentId, the slots first, by slot, then
        /// the bag's, by item. Both go by the same rules; a slot has to hold what the player saw, and the bag's item has to be
        /// a consumable. An accepted use replaces one waiting from an earlier tick and keeps the order beside it; whether it
        /// has a target is asked when it is used (ManualOrders.TryHandUse). One that can't be used now is refused
        /// (HandUseRefusal): nothing waits for a cooldown; one whose skill is gone from content is accepted here and refused
        /// when it is used. A place at no finite distance (SkillAim.IsMeasurableFrom) is refused whatever the skill, and so is
        /// a use that names nothing for a skill that needs it (HandUseRefusal.IsUnaimed); any other aim is kept as it is and
        /// settled when it is used. A refused use replaces nothing. A repeat of the same request in one tick (a double click)
        /// counts once, silently; a second use by the same character in one tick is refused.
        /// </summary>
        private void ApplyHandUses(ref SystemState state, Entity observedGroup, ComponentLookup<PersistentId> persistentIds, ref CommandRejections rejections)
        {
            if (_useRequests.IsEmpty && _bagUseRequests.IsEmpty)
            {
                return;
            }

            // Main-thread buffer reads.
            state.CompleteDependency();
            var skillBars = SystemAPI.GetBufferLookup<SkillBarSlot>(true);
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var slotUses = _useRequests.ToComponentDataArray<UseSkillBarSlotRequest>(Allocator.Temp);
            var bagUses = _bagUseRequests.ToComponentDataArray<UseBagItemRequest>(Allocator.Temp);
            var ordered = new NativeList<OrderedUse>(slotUses.Length + bagUses.Length, Allocator.Temp);
            foreach (var use in slotUses)
            {
                ordered.Add(new OrderedUse(use, persistentIds));
            }

            foreach (var use in bagUses)
            {
                ordered.Add(new OrderedUse(use, persistentIds));
            }

            ordered.Sort();
            var user = Entity.Null;
            for (int i = 0; i < ordered.Length; i++)
            {
                var request = ordered[i];
                if (i > 0 && request.CompareTo(ordered[i - 1]) == 0)
                {
                    continue;
                }

                if (SystemAPI.HasComponent<Fallen>(request.Character) && SystemAPI.IsComponentEnabled<Fallen>(request.Character))
                {
                    rejections.Reject("Character is dead.");
                    continue;
                }

                if (!CanTakeOrders(ref state, request.Character, observedGroup, ref rejections)
                    || (request.IsFromBag && !IsConsumable(request.ItemId, content, ref rejections))
                    || (!request.IsFromBag && !IsSlotAsSeen(request, skillBars[request.Character], ref rejections)))
                {
                    continue;
                }

                if (request.Aim.IsPlace && !request.Aim.IsMeasurableFrom(SystemAPI.GetComponent<LocalTransform>(request.Character).Position.xy))
                {
                    rejections.Reject(HandUseRefusal.NoPlace);
                    continue;
                }

                var skillId = content.Value.UsedSkill(request.SkillId, request.ItemId);
                if (default(HandUseRefusal).IsRefused(request.Character, skillId, request.ItemId, ref _usability, content, tick, out var reason))
                {
                    rejections.Reject(reason);
                    continue;
                }

                int skillIndex = content.Value.FindSkill(skillId);
                if (skillIndex >= 0 && default(HandUseRefusal).IsUnaimed(request.Aim, ref content.Value.Skills[skillIndex], out reason))
                {
                    rejections.Reject(reason);
                    continue;
                }

                if (request.Character == user)
                {
                    rejections.Reject("Already using a slot.");
                    continue;
                }

                user = request.Character;
                var order = SystemAPI.GetComponent<ManualOrder>(user);
                order.UseSkillId = request.SkillId;
                order.UseItemId = request.ItemId;
                order.UseAim = request.Aim;
                order.UseWalk = UseWalk.Allowed;
                order.UseTick = tick;
                order.IsWayBlocked = false;
                SystemAPI.SetComponent(user, order);
                // What the player clicks is a new question, on the same target too.
                SystemAPI.SetComponent(user, new ChosenStand());
            }

            slotUses.Dispose();
            bagUses.Dispose();
            ordered.Dispose();
        }

        /// <summary>Move orders, each breaking off a basic attack.</summary>
        private void ApplyMoves(ref SystemState state, Entity observedGroup, ComponentLookup<PersistentId> persistentIds, ref ActionBreaker actions, ref CommandRejections rejections)
        {
            ref var content = ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value;
            var moves = _moveRequests.ToComponentDataArray<ManualMoveRequest>(Allocator.Temp);
            var keys = new NativeList<OrderKey>(moves.Length, Allocator.Temp);
            for (int i = 0; i < moves.Length; i++)
            {
                keys.Add(new OrderKey(moves[i].Character, 0, moves[i].Position, i, persistentIds));
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                var request = moves[keys[k].Index];
                if (!CanTakeOrders(ref state, request.Character, observedGroup, ref rejections))
                {
                    continue;
                }

                SetOrder(ref state, request.Character, ManualOrderKind.Move, StandablePlace(ref state, request.Character, request.Position), Entity.Null);
                actions.BreakBasicAttack(request.Character, ref content);
            }

            moves.Dispose();
            keys.Dispose();
        }

        /// <summary>Follow orders, breaking off the same.</summary>
        private void ApplyFollows(ref SystemState state, Entity observedGroup, ComponentLookup<PersistentId> persistentIds, in LivingUnits living, ref ActionBreaker actions, ref CommandRejections rejections)
        {
            ref var content = ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value;
            var follows = _followRequests.ToComponentDataArray<ManualFollowRequest>(Allocator.Temp);
            var keys = new NativeList<OrderKey>(follows.Length, Allocator.Temp);
            for (int i = 0; i < follows.Length; i++)
            {
                keys.Add(new OrderKey(follows[i].Character, follows[i].Ally, i, persistentIds));
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                var request = follows[keys[k].Index];
                if (!CanTakeOrders(ref state, request.Character, observedGroup, ref rejections))
                {
                    continue;
                }

                if (!IsLivingAllyOf(ref state, living, request.Character, request.Ally))
                {
                    rejections.Reject("Only another living member of the group in the same location can be followed.");
                    continue;
                }

                SetOrder(ref state, request.Character, ManualOrderKind.Follow, default, request.Ally);
                actions.BreakBasicAttack(request.Character, ref content);
            }

            follows.Dispose();
            keys.Dispose();
        }

        /// <summary>Attack orders; a swing or charge goes on.</summary>
        private void ApplyAttacks(ref SystemState state, Entity observedGroup, ComponentLookup<PersistentId> persistentIds, in LivingUnits living, ref CommandRejections rejections)
        {
            var attacks = _attackRequests.ToComponentDataArray<ManualAttackRequest>(Allocator.Temp);
            var keys = new NativeList<OrderKey>(attacks.Length, Allocator.Temp);
            for (int i = 0; i < attacks.Length; i++)
            {
                keys.Add(new OrderKey(attacks[i].Character, attacks[i].Target, i, persistentIds));
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                var request = attacks[keys[k].Index];
                if (!CanTakeOrders(ref state, request.Character, observedGroup, ref rejections))
                {
                    continue;
                }

                if (!IsLivingEnemyOf(ref state, living, request.Character, request.Target))
                {
                    rejections.Reject("Target is not a living enemy in the character's location.");
                    continue;
                }

                SetOrder(ref state, request.Character, ManualOrderKind.Attack, default, request.Target);
            }

            attacks.Dispose();
            keys.Dispose();
        }

        /// <summary>
        /// Approach orders, breaking off the same as a move: to the cell beside the NPC. An NPC has no PersistentId, so of several
        /// for one character its place decides which is the last.
        /// </summary>
        private void ApplyApproaches(ref SystemState state, Entity observedGroup, ComponentLookup<PersistentId> persistentIds, ref ActionBreaker actions, ref CommandRejections rejections)
        {
            if (_approachRequests.IsEmpty)
            {
                return;
            }

            // Main-thread reads of places.
            state.CompleteDependency();
            ref var content = ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value;
            var npcs = SystemAPI.GetComponentLookup<Npc>(true);
            var passages = SystemAPI.GetComponentLookup<Passage>(true);
            var opened = new OpenedLocationLookup(SystemAPI.GetSingletonBuffer<OpenedLocation>(true));
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var approaches = _approachRequests.ToComponentDataArray<ManualApproachRequest>(Allocator.Temp);
            var keys = new NativeList<OrderKey>(approaches.Length, Allocator.Temp);
            for (int i = 0; i < approaches.Length; i++)
            {
                bool isPassage = passages.HasComponent(approaches[i].Target);
                var place = isPassage || npcs.HasComponent(approaches[i].Target) ? transforms[approaches[i].Target].Position.xy : default;
                keys.Add(new OrderKey(approaches[i].Character, isPassage ? 1ul : 0ul, place, i, persistentIds));
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                var request = approaches[keys[k].Index];
                if (!CanTakeOrders(ref state, request.Character, observedGroup, ref rejections))
                {
                    continue;
                }

                bool isPassage = passages.TryGetComponent(request.Target, out var passage);
                bool isGiver = npcs.TryGetComponent(request.Target, out var npc) && content.GivesQuest(npc.DefinitionId);
                if (!(isPassage || isGiver)
                    || state.EntityManager.GetSharedComponent<LocationId>(request.Target).Index != state.EntityManager.GetSharedComponent<LocationId>(request.Character).Index)
                {
                    rejections.Reject("Only an NPC that gives quests or a passage, in the character's location, can be walked up to.");
                    continue;
                }

                if (isPassage && !opened.IsOpen(passage.Target))
                {
                    if (content.Locations[content.FindLocation(passage.Target)].IsHub)
                    {
                        rejections.Reject(LocationRefusals.HubClosed);
                    }
                    else
                    {
                        rejections.Reject(LocationRefusals.LocationClosed);
                    }

                    continue;
                }

                if (isPassage && !HasKeyTo(ref state, ref content.Locations[content.FindLocation(passage.Target)], request.Character))
                {
                    rejections.Reject(LocationRefusals.NoKey);
                    continue;
                }

                SetOrder(ref state, request.Character, ManualOrderKind.Approach, StandablePlace(ref state, request.Character, keys[k].Position), request.Target);
                actions.BreakBasicAttack(request.Character, ref content);
            }

            approaches.Dispose();
            keys.Dispose();
        }

        /// <summary>Whether the character's group has a key to go in with, if the location takes one; the entry looks again (UsePassageSystem).</summary>
        private bool HasKeyTo(ref SystemState state, ref LocationBlob location, Entity character)
        {
            return !location.IsBossLocation
                || new BossKeys(state.EntityManager, SystemAPI.GetSingletonEntity<SharedStash>()).TryFindOwner(SystemAPI.GetComponent<GroupMember>(character).Group, location.KeyItemId, out _);
        }

        /// <summary>Whether the slot still holds what the player saw there, and that is a skill or an item.</summary>
        private bool IsSlotAsSeen(in OrderedUse request, DynamicBuffer<SkillBarSlot> bar, ref CommandRejections rejections)
        {
            if (request.Slot < 0 || request.Slot >= bar.Length || bar[request.Slot].SkillId != request.SkillId || bar[request.Slot].ItemId != request.ItemId)
            {
                rejections.Reject("The skill bar changed.");
                return false;
            }

            if (request.SkillId.IsNone && request.ItemId.IsNone)
            {
                rejections.Reject("The skill bar slot is empty.");
                return false;
            }

            return true;
        }

        /// <summary>Whether the bag's item is one a skill bar could hold; whether the bag has any is asked with the other refusals (HandUseRefusal).</summary>
        private bool IsConsumable(ContentId itemId, BlobAssetReference<ContentBlob> content, ref CommandRejections rejections)
        {
            if (default(SkillBarFit).CanHoldItem(content, itemId))
            {
                return true;
            }

            rejections.Reject(HandUseRefusal.NotConsumable);
            return false;
        }

        /// <summary>
        /// Replaces the character's move, follow, attack or approach order. It is the later command, over a use by hand of the
        /// same tick too: it drops without a word the use the character walks for, and a skill that waited or has to: any but one
        /// a free character was given in this tick. What stays, that one or a consumable, goes before the order, but nobody walks
        /// for it any more. Whom the character attacked by itself is forgotten, and so is the place chosen to fight from, for an
        /// order on the same target too: the player corrects the character with it. Any order but an attack makes it hold its
        /// place, an attack order ends that (ManualOrder.IsHoldingPlace).
        /// </summary>
        private void SetOrder(ref SystemState state, Entity character, ManualOrderKind kind, float2 position, Entity target)
        {
            var current = SystemAPI.GetComponent<ManualOrder>(character);
            bool isAcceptedNow = current.UseTick == SystemAPI.GetSingleton<SimClock>().Tick;
            bool isWaitingSkill = !current.UseSkillId.IsNone && (!isAcceptedNow || _busy.IsBusy(character));
            var order = current.IsWalkingToUse || isWaitingSkill ? default : current;
            order.Kind = kind;
            order.Position = position;
            order.Target = target;
            order.AutoTarget = Entity.Null;
            order.IsHoldingPlace = kind is ManualOrderKind.Move or ManualOrderKind.Follow or ManualOrderKind.Approach;
            if (order.HasUse)
            {
                order.UseWalk = UseWalk.Forbidden;
            }

            StartAnew(ref state, character, order);
        }

        /// <summary>Whoever decides from here on asks anew, and doesn't take the old target up again.</summary>
        private void StartAnew(ref SystemState state, Entity character, in ManualOrder order)
        {
            SystemAPI.SetComponent(character, order);
            SystemAPI.SetComponent(character, new ChosenStand());
            SystemAPI.SetComponent(character, new ChasedTarget());
        }

        /// <summary>
        /// Where a move or approach order leads: the place itself, or for one on something low, deep water or a fence, the center of the nearest cell
        /// the character can walk to, so a click on a pond leads to its shore; of the cells right beside the place's those on the
        /// character's side come first, so a click on a fence doesn't lead round to its other side. A place on any other blocked cell
        /// stays, and the order ends without a step.
        /// </summary>
        private float2 StandablePlace(ref SystemState state, Entity character, float2 place)
        {
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            int index = state.EntityManager.GetSharedComponent<LocationId>(character).Index;
            var location = SystemAPI.GetComponent<Location>(registry.GetLocation(index));
            var map = new NavGridView(SystemAPI.GetSingleton<ContentDatabase>().Blob, location.ContentIndex, location.Origin);
            var start = map.ToCell(SystemAPI.GetComponent<LocalTransform>(character).Position.xy);
            return map.IsLow(map.ToCell(place))
                && (map.TryFindConnectedCellBeside(start, place, out var standable) || map.TryFindConnectedCellNear(start, place, out standable))
                ? map.ToWorld(standable)
                : place;
        }

        private bool CanTakeOrders(ref SystemState state, Entity character, Entity observedGroup, ref CommandRejections rejections)
        {
            // ManualOrder exists only while the character is a unit in a location.
            if (!SystemAPI.HasComponent<ManualOrder>(character))
            {
                rejections.Reject("Character is not in a location.");
                return false;
            }

            if (SystemAPI.GetComponent<Control>(character).Mode != ControlMode.Manual)
            {
                rejections.Reject("Character is not under manual control.");
                return false;
            }

            if (observedGroup == Entity.Null || SystemAPI.GetComponent<GroupMember>(character).Group != observedGroup)
            {
                rejections.Reject("Character's group is not observed.");
                return false;
            }

            return true;
        }

        private bool IsLivingAllyOf(ref SystemState state, in LivingUnits living, Entity character, Entity ally)
        {
            return ally != character
                && living.IsAliveInLocationOf(ally, character)
                && SystemAPI.HasComponent<GroupMember>(ally)
                && SystemAPI.GetComponent<GroupMember>(ally).Group == SystemAPI.GetComponent<GroupMember>(character).Group;
        }

        private bool IsLivingEnemyOf(ref SystemState state, in LivingUnits living, Entity character, Entity target)
        {
            return living.IsAliveInLocationOf(target, character)
                && SystemAPI.GetComponent<Team>(target).Value != SystemAPI.GetComponent<Team>(character).Value;
        }

        /// <summary>
        /// A use by hand, of a slot or from the bag, in handling order: by its character's PersistentId, the slots' before the
        /// bag's, by slot, content, then aim. Equal ones are the same use asked for twice.
        /// </summary>
        private readonly struct OrderedUse : IComparable<OrderedUse>
        {
            public readonly Entity Character;
            /// <summary>A consumable of the bag: <see cref="Slot"/> and <see cref="SkillId"/> say nothing.</summary>
            public readonly bool IsFromBag;
            public readonly int Slot;
            public readonly ContentId SkillId;
            public readonly ContentId ItemId;
            public readonly SkillAim Aim;
            private readonly ulong _characterId;
            // The PersistentId of the unit it is aimed at; 0 for none.
            private readonly ulong _aimedId;

            public OrderedUse(in UseSkillBarSlotRequest request, ComponentLookup<PersistentId> persistentIds)
                : this(request.Character, false, request.Slot, request.SkillId, request.ItemId, request.Aim, persistentIds)
            {
            }

            public OrderedUse(in UseBagItemRequest request, ComponentLookup<PersistentId> persistentIds)
                : this(request.Character, true, default, default, request.ItemId, request.Aim, persistentIds)
            {
            }

            private OrderedUse(Entity character, bool isFromBag, int slot, ContentId skillId, ContentId itemId, in SkillAim aim, ComponentLookup<PersistentId> persistentIds)
            {
                Character = character;
                IsFromBag = isFromBag;
                Slot = slot;
                SkillId = skillId;
                ItemId = itemId;
                Aim = aim;
                _characterId = persistentIds.HasComponent(character) ? persistentIds[character].Value : 0;
                _aimedId = persistentIds.HasComponent(aim.Unit) ? persistentIds[aim.Unit].Value : 0;
            }

            public int CompareTo(OrderedUse other)
            {
                int order = _characterId.CompareTo(other._characterId);
                if (order == 0)
                {
                    order = IsFromBag.CompareTo(other.IsFromBag);
                }

                if (order == 0)
                {
                    order = Slot.CompareTo(other.Slot);
                }

                if (order == 0)
                {
                    order = SkillId.Value.CompareTo(other.SkillId.Value);
                }

                if (order == 0)
                {
                    order = ItemId.Value.CompareTo(other.ItemId.Value);
                }

                return order != 0 ? order : CompareAims(other);
            }

            /// <summary>A use at a place first, then on a named unit, then without an aim; then by the unit's PersistentId and by the place.</summary>
            private int CompareAims(in OrderedUse other)
            {
                int order = ((byte)other.Aim.Kind).CompareTo((byte)Aim.Kind);
                if (order == 0)
                {
                    order = _aimedId.CompareTo(other._aimedId);
                }

                if (order == 0)
                {
                    order = Aim.Place.x.CompareTo(other.Aim.Place.x);
                }

                return order != 0 ? order : Aim.Place.y.CompareTo(other.Aim.Place.y);
            }
        }

        /// <summary>
        /// Sort key of a control request: the character's PersistentId, then the request's content (mode, target id,
        /// position). Equal keys mean identical requests.
        /// </summary>
        private struct OrderKey : IComparable<OrderKey>
        {
            public ulong CharacterId;
            public ulong Detail;
            public float2 Position;
            public int Index;

            public OrderKey(Entity character, ulong detail, float2 position, int index, ComponentLookup<PersistentId> persistentIds)
            {
                CharacterId = persistentIds.HasComponent(character) ? persistentIds[character].Value : 0;
                Detail = detail;
                Position = position;
                Index = index;
            }

            /// <summary>The key of an order that names a unit.</summary>
            public OrderKey(Entity character, Entity target, int index, ComponentLookup<PersistentId> persistentIds)
                : this(character, persistentIds.HasComponent(target) ? persistentIds[target].Value : 0, default, index, persistentIds)
            {
            }

            public int CompareTo(OrderKey other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                if (order == 0)
                {
                    order = Detail.CompareTo(other.Detail);
                }

                if (order == 0)
                {
                    order = Position.x.CompareTo(other.Position.x);
                }

                return order != 0 ? order : Position.y.CompareTo(other.Position.y);
            }
        }
    }
}
