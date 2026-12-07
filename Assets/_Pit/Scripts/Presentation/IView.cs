using UnityEngine;

namespace Pit.Presentation
{
    /// <summary>A drawn object (of a unit, an item, a number) that a <see cref="ViewPool{TView}"/> pools: shown while in use, hidden in the pool.</summary>
    public interface IView
    {
        GameObject Root { get; }
    }
}
