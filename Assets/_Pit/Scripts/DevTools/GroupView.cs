using Unity.Entities;
using UnityEngine.UIElements;

namespace Pit.DevTools
{
    /// <summary>
    /// One group's row in the debug panel: read-only text (its name, members, place, and whether it is watched). The
    /// group's commands are the game UI's: the groups window, its settings and the group panel.
    /// </summary>
    public sealed class GroupView : IEntityRow
    {
        public const string Class = "pit-debug-group";
        public const string WatchedClass = "pit-debug-watched";

        private readonly Label _title = new Label();

        public GroupView(Entity entity)
        {
            Entity = entity;
            Root.AddToClassList(Class);
            Root.Add(_title);
        }

        public Entity Entity { get; }

        public VisualElement Root { get; } = new VisualElement();

        public void Show(GroupRow row)
        {
            _title.text = $"{row.Name}: {string.Join(", ", row.MemberNames)} · {row.Place}{(row.IsWatched ? " · watched" : string.Empty)}";
            Root.EnableInClassList(WatchedClass, row.IsWatched);
        }
    }
}
