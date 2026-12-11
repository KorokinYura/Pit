using System;
using System.Linq;
using System.Text.RegularExpressions;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Groups;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The shipped group panel over a test world where nobody decides anything and many characters may be active. The
    /// sender only writes down what it was asked. A throw while building disposes what was built.
    /// </summary>
    public sealed class GroupPanelStage : IDisposable
    {
        private readonly PresentationRig? _rig;
        private readonly Bodies? _bodies;
        private float _now;
        private int _hired;

        /// <param name="hasGroupsWindow">The shipped groups window can be opened.</param>
        public GroupPanelStage(bool hasGroupsWindow = false)
        {
            Sim = new SimTestWorld(decisions: false, ticks: 1);
            try
            {
                Sim.SetSingleton(new ActiveCharacterLimit { Value = 100 });
                Ui = new UiStage();
                Watched = new WatchedLocation(Sim.World);
                Selection = new Selection(Sim.World, Watched);
                Assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
                Locations = new SendableLocations(Sim.World, Assets);
                Clock = new TickClock(Sim.World);
                Roster = new RosterReader(Sim.World, Assets, Clock, new ShippedPresentation().LoadConfig(), new CharacterHealth(Sim.World));
                _rig = new PresentationRig();
                var units = _rig.CreateUnitViews(Sim, Watched, Clock, new IsoProjection(_rig.Scene), out _bodies);
                Camera = new CameraRig(_rig.Scene, _rig.Config, Selection, units);
                Parts = new UiParts(Ui, Assets, Controls);
                View = Object.Instantiate(Ui.Config.GroupPanelPrefab, Ui.Canvas.transform, false);
                View.Attach(Ui.Config, Assets, Tooltip, BarHeight);
                Focus = new RosterFocus(Sim.World, Roster, Watched, Selection, Camera, Orders);
                Reorders = new GroupReorders(GroupOrders, Roster, Clock);
                if (hasGroupsWindow)
                {
                    Ui.UseShippedWindows();
                    Windows = Ui.CreateStack(CreateGroupsFactory(Ui));
                }
                else
                {
                    Windows = Ui.CreateStack();
                }

                Controller = new GroupPanelController(View, Roster, Watched, Focus, Orders, Windows, Controls);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public SimTestWorld Sim { get; }

        public UiStage Ui { get; } = null!;

        /// <summary>The bottom bar's height, as the panel is told.</summary>
        public float BarHeight => ((RectTransform)Ui.Config.BottomBarPrefab.transform).rect.height;

        /// <summary>The shipped content.</summary>
        public ContentAssetIndex Assets { get; } = null!;

        public WatchedLocation Watched { get; } = null!;

        public Selection Selection { get; } = null!;

        public CameraRig Camera { get; } = null!;

        public RosterReader Roster { get; } = null!;

        public SendableLocations Locations { get; } = null!;

        public TickClock Clock { get; } = null!;

        public GroupReorders Reorders { get; } = null!;

        public UiParts Parts { get; } = null!;

        public Tooltip Tooltip => Parts.Tooltip;

        public GroupPanelView View { get; } = null!;

        public GroupPanelController Controller { get; } = null!;

        public RosterFocus Focus { get; } = null!;

        public WindowStack Windows { get; } = null!;

        /// <summary>No key reaches it until it is started.</summary>
        public Controls Controls { get; } = new Controls();

        public RecordingCommandSender Orders { get; } = new RecordingCommandSender();

        public RecordingGroupSender GroupOrders { get; } = new RecordingGroupSender();

        /// <summary>The groups the panel shows, in order.</summary>
        public GroupEntryView[] Shown => View.Groups.Where(group => group.gameObject.activeSelf).ToArray();

        /// <summary>The members an entry shows, in order.</summary>
        public MemberEntryView[] MembersOf(GroupEntryView group)
        {
            return group.Members.Where(member => member.gameObject.activeSelf).ToArray();
        }

        /// <summary>A group of new warriors in the hub, or sent to a location.</summary>
        public Entity CreateGroup(int members, string? location = null)
        {
            var group = Sim.CreateGroup(Enumerable.Range(0, members).Select(_ => Sim.Hire($"hero{_hired++}", "warrior")).ToArray());
            if (location != null)
            {
                Sim.SendGroup(group, location);
            }

            return group;
        }

        public Entity Member(Entity group, int index)
        {
            return Sim.EntityManager.GetBuffer<GroupMemberEntry>(group, true)[index].Character;
        }

        /// <summary>A buff or a debuff on a character out in a location, after those it has, as if it was just put on it.</summary>
        public void AddEffect(Entity character, string key, int ticks)
        {
            Sim.EntityManager.GetBuffer<ActiveEffect>(character).Add(new ActiveEffect { EffectId = new ContentId(key), RemainingTicks = ticks });
        }

        /// <summary>One frame: what is watched and selected, the roster, the waiting reorders, the open windows, the panel, then what goes with what it came from.</summary>
        public void Refresh()
        {
            _now += 1f;
            Watched.Refresh();
            Clock.Observe(_now);
            Selection.Sync();
            Camera.Sync();
            Roster.Read();
            Reorders.Sync();
            Windows.Refresh();
            Controller.Refresh();
            Parts.Sync();
        }

        /// <summary>The groups window's factory over this world, for a UI's windows.</summary>
        public GroupsWindowFactory CreateGroupsFactory(UiStage ui)
        {
            return new GroupsWindowFactory(Sim.World, Roster, Focus, Reorders, Locations, Orders, GroupOrders, ui.Config, Tooltip, Parts.Drag, Parts.Confirm);
        }

        public void Click(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(null), ExecuteEvents.pointerClickHandler);
        }

        public void Hover(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
        }

        /// <summary>The pointer leaves it.</summary>
        public void Leave(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
        }

        public void Dispose()
        {
            if (Controls.Actions != null)
            {
                // The generated Dispose destroys its asset as in play mode.
                LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
                Controls.Dispose();
            }

            Windows?.Dispose();
            Ui?.Dispose();
            _bodies?.Dispose();
            _rig?.Dispose();
            Sim.Dispose();
        }
    }
}
