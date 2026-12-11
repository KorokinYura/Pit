namespace Pit.Sim.Roster
{
    /// <summary>Which target modes exist, for the requests that set one.</summary>
    public struct GroupTargetModes
    {
        /// <summary>Lists every mode by name, so a new mode is unknown here until it is added (GroupTacticsTests checks all are accepted).</summary>
        public readonly bool IsKnown(GroupTargetMode mode)
        {
            switch (mode)
            {
                case GroupTargetMode.Defend:
                case GroupTargetMode.Focus:
                case GroupTargetMode.Spread:
                    return true;

                default:
                    return false;
            }
        }
    }
}
