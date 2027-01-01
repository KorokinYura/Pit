using System.Collections.Generic;
using System.Linq;
using Pit.Commands;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>An <see cref="ISimCommandSender"/> that only writes down what it was asked to send, in order.</summary>
    public sealed class RecordingCommandSender : ISimCommandSender
    {
        public List<SentCommand> Sent { get; } = new List<SentCommand>();

        /// <summary>The new groups of <see cref="Sent"/>.</summary>
        public List<(Entity[] Characters, GroupTargetMode Mode, string Name)> Created { get; } = new List<(Entity[] Characters, GroupTargetMode Mode, string Name)>();

        /// <summary>The hires of <see cref="Sent"/>: the name, the class and the chosen look (null: rolled).</summary>
        public List<(string Name, ContentId ClassId, Appearance? Look)> Hires { get; } = new List<(string Name, ContentId ClassId, Appearance? Look)>();

        public void Hire(FixedString64Bytes name, ContentId classId)
        {
            Hires.Add((name.ToString(), classId, null));
            Sent.Add(new SentCommand(SentCommandKind.Other));
        }

        public void Hire(FixedString64Bytes name, ContentId classId, in Appearance look)
        {
            Hires.Add((name.ToString(), classId, look));
            Sent.Add(new SentCommand(SentCommandKind.Other));
        }

        public void CreateGroup(IReadOnlyList<Entity> characters, GroupTargetMode mode, string name)
        {
            Created.Add((characters.ToArray(), mode, name));
            Sent.Add(new SentCommand(SentCommandKind.Other));
        }

        public void DisbandGroup(Entity group)
        {
            Sent.Add(new SentCommand(SentCommandKind.DisbandGroup, target: group));
        }

        public void SendGroup(Entity group, ContentId locationId)
        {
            Sent.Add(new SentCommand(SentCommandKind.SendGroup, target: group, locationId: locationId));
        }

        public void RecallGroup(Entity group)
        {
            Sent.Add(new SentCommand(SentCommandKind.RecallGroup, target: group));
        }

        public void RejoinGroup(Entity group)
        {
            Sent.Add(new SentCommand(SentCommandKind.RejoinGroup, target: group));
        }

        public void ObserveGroup(Entity group)
        {
            Sent.Add(new SentCommand(SentCommandKind.ObserveGroup, target: group));
        }

        public void OrderMove(Entity character, float2 position)
        {
            Sent.Add(new SentCommand(SentCommandKind.Move, character, position: position));
        }

        public void OrderAttack(Entity character, Entity target)
        {
            Sent.Add(new SentCommand(SentCommandKind.Attack, character, target: target));
        }

        public void OrderFollow(Entity character, Entity ally)
        {
            Sent.Add(new SentCommand(SentCommandKind.Follow, character, target: ally));
        }

        public void OrderApproach(Entity character, Entity target)
        {
            Sent.Add(new SentCommand(SentCommandKind.Approach, character, target: target));
        }

        public void OrderStop(Entity character)
        {
            Sent.Add(new SentCommand(SentCommandKind.Stop, character));
        }

        public void UseSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId, in SkillAim aim)
        {
            Sent.Add(new SentCommand(SentCommandKind.UseSlot, character, slot: slot, skillId: skillId, itemId: itemId, aim: aim));
        }

        public void UseBagItem(Entity character, ContentId itemId, in SkillAim aim)
        {
            Sent.Add(new SentCommand(SentCommandKind.UseBagItem, character, itemId: itemId, aim: aim));
        }

        public void SetControlMode(Entity character, ControlMode mode)
        {
            Sent.Add(new SentCommand(SentCommandKind.ControlMode, character, mode: mode));
        }

        public void SetGroupTargetMode(Entity group, GroupTargetMode mode)
        {
            Sent.Add(new SentCommand(SentCommandKind.GroupMode, target: group, groupMode: mode));
        }
    }
}
