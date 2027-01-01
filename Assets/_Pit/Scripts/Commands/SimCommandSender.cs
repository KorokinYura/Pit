using System.Collections.Generic;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Commands
{
    /// <summary>Sends the roster, watch and order commands as request entities through <see cref="SimRequestWriter"/>.</summary>
    public sealed class SimCommandSender : ISimCommandSender
    {
        private readonly SimRequestWriter _writer;

        public SimCommandSender(SimRequestWriter writer)
        {
            _writer = writer;
        }

        public void Hire(FixedString64Bytes name, ContentId classId)
        {
            _writer.Write(new HireCharacterRequest { Name = name, ClassId = classId });
        }

        public void Hire(FixedString64Bytes name, ContentId classId, in Appearance look)
        {
            _writer.Write(new HireCharacterRequest { Name = name, ClassId = classId, IsLookChosen = true, Look = look });
        }

        public void CreateGroup(IReadOnlyList<Entity> characters, GroupTargetMode mode, string name)
        {
            var members = new List<CreateGroupRequestMember>(characters.Count);
            foreach (var character in characters)
            {
                members.Add(new CreateGroupRequestMember { Character = character });
            }

            _writer.Write(new CreateGroupRequest { Mode = mode, Name = default(GroupNames).Cut(name) }, members);
        }

        public void DisbandGroup(Entity group)
        {
            _writer.Write(new DisbandGroupRequest { Group = group });
        }

        public void SendGroup(Entity group, ContentId locationId)
        {
            _writer.Write(new SendGroupRequest { Group = group, LocationId = locationId });
        }

        public void RecallGroup(Entity group)
        {
            _writer.Write(new RecallGroupRequest { Group = group });
        }

        public void RejoinGroup(Entity group)
        {
            _writer.Write(new RejoinGroupRequest { Group = group });
        }

        public void ObserveGroup(Entity group)
        {
            _writer.Write(new ObserveGroupRequest { Group = group });
        }

        public void OrderMove(Entity character, float2 position)
        {
            _writer.Write(new ManualMoveRequest { Character = character, Position = position });
        }

        public void OrderAttack(Entity character, Entity target)
        {
            _writer.Write(new ManualAttackRequest { Character = character, Target = target });
        }

        public void OrderApproach(Entity character, Entity target)
        {
            _writer.Write(new ManualApproachRequest { Character = character, Target = target });
        }

        public void OrderFollow(Entity character, Entity ally)
        {
            _writer.Write(new ManualFollowRequest { Character = character, Ally = ally });
        }

        public void OrderStop(Entity character)
        {
            _writer.Write(new ManualStopRequest { Character = character });
        }

        public void UseSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId, in SkillAim aim)
        {
            _writer.Write(new UseSkillBarSlotRequest { Character = character, Slot = slot, SkillId = skillId, ItemId = itemId, Aim = aim });
        }

        public void UseBagItem(Entity character, ContentId itemId, in SkillAim aim)
        {
            _writer.Write(new UseBagItemRequest { Character = character, ItemId = itemId, Aim = aim });
        }

        public void SetControlMode(Entity character, ControlMode mode)
        {
            _writer.Write(new SetControlModeRequest { Character = character, Mode = mode });
        }

        public void SetGroupTargetMode(Entity group, GroupTargetMode mode)
        {
            _writer.Write(new SetGroupTacticsRequest { Group = group, Mode = mode });
        }
    }
}
