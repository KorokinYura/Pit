namespace Pit.Presentation.Units
{
    /// <summary>The clip a unit view plays.</summary>
    public enum UnitClip
    {
        Idle,
        /// <summary>The fight stance.</summary>
        Ready,
        Walk,
        /// <summary>The clip of a motion, <see cref="UnitView.Motion"/>.</summary>
        Swing,
        Die,
        /// <summary>The shield's short move at a blocked hit; only looks that hold a shield have it.</summary>
        Block,
    }
}
