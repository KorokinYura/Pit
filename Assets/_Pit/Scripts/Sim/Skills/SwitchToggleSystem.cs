using System;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Switches a character's toggle skills on and off, in the hub and in a location, whoever controls it; there is no swing,
    /// so nothing waits. Rejects, in order, a non-character, a dead one, a skill it doesn't know, one that is no toggle, a
    /// switch either way while a stun holds the character (HandUseRefusal.Stunned), and only for switching on one that is on no
    /// slot of its skill bar and unmet weapon requirements; never for a cooldown (it has none) or for mana: ToggleUpkeepSystem,
    /// later in the same tick, brings the effect of one that goes on or, without mana for its drain, puts it to sleep first.
    /// It also takes the mana: none at the switch, unless the tick is a drain's, then the drain at once.
    /// Switching on switches the character's other toggles of the group off, whatever their levels; a toggle that goes off,
    /// by its own request or its group's, loses its effect with its modifiers here. One already as asked for changes nothing.
    /// Requests are applied by character PersistentId, then in the order the player pressed (PressNumber): of two toggles of a
    /// group switched on in one tick the one pressed last stays.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(RaiseSkillLevelSystem))]
    public partial struct SwitchToggleSystem : ISystem
    {
        private EntityQuery _requests;
        private SkillUsability _usability;
        private SwitchedToggles _toggles;
        private StunnedUnits _stunned;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SwitchToggleRequest>().Build();
            _usability = new SkillUsability(ref state);
            _toggles = new SwitchedToggles(ref state);
            _stunned = new StunnedUnits(ref state);
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer and enable-bit writes; the stat recalculation job uses the modifiers.
            state.CompleteDependency();
            _usability.Update(ref state);
            _toggles.Update(ref state);
            _stunned.Update(ref state);
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var knownSkills = SystemAPI.GetBufferLookup<KnownSkill>(true);
            var skillBars = SystemAPI.GetBufferLookup<SkillBarSlot>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var character = request.Character;
                if (!characters.HasComponent(character) || !_toggles.CanSwitch(character) || !skillBars.HasBuffer(character))
                {
                    rejections.Reject("Only a character can switch skills.");
                    continue;
                }

                if (fallen.IsComponentEnabled(character))
                {
                    rejections.Reject("Character is dead.");
                    continue;
                }

                int skillIndex = content.Value.FindSkill(request.SkillId);
                if (skillIndex < 0 || default(KnownLevels).IndexOf(knownSkills[character], request.SkillId) < 0)
                {
                    rejections.Reject("The skill is not known.");
                    continue;
                }

                ref var skill = ref content.Value.Skills[skillIndex];
                if (!skill.IsToggle)
                {
                    rejections.Reject("This skill can't be switched on.");
                    continue;
                }

                if (request.IsOn == _toggles.IsOn(character, request.SkillId))
                {
                    continue;
                }

                if (_stunned.Contains(character))
                {
                    rejections.Reject(HandUseRefusal.Stunned);
                    continue;
                }

                if (!request.IsOn)
                {
                    _toggles.SwitchOff(character, request.SkillId, ref content.Value);
                    continue;
                }

                if (!default(SkillBarFit).Holds(skillBars[character], request.SkillId))
                {
                    rejections.Reject("The skill is not on the skill bar.");
                    continue;
                }

                if (!_usability.AreRequirementsMet(character, ref skill, content))
                {
                    rejections.Reject(SkillRequirements.NotMet);
                    continue;
                }

                _toggles.SwitchOn(character, ref skill, ref content.Value);
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Requests in an order that depends only on their content, never on entity indices (guidelines/requests.md); skill id,
        /// then off before on, only part requests with one number.
        /// </summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<SwitchToggleRequest>(Allocator.Temp);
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
            public SwitchToggleRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                if (order == 0)
                {
                    order = Request.PressNumber.CompareTo(other.Request.PressNumber);
                }

                if (order == 0)
                {
                    order = Request.SkillId.Value.CompareTo(other.Request.SkillId.Value);
                }

                return order != 0 ? order : Request.IsOn.CompareTo(other.Request.IsOn);
            }
        }
    }
}
