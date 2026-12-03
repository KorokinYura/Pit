namespace Pit.Save.Records
{
    /// <summary>A non-empty skill bar slot: a skill or a consumable item, never both.</summary>
    public sealed class SkillBarSlotRecord
    {
        public int Slot;
        public int SkillId;
        public int ItemId;
        public bool IsLooped;
    }
}
