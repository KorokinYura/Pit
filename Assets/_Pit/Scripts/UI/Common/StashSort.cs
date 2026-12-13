namespace Pit.UI.Common
{
    /// <summary>What the stash window orders its items by first; ties go by the others in this order, then by the stash slot.</summary>
    public enum StashSort
    {
        Kind = 0,
        Rank = 1,
        Rarity = 2,
        Name = 3,
    }
}
