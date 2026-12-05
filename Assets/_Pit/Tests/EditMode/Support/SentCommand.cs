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

        public SentCommand(SentCommandKind kind, Entity character = default, float2 position = default, Entity target = default, ControlMode mode = default)
        {
            Kind = kind;
            Character = character;
            Position = position;
            Target = target;
            Mode = mode;
        }

        public override string ToString()
        {
            return $"{Kind} {Character} pos {Position} target {Target} mode {Mode}";
        }
    }
}
