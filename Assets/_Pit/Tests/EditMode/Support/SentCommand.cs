using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>One call a <see cref="RecordingCommandSender"/> wrote down.</summary>
    public readonly struct SentCommand
    {
        public readonly SentCommandKind Kind;
        public readonly Entity Character;
        /// <summary>World position of a move.</summary>
        public readonly float2 Position;
        public readonly Entity Target;
        public readonly ControlMode Mode;
        /// <summary>The skill-bar slot used by hand, and the skill or item seen in it.</summary>
        public readonly int Slot;
        public readonly ContentId SkillId;
        public readonly ContentId ItemId;
        /// <summary>What a slot used by hand is aimed at.</summary>
        public readonly SkillAim Aim;
        /// <summary>Where a group is sent.</summary>
        public readonly ContentId LocationId;
        public readonly GroupTargetMode GroupMode;

        public SentCommand(SentCommandKind kind, Entity character = default, float2 position = default, Entity target = default, ControlMode mode = default, int slot = default, ContentId skillId = default, ContentId itemId = default, ContentId locationId = default, GroupTargetMode groupMode = default, SkillAim aim = default)
        {
            Kind = kind;
            Character = character;
            Position = position;
            Target = target;
            Mode = mode;
            Slot = slot;
            SkillId = skillId;
            ItemId = itemId;
            LocationId = locationId;
            GroupMode = groupMode;
            Aim = aim;
        }

        public override string ToString()
        {
            return $"{Kind} {Character} pos {Position} target {Target} mode {Mode} slot {Slot} skill {SkillId} item {ItemId} location {LocationId} group mode {GroupMode} aim {Aim.Kind} {Aim.Unit} {Aim.Place}";
        }
    }
}
