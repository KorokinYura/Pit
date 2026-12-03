namespace Pit.Save.Records
{
    /// <summary>An upgraded item; slots and buyback entries point at it by <see cref="Id"/>.</summary>
    public sealed class ItemInstanceRecord
    {
        public ulong Id;
        public int ItemId;
        public int EnhancementLevel;
    }
}
