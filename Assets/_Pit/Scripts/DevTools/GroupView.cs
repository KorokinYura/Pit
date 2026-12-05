using Unity.Entities;
using UnityEngine.UIElements;

namespace Pit.DevTools
{
    /// <summary>One group's row in the debug panel. Elements only; <see cref="DebugPanel"/> wires the buttons.</summary>
    public sealed class GroupView : IEntityRow
    {
        public const string Class = "pit-debug-group";
        public const string WatchedClass = "pit-debug-watched";
        public const string RejoinName = "rejoin";

        private readonly Label _title = new Label();

        public GroupView(Entity entity)
        {
            Entity = entity;
            Root.AddToClassList(Class);
            Root.Add(_title);
            var send = new VisualElement();
            send.AddToClassList(PanelLayout.RowClass);
            send.Add(Locations);
            send.Add(Send);
            Root.Add(send);
            var buttons = new VisualElement();
            buttons.AddToClassList(PanelLayout.RowClass);
            buttons.Add(Recall);
            buttons.Add(Rejoin);
            buttons.Add(Disband);
            buttons.Add(Watch);
            Root.Add(buttons);
        }

        public Entity Entity { get; }

        public VisualElement Root { get; } = new VisualElement();

        public DropdownField Locations { get; } = new DropdownField();

        public Button Send { get; } = new Button { text = "Send" };

        public Button Recall { get; } = new Button { text = "Recall" };

        public Button Rejoin { get; } = new Button { text = "Rejoin", name = RejoinName };

        public Button Disband { get; } = new Button { text = "Disband" };

        public Button Watch { get; } = new Button { text = "Watch" };

        public void Show(GroupRow row)
        {
            _title.text = $"{string.Join(", ", row.MemberNames)} · {row.Place}{(row.IsWatched ? " · watched" : string.Empty)}";
            Root.EnableInClassList(WatchedClass, row.IsWatched);
            Rejoin.SetEnabled(row.IsInLocation && row.HasFallen);
        }
    }
}
