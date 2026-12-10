using System.Collections.Generic;
using Pit.Commands;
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

        public void Hire(FixedString64Bytes name, ContentId classId)
        {
            Sent.Add(new SentCommand(SentCommandKind.Other));
        }

        public void CreateGroup(IReadOnlyList<Entity> characters, GroupTargetMode mode, string name)
        {
            Sent.Add(new SentCommand(SentCommandKind.Other));
        }

        public void DisbandGroup(Entity group)
        {
            Sent.Add(new SentCommand(SentCommandKind.Other));
        }

        public void SendGroup(Entity group, ContentId locationId)
        {
            Sent.Add(new SentCommand(SentCommandKind.Other));
        }

        public void RecallGroup(Entity group)
        {
            Sent.Add(new SentCommand(SentCommandKind.Other));
        }

        public void RejoinGroup(Entity group)
        {
            Sent.Add(new SentCommand(SentCommandKind.Other));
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

        public void UseSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId)
        {
            Sent.Add(new SentCommand(SentCommandKind.UseSlot, character, slot: slot, skillId: skillId, itemId: itemId));
        }

        public void SetControlMode(Entity character, ControlMode mode)
        {
            Sent.Add(new SentCommand(SentCommandKind.ControlMode, character, mode: mode));
        }

        public void SetGroupTargetMode(Entity group, GroupTargetMode mode)
        {
            Sent.Add(new SentCommand(SentCommandKind.Other));
        }
    }
}
