using System;
using System.Linq;
using System.Text.RegularExpressions;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The shipped bottom bar over a watched group in the arena: warriors with empty skill bars of 30 slots, on
    /// autobattle, nobody deciding anything. The senders only write down what they were asked. A throw while building
    /// disposes what was built.
    /// </summary>
    public sealed class BottomBarStage : IDisposable
    {
        public const int SlotCount = 30;

        private readonly WatchedLocation _watched = null!;
        private readonly TickClock _clock = null!;
        // The roster's own: the tests write the world between ticks.
        private readonly WrittenWorldClock _rosterClock = null!;

        /// <param name="assets">The content the bar draws from; the shipped one by default.</param>
        /// <param name="content">The simulation's content; the tests' by default.</param>
        public BottomBarStage(int heroes = 1, int slotsPerPage = 10, ContentAssetIndex? assets = null, ContentDefinitions? content = null)
        {
            Sim = new SimTestWorld(content, decisions: false);
            try
            {
                Heroes = Enumerable.Range(0, heroes).Select(i => Sim.Hire($"hero{i}", "warrior")).ToArray();
                foreach (var hero in Heroes)
                {
                    Sim.EntityManager.GetBuffer<SkillBarSlot>(hero).AsNativeArray().AsSpan().Clear();
                }

                var group = Sim.CreateGroup(Heroes);
                Sim.SendGroup(group, "arena");
                Sim.Observe(group);

                Ui = new UiStage(Sim.World);
                Ui.Config.SlotsPerPage = slotsPerPage;
                Assets = assets ?? new ContentAssetIndex(new ShippedContent().LoadCatalog());
                _watched = new WatchedLocation(Sim.World);
                _clock = new TickClock(Sim.World);
                Selection = new Selection(Sim.World, _watched, new CharacterPlace(Sim.World), new CharacterHealth(Sim.World));
                Rejections = new Rejections(Sim.World, _clock);
                var orders = new CharacterOrders(Sim.World, Orders, _watched);
                _rosterClock = new WrittenWorldClock(Sim);
                Roster = new RosterReader(Sim.World, Assets, _rosterClock.Clock, new ShippedPresentation().LoadConfig(), new CharacterHealth(Sim.World), Load);
                Parts = new UiParts(Ui, Assets, Controls, Selection);
                Reader = new BottomBarReader(Sim.World, Selection, Parts.Looks, Roster, new CharacterHealth(Sim.World));
                View = Object.Instantiate(Ui.Config.BottomBarPrefab, Ui.Canvas.transform, false);
                View.Attach(Ui.Config, Parts.Looks, Tooltip, Parts.ItemTooltip, Parts.SkillTooltip, Parts.Drag);
                Controller = new BottomBarController(View, Reader, orders, Bar, Assets, Parts.Looks, Ui.CreateStack(), Rejections, Controls, Keys, Ui.Config, Parts.Drag);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public SimTestWorld Sim { get; }

        public Entity[] Heroes { get; } = null!;

        public Entity Hero => Heroes[0];

        public UiStage Ui { get; } = null!;

        public ContentAssetIndex Assets { get; } = null!;

        public Selection Selection { get; } = null!;

        public Rejections Rejections { get; } = null!;

        public RosterReader Roster { get; } = null!;

        /// <summary>The load's end, as SaveSession tells it; a test finishes it.</summary>
        public LoadStatus Load { get; } = new LoadStatus();

        public BottomBarReader Reader { get; } = null!;

        public BottomBarView View { get; } = null!;

        public UiParts Parts { get; } = null!;

        public Tooltip Tooltip => Parts.Tooltip;

        /// <summary>No key reaches it until it is started.</summary>
        public Controls Controls { get; } = new Controls();

        public KeyNames Keys { get; } = new KeyNames();

        public BottomBarController Controller { get; } = null!;

        /// <summary>The orders and mode changes sent.</summary>
        public RecordingCommandSender Orders { get; } = new RecordingCommandSender();

        /// <summary>The skill bar changes sent.</summary>
        public RecordingCharacterSender Bar { get; } = new RecordingCharacterSender();

        public BottomBarSnapshot Snapshot => Reader.Snapshot.Value;

        /// <summary>One frame: what is watched and selected, then the bar.</summary>
        public void Refresh(float now = 0f)
        {
            Select();
            _clock.Observe(now);
            Rejections.Sync();
            Controller.Refresh(now);
            Parts.Sync();
        }

        /// <summary>The selection and the roster of this frame, which has a new tick, without the bar.</summary>
        public void Select()
        {
            _rosterClock.ObserveWritten();
            SyncSelection();
        }

        /// <summary>As <see cref="Select"/>, but as in the game: the frame has a new tick only if the simulation ticked since the last.</summary>
        public void SelectOnRealTicks()
        {
            _rosterClock.Observe();
            SyncSelection();
        }

        /// <summary>The roster alone, read as in a frame with a new tick.</summary>
        public void ReadRosterOnNewTick()
        {
            _rosterClock.ObserveWritten();
            Roster.Read();
        }

        /// <summary>Puts a skill or an item into a slot, past the rules.</summary>
        public void SetSlot(Entity hero, int slot, string? skillKey = null, string? itemKey = null, bool isLooped = false)
        {
            Sim.EntityManager.GetBuffer<SkillBarSlot>(hero).ElementAt(slot) = new SkillBarSlot
            {
                SkillId = skillKey != null ? new ContentId(skillKey) : default,
                ItemId = itemKey != null ? new ContentId(itemKey) : default,
                IsLooped = isLooped,
            };
        }

        /// <summary>A hero's experience on its level, as if just gained.</summary>
        public void SetXp(Entity hero, long xp)
        {
            var character = Sim.EntityManager.GetComponentData<Character>(hero);
            character.Xp = xp;
            Sim.EntityManager.SetComponentData(hero, character);
        }

        public void Click(Component target, PointerEventData.InputButton button = PointerEventData.InputButton.Left)
        {
            ExecuteEvents.Execute(target.gameObject, Pointer(button), ExecuteEvents.pointerClickHandler);
        }

        /// <summary>Opens the layout's lock, which is closed at the start.</summary>
        public void Unlock()
        {
            Click(View.Lock.Padlock.Control);
        }

        public void Hover(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, Pointer(), ExecuteEvents.pointerEnterHandler);
        }

        /// <summary>The pointer, pressed on a slot, moves; returns whether letting go there is still a click.</summary>
        public bool BeginDrag(SlotView slot)
        {
            var pointer = Pointer();
            pointer.eligibleForClick = true;
            ExecuteEvents.Execute(slot.gameObject, pointer, ExecuteEvents.beginDragHandler);
            return pointer.eligibleForClick;
        }

        /// <summary>Lets the drag of a slot go over another slot, as the input module does: the drop, then the drag's end.</summary>
        public void DropOn(SlotView dragged, SlotView target)
        {
            ExecuteEvents.Execute(target.gameObject, Pointer(), ExecuteEvents.dropHandler);
            EndDrag(dragged, target.gameObject);
        }

        /// <summary>Lets the drag of a slot go over an object, or over nothing.</summary>
        public void EndDrag(SlotView dragged, GameObject? over)
        {
            var pointer = Pointer();
            pointer.pointerCurrentRaycast = new RaycastResult { gameObject = over };
            ExecuteEvents.Execute(dragged.gameObject, pointer, ExecuteEvents.endDragHandler);
        }

        public void Dispose()
        {
            if (Controls.Actions != null)
            {
                // The generated Dispose destroys its asset as in play mode.
                LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
                Controls.Dispose();
            }

            Ui?.Dispose();
            Sim.Dispose();
        }

        private void SyncSelection()
        {
            _watched.Refresh();
            Selection.Sync();
            Roster.Read();
        }

        private PointerEventData Pointer(PointerEventData.InputButton button = PointerEventData.InputButton.Left)
        {
            return new PointerEventData(null) { button = button };
        }
    }
}
