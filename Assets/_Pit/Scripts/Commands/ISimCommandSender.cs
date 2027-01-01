using System.Collections.Generic;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Commands
{
    /// <summary>
    /// The only way managed code (UI, input) gives orders to the simulation: every call becomes a request entity that
    /// the simulation handles on its next tick. Invalid requests come back as CommandRejectedEvents.
    /// </summary>
    public interface ISimCommandSender
    {
        /// <summary>A hire whose look is rolled from the character's own seed (Quick start).</summary>
        void Hire(FixedString64Bytes name, ContentId classId);

        /// <summary>A hire with the look the player chose (the tavern).</summary>
        void Hire(FixedString64Bytes name, ContentId classId, in Appearance look);

        /// <summary>A new hub group of pool characters, in this order; an empty name gives it the default one.</summary>
        void CreateGroup(IReadOnlyList<Entity> characters, GroupTargetMode mode, string name);

        void DisbandGroup(Entity group);

        void SendGroup(Entity group, ContentId locationId);

        void RecallGroup(Entity group);

        /// <summary>Brings the fallen members of a group that is in a location back into it.</summary>
        void RejoinGroup(Entity group);

        /// <summary>Entity.Null switches to the hub view.</summary>
        void ObserveGroup(Entity group);

        /// <summary>A manual move order; <paramref name="position"/> is in world space.</summary>
        void OrderMove(Entity character, float2 position);

        void OrderAttack(Entity character, Entity target);

        /// <summary>The character walks after another member of its group.</summary>
        void OrderFollow(Entity character, Entity ally);

        /// <summary>Walks up to an NPC that gives quests and talks to it there, or to an open passage and goes through it there with the whole group.</summary>
        void OrderApproach(Entity character, Entity target);

        /// <summary>The character breaks off what it does, a cast too, drops its orders and holds its place.</summary>
        void OrderStop(Entity character);

        /// <summary>
        /// Uses a skill-bar slot once by hand; the ids are what the player saw in the slot, <paramref name="aim"/> what the player
        /// pointed at: none is right only for a skill that goes at once, one that needs pointing is refused.
        /// </summary>
        void UseSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId, in SkillAim aim);

        /// <summary>
        /// Uses one consumable of the character's inventory by hand, by the rules of a slot's; <paramref name="aim"/> is the dead
        /// member pointed at, for an item that raises one.
        /// </summary>
        void UseBagItem(Entity character, ContentId itemId, in SkillAim aim);

        void SetControlMode(Entity character, ControlMode mode);

        /// <summary>The group's autobattle target mode.</summary>
        void SetGroupTargetMode(Entity group, GroupTargetMode mode);
    }
}
