namespace Pit.Sim.Roster
{
    /// <summary>
    /// How a group's characters on autobattle pick enemies, and what its idle members do. Defend is 0, so a missing
    /// value reads as the default mode.
    /// </summary>
    public enum GroupTargetMode : byte
    {
        Defend = 0,
        Focus = 1,
        Spread = 2,
    }
}
