using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>A row of the debug panel about one entity: a snapshot row or the view that shows it.</summary>
    public interface IEntityRow
    {
        Entity Entity { get; }
    }
}
