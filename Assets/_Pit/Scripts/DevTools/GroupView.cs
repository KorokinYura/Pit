using System.Collections.Generic;
using Pit.Sim.Roster;
using Unity.Entities;
using UnityEngine.UIElements;

namespace Pit.DevTools
{
    /// <summary>
    /// One group's row in the debug panel. Elements only; <see cref="DebugPanel"/> wires the buttons. The target mode is
    /// a row of one button per mode, the group's current one disabled.
    /// </summary>
    public sealed class GroupView : IEntityRow
    {
        public const string Class = "pit-debug-group";
        public const string WatchedClass = "pit-debug-watched";
        public const string RejoinName = "rejoin";
        public const string DefendName = "mode-defend";
        public const string FocusName = "mode-focus";
        public const string SpreadName = "mode-spread";

        private readonly Label _title = new Label();
        private readonly Dictionary<GroupTargetMode, Button> _modes = new Dictionary<GroupTargetMode, Button>();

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
            var modes = new VisualElement();
            modes.AddToClassList(PanelLayout.RowClass);
            AddMode(modes, GroupTargetMode.Defend, DefendName);
            AddMode(modes, GroupTargetMode.Focus, FocusName);
            AddMode(modes, GroupTargetMode.Spread, SpreadName);

            Root.Add(modes);
        }

        public Entity Entity { get; }

        public VisualElement Root { get; } = new VisualElement();

        public DropdownField Locations { get; } = new DropdownField();

        public Button Send { get; } = new Button { text = "Send" };

        public Button Recall { get; } = new Button { text = "Recall" };

        public Button Rejoin { get; } = new Button { text = "Rejoin", name = RejoinName };

        public Button Disband { get; } = new Button { text = "Disband" };

        public Button Watch { get; } = new Button { text = "Watch" };

        /// <summary>One button per target mode.</summary>
        public IReadOnlyDictionary<GroupTargetMode, Button> Modes => _modes;

        public void Show(GroupRow row)
        {
            _title.text = $"{row.Name}: {string.Join(", ", row.MemberNames)} · {row.Place}{(row.IsWatched ? " · watched" : string.Empty)}";
            Root.EnableInClassList(WatchedClass, row.IsWatched);
            Rejoin.SetEnabled(row.IsInLocation && row.HasDead);
            foreach (var (mode, button) in Modes)
            {
                button.SetEnabled(mode != row.TargetMode);
            }
        }

        private void AddMode(VisualElement row, GroupTargetMode mode, string name)
        {
            var button = new Button { text = mode.ToString(), name = name };
            _modes.Add(mode, button);
            row.Add(button);
        }
    }
}
