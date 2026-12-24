using System;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Fills or clears a skill-bar slot, anywhere, also in combat and for an item the character has none of right now.
    /// A slot out of range, a skill and an item together, a skill the character doesn't know or that is passive, a looped
    /// toggle, or an item that is not a consumable is rejected. The same skill or item in another slot is moved: that slot is
    /// cleared. Requests are applied in an order derived from their content. A switched-on toggle that is on no slot after all
    /// of a character's requests of the tick is switched off, since the player would have no slot left to do it; one that only
    /// moved works on. A stun keeps toggles as they are, so a stunned character's request that would take a switched-on one off
    /// its slot for something else is rejected (HandUseRefusal.Stunned), also when a later request of the same tick moves the toggle:
    /// each is judged by the bar as it stands then.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(UnloadInventorySystem))]
    public partial struct SetSkillBarSlotSystem : ISystem
    {
        private EntityQuery _requests;
        private SwitchedToggles _toggles;
        private StunnedUnits _stunned;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SetSkillBarSlotRequest>().Build();
            _toggles = new SwitchedToggles(ref state);
            _stunned = new StunnedUnits(ref state);
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI reads skill bars, the stat recalculation job a toggle's modifiers.
            state.CompleteDependency();
            _toggles.Update(ref state);
            _stunned.Update(ref state);
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var skillBars = SystemAPI.GetBufferLookup<SkillBarSlot>();
            var knownSkills = SystemAPI.GetBufferLookup<KnownSkill>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                if (!characters.HasComponent(request.Character) || !skillBars.HasBuffer(request.Character))
                {
                    rejections.Reject("Only a character has a skill bar.");
                    continue;
                }

                var bar = skillBars[request.Character];
                if (request.Slot < 0 || request.Slot >= bar.Length)
                {
                    rejections.Reject("No such skill bar slot.");
                    continue;
                }

                if (!request.SkillId.IsNone && !request.ItemId.IsNone)
                {
                    rejections.Reject("A skill bar slot holds a skill or an item, not both.");
                    continue;
                }

                if (!request.SkillId.IsNone && !IsBarSkill(request.Character, request.SkillId, knownSkills, content))
                {
                    rejections.Reject("The character can't put this skill on its bar.");
                    continue;
                }

                if (request.IsLooped && !default(SkillBarFit).CanLoop(content, request.SkillId))
                {
                    rejections.Reject(SkillBarFit.ToggleLooped);
                    continue;
                }

                if (!request.ItemId.IsNone && !default(SkillBarFit).CanHoldItem(content, request.ItemId))
                {
                    rejections.Reject("Only a consumable can go on the skill bar.");
                    continue;
                }

                if (WouldSwitchOffStunned(request, bar[request.Slot].SkillId))
                {
                    rejections.Reject(HandUseRefusal.Stunned);
                    continue;
                }

                for (int slot = 0; slot < bar.Length; slot++)
                {
                    bool isSame = (!request.SkillId.IsNone && bar[slot].SkillId == request.SkillId)
                        || (!request.ItemId.IsNone && bar[slot].ItemId == request.ItemId);
                    if (isSame)
                    {
                        bar[slot] = default;
                    }
                }

                bar[request.Slot] = request.SkillId.IsNone && request.ItemId.IsNone
                    ? default
                    : new SkillBarSlot { SkillId = request.SkillId, ItemId = request.ItemId, IsLooped = request.IsLooped };
            }

            SwitchOffTogglesOffTheBar(requests, SystemAPI.GetBufferLookup<SkillBarSlot>(true), content);
            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>The slot holds a switched-on toggle, something else (or nothing) comes into it, and the character is stunned.</summary>
        private bool WouldSwitchOffStunned(in SetSkillBarSlotRequest request, ContentId inSlot)
        {
            return !inSlot.IsNone
                && inSlot != request.SkillId
                && _stunned.Contains(request.Character)
                && _toggles.CanSwitch(request.Character)
                && _toggles.IsOn(request.Character, inSlot);
        }

        /// <summary>
        /// Once per character, after its last request: between two requests of one tick a toggle that moves may be on no slot.
        /// </summary>
        private void SwitchOffTogglesOffTheBar(NativeArray<OrderedRequest> requests, BufferLookup<SkillBarSlot> skillBars, BlobAssetReference<ContentBlob> content)
        {
            for (int i = 0; i < requests.Length; i++)
            {
                var character = requests[i].Request.Character;
                bool isLast = i == requests.Length - 1 || requests[i + 1].Request.Character != character;
                if (isLast && _toggles.CanSwitch(character) && skillBars.TryGetBuffer(character, out var bar))
                {
                    _toggles.SwitchOffMissingFrom(bar, character, ref content.Value);
                }
            }
        }

        /// <summary>
        /// A known skill that can be used: never passive, and never the basic attack, which autobattle uses on its own and
        /// which is not a known skill.
        /// </summary>
        private bool IsBarSkill(Entity character, ContentId skillId, BufferLookup<KnownSkill> knownSkills, BlobAssetReference<ContentBlob> content)
        {
            return default(SkillBarFit).CanHoldSkill(content, skillId)
                && knownSkills.TryGetBuffer(character, out var known)
                && default(KnownLevels).IndexOf(known, skillId) >= 0;
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<SetSkillBarSlotRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                ordered[i] = new OrderedRequest
                {
                    CharacterId = persistentIds.HasComponent(request.Character) ? persistentIds[request.Character].Value : 0,
                    Request = request,
                };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public ulong CharacterId;
            public SetSkillBarSlotRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                if (order == 0)
                {
                    order = Request.Slot.CompareTo(other.Request.Slot);
                }

                if (order == 0)
                {
                    order = Request.SkillId.Value.CompareTo(other.Request.SkillId.Value);
                }

                if (order == 0)
                {
                    order = Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
                }

                return order != 0 ? order : Request.IsLooped.CompareTo(other.Request.IsLooped);
            }
        }
    }
}
