using System;
using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Breaks a deal's stash slots (Yura: items are dismantled only from the stash, never from a character) into crystals
    /// for the stash, all lines or none, each for DismantleRule.CrystalsOf its item: the enhancement level adds nothing, so
    /// safe enhancement followed by dismantling never makes crystals cheaper. Refused with one reason, the first that
    /// fails: an empty list, a slot listed twice, a slot that no longer holds the line's item and instance, then
    /// DismantleRule.Check (an item that can't be dismantled, a locked slot), then crystals that don't fit the stash with the
    /// lines' slots free. The lines' instances are destroyed; each line
    /// emits an ItemDismantledEvent. Each deal's answer goes to ShopDealAnswers.Dismantle. Deals are applied in an order
    /// derived from their lines (slot, item), each seeing what the earlier ones of the tick left in the stash.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(AttachItemInstanceSystem))]
    public partial struct DismantleItemSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityArchetype _eventArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<DismantleRequest, DismantleRequestLine>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<EconomyRules>();
            state.RequireForUpdate<SharedStash>();
            state.RequireForUpdate<ShopDealAnswers>();
            // An event entity is created with its whole archetype: one structural change instead of three.
            Span<ComponentType> eventTypes = stackalloc ComponentType[2];
            eventTypes[0] = ComponentType.ReadWrite<ItemDismantledEvent>();
            eventTypes[1] = ComponentType.ReadWrite<SimEvent>();
            _eventArchetype = state.EntityManager.CreateArchetype(eventTypes);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var economy = SystemAPI.GetSingleton<EconomyRules>();
            var equipment = SystemAPI.GetBufferLookup<EquipmentSlot>(true);
            var stashes = SystemAPI.GetComponentLookup<SharedStash>(true);
            var members = SystemAPI.GetComponentLookup<GroupMember>(true);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var forge = new Forge
            {
                Content = content,
                CrystalItemId = economy.CrystalItemId,
                Rule = new DismantleRule(content, economy),
                // The checks read the stash read-only, so a refused deal leaves its change version as it was.
                Seen = new ItemContainers(SystemAPI.GetBufferLookup<InventorySlot>(true), equipment, stashes, members, groups),
                Containers = new ItemContainers(SystemAPI.GetBufferLookup<InventorySlot>(), equipment, stashes, members, groups),
                Stash = new ItemContainerRef { Owner = SystemAPI.GetSingletonEntity<SharedStash>(), Kind = ContainerKind.Inventory },
                EventArchetype = _eventArchetype,
            };
            ref var answers = ref SystemAPI.GetSingletonRW<ShopDealAnswers>().ValueRW;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            // In an order that depends only on their content, never on entity indices (guidelines 4.2).
            var deals = new DealLines<DismantleRequest, DismantleRequestLine>(_requests, SystemAPI.GetBufferLookup<DismantleRequestLine>(true), Allocator.Temp);
            deals.Sort(new DealOrder { Lines = deals.Lines.AsArray() });
            for (int i = 0; i < deals.Deals.Length; i++)
            {
                var deal = deals.Deals[i];
                var dealLines = deals.LinesOf(deal);
                if (forge.CanDismantle(dealLines, out var reason))
                {
                    forge.Dismantle(dealLines, commands);
                    answers.Dismantle.Done(deal.Request.DealId);
                }
                else
                {
                    answers.Dismantle.Refuse(deal.Request.DealId, reason);
                    rejections.Reject(reason);
                }
            }

            deals.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// By the lines in turn (slot, item; a list that is the start of another first), the deal id last; never the
        /// instance entity, whose index is not content.
        /// </summary>
        private struct DealOrder : IComparer<Deal<DismantleRequest>>
        {
            public NativeArray<DismantleRequestLine> Lines;

            public int Compare(Deal<DismantleRequest> x, Deal<DismantleRequest> y)
            {
                int order = 0;
                for (int i = 0; order == 0 && i < x.Length && i < y.Length; i++)
                {
                    var a = Lines[x.Start + i];
                    var b = Lines[y.Start + i];
                    order = a.Slot.CompareTo(b.Slot);
                    if (order == 0)
                    {
                        order = a.ItemId.Value.CompareTo(b.ItemId.Value);
                    }
                }

                if (order == 0)
                {
                    order = x.Length.CompareTo(y.Length);
                }

                return order != 0 ? order : x.Request.DealId.CompareTo(y.Request.DealId);
            }
        }

        /// <summary>What a dismantle deal checks and changes.</summary>
        private struct Forge
        {
            public BlobAssetReference<ContentBlob> Content;
            public ContentId CrystalItemId;
            public DismantleRule Rule;
            /// <summary>The containers read-only, for the checks.</summary>
            public ItemContainers Seen;
            public ItemContainers Containers;
            public ItemContainerRef Stash;
            public EntityArchetype EventArchetype;

            public bool CanDismantle(NativeArray<DismantleRequestLine> lines, out FixedString128Bytes reason)
            {
                reason = default;
                if (lines.Length == 0)
                {
                    reason = ShopRefusals.Empty;
                    return false;
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    for (int j = i + 1; j < lines.Length; j++)
                    {
                        if (lines[i].Slot == lines[j].Slot)
                        {
                            reason = ShopRefusals.SlotTwice;
                            return false;
                        }
                    }
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    var slot = Seen.Get(Stash, line.Slot);
                    if (slot.IsEmpty || slot.ItemId != line.ItemId || slot.Instance != line.Instance)
                    {
                        reason = ItemRefusals.SlotChanged;
                        return false;
                    }
                }

                int total = 0;
                for (int i = 0; i < lines.Length; i++)
                {
                    total += Rule.CrystalsOf(lines[i].ItemId);
                    var check = Rule.Check(Seen.Get(Stash, lines[i].Slot));
                    if (check == DismantleCheck.NotDismantlable)
                    {
                        reason = ItemRefusals.NotDismantlable;
                        return false;
                    }

                    if (check == DismantleCheck.Locked)
                    {
                        reason = ItemRefusals.Locked;
                        return false;
                    }
                }

                // Every line is another filled slot, so the deal frees as many slots as it has lines.
                if (Seen.GetInventory(Stash, Content).CalculateCapacity(CrystalItemId, lines.Length) < total)
                {
                    reason = ItemRefusals.StashFull;
                    return false;
                }

                return true;
            }

            /// <summary>
            /// Empties every line's slot and destroys its instance, then adds all the crystals at once, after
            /// <see cref="CanDismantle"/> passed, so they all fit.
            /// </summary>
            public void Dismantle(NativeArray<DismantleRequestLine> lines, EntityCommandBuffer commands)
            {
                // Made before the slots are emptied, so they count as room also in a stash over its capacity.
                var stash = Containers.GetInventory(Stash, Content);
                int total = 0;
                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    int crystals = Rule.CrystalsOf(line.ItemId);
                    total += crystals;
                    Containers.Set(Stash, line.Slot, default);
                    if (line.Instance != Entity.Null)
                    {
                        commands.DestroyEntity(line.Instance);
                    }

                    var message = commands.CreateEntity(EventArchetype);
                    commands.SetComponent(message, new ItemDismantledEvent { ItemId = line.ItemId, CrystalItemId = CrystalItemId, CrystalCount = crystals });
                }

                stash.TryAdd(CrystalItemId, total);
            }
        }
    }
}
