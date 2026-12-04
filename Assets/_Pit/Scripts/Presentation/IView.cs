using UnityEngine;

namespace Pit.Presentation
{
    /// <summary>A drawn object of one entity that <see cref="EntityViewSet{TView}"/> pools: shown while in use, hidden in the pool.</summary>
    public interface IView
    {
        GameObject Root { get; }
    }
}
