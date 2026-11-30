namespace Pit.Core.Content
{
    public enum ItemKind { Resource, Equipment, Consumable }

    public sealed class ItemDef
    {
        public string Id { get; init; } = "";
        public ItemKind Kind { get; init; }
        /// <summary>For Equipment always 1.</summary>
        public int MaxStack { get; init; } = 1;
    }
}
