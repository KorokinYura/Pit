using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>One swap of two skill bar slots a <see cref="RecordingCharacterSender"/> wrote down.</summary>
    public readonly struct SentSwap
    {
        public readonly Entity Character;
        public readonly int From;
        public readonly SkillBarSlot FromSeen;
        public readonly int To;
        public readonly SkillBarSlot ToSeen;

        public SentSwap(Entity character, int from, in SkillBarSlot fromSeen, int to, in SkillBarSlot toSeen)
        {
            Character = character;
            From = from;
            FromSeen = fromSeen;
            To = to;
            ToSeen = toSeen;
        }
    }
}
