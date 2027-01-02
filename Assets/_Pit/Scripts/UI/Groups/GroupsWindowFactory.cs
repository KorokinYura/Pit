using Pit.Commands;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Groups
{
    /// <summary>Makes the groups window.</summary>
    public sealed class GroupsWindowFactory : IWindowFactory
    {
        private const string Title = "Groups";

        private readonly World _world;
        private readonly RosterReader _roster;
        private readonly RosterFocus _focus;
        private readonly GroupReorders _reorders;
        private readonly SendableLocations _locations;
        private readonly KeyCounts _keys;
        private readonly ISimCommandSender _commands;
        private readonly IGroupCommandSender _groupCommands;
        private readonly UiConfig _config;
        private readonly Tooltip _tooltip;
        private readonly UiDrag _drag;
        private readonly ConfirmDialog _confirm;

        public GroupsWindowFactory(World world, RosterReader roster, RosterFocus focus, GroupReorders reorders, SendableLocations locations, KeyCounts keys, ISimCommandSender commands, IGroupCommandSender groupCommands, UiConfig config, Tooltip tooltip, UiDrag drag, ConfirmDialog confirm)
        {
            _world = world;
            _roster = roster;
            _focus = focus;
            _reorders = reorders;
            _locations = locations;
            _keys = keys;
            _commands = commands;
            _groupCommands = groupCommands;
            _config = config;
            _tooltip = tooltip;
            _drag = drag;
            _confirm = confirm;
        }

        public WindowId Id => WindowId.Groups;

        public void Prepare(WindowView view)
        {
            view.SetTitle(Title);
            view.GetComponent<GroupsWindowView>().Attach(_config, _tooltip);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            var content = view.GetComponent<GroupsWindowView>();
            return new GroupsWindowController(content, _world, _roster, _focus, _reorders, _locations, _keys, _commands, _groupCommands, _drag, _confirm, windows);
        }
    }
}
