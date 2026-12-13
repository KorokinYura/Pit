namespace Pit.ContentAssets
{
    /// <summary>
    /// A building of the hub that a click opens a window of; plain buildings (houses, the barn, the mill) are
    /// <see cref="None"/>. Read by presentation only, from the tiles of the drawn hub map: the bake never reads it.
    /// </summary>
    public enum BuildingKind
    {
        None = 0,
        Storehouse = 10,
        Shop = 20,
        Tavern = 30,
        QuestBoard = 40,
        Forge = 50,
    }
}
