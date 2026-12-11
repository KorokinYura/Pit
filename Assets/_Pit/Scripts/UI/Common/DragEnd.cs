namespace Pit.UI.Common
{
    /// <summary>How a drag ended, told to its source.</summary>
    public enum DragEnd
    {
        /// <summary>Dropped on a target that takes it.</summary>
        Taken = 0,
        /// <summary>Let go over the source itself, on nothing that takes it.</summary>
        OverSource = 10,
        /// <summary>Let go anywhere else.</summary>
        Elsewhere = 20,
        /// <summary>Called off: nothing changes.</summary>
        Cancelled = 30,
    }
}
