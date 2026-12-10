using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>One skill bar change a <see cref="RecordingCharacterSender"/> wrote down.</summary>
    public readonly struct SentSlot
    {
        public readonly Entity Character;
        public readonly int Slot;
        public readonly ContentId SkillId;
        public readonly ContentId ItemId;
        public readonly bool IsLooped;

        public SentSlot(Entity character, int slot, ContentId skillId, ContentId itemId, bool isLooped)
        {
            Character = character;
            Slot = slot;
            SkillId = skillId;
            ItemId = itemId;
            IsLooped = isLooped;
        }
    }
}
