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
using Pit.UI.Inventory;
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
                Watched = new WatchedLocation(Sim.World);
                Clock = new TickClock(Sim.World);
                Selection = new Selection(Sim.World, Watched, new CharacterPlace(Sim.World), new CharacterHealth(Sim.World));
                Rejections = new Rejections(Sim.World, Clock);
                CharacterOrders = new CharacterOrders(Sim.World, Orders, Watched);
                Rig = new PresentationRig();
                Projection = new IsoProjection(Rig.Scene);
                Units = Rig.CreateUnitViews(Sim, Watched, Clock, Projection, out var bodies);
                Bodies = bodies;
                Pointer = new WorldPointer(Rig.Scene, Projection, Watched, Units);
                Aiming = new Aiming(Sim.World, Watched, Selection, CharacterOrders, Controls, Pointer, Rig.Config);
                AimedPlaces = new AimedPlaceReader(Sim.World, Watched, Units, Projection, Pointer, Aiming);
                AimedUnits = new AimedUnitReader(Sim.World, Watched, Pointer, Aiming);
                Strike = new AimedStrike(Aiming, AimedPlaces, AimedUnits, CharacterOrders, Rejections);
                _rosterClock = new WrittenWorldClock(Sim);
                var reads = new CharacterReads(Sim.World);
                Roster = reads.CreateRoster(Assets, _rosterClock.Clock, new ShippedPresentation().LoadConfig(), Load);
                Parts = new UiParts(Ui, Assets, Controls, Selection);
                Reader = reads.CreateBar(Selection, Parts.Looks, Assets, Roster);
                BagUse = new BagUse(Reader, Selection, Aiming, CharacterOrders, Assets, Rejections);
                View = Object.Instantiate(Ui.Config.BottomBarPrefab, Ui.Canvas.transform, false);
                View.Attach(Ui.Config, Parts.Looks, Tooltip, Parts.ItemTooltip, Parts.SkillTooltip, Parts.Drag);
                Controller = new BottomBarController(View, Reader, CharacterOrders, Aiming, Bar, Assets, Parts.Looks, Ui.CreateStack(), new BarNews(Sim.World, Clock, Rejections, Assets), Controls, Keys, Ui.Config, Parts.Drag, Clock);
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

        public WatchedLocation Watched { get; } = null!;

        public TickClock Clock { get; } = null!;

        public Selection Selection { get; } = null!;

        /// <summary>The field under the bar: its scene, camera and config.</summary>
        public PresentationRig Rig { get; } = null!;

        public IsoProjection Projection { get; } = null!;

        /// <summary>Drawn only by a test that syncs them (<see cref="AimingStage"/>).</summary>
        public UnitViews Units { get; } = null!;

        /// <summary>The dead characters' bodies, drawn with <see cref="Units"/>.</summary>
        public Bodies Bodies { get; } = null!;

        public WorldPointer Pointer { get; } = null!;

        /// <summary>The mouse is over the UI while a test says so.</summary>
        public TestPointerOverUi OverUi { get; } = new TestPointerOverUi();

        public CharacterOrders CharacterOrders { get; } = null!;

        public Aiming Aiming { get; } = null!;

        public AimedPlaceReader AimedPlaces { get; } = null!;

        public AimedUnitReader AimedUnits { get; } = null!;

        public AimedStrike Strike { get; } = null!;

        public Rejections Rejections { get; } = null!;

        public RosterReader Roster { get; } = null!;

        /// <summary>The load's end, as SaveSession tells it; a test finishes it.</summary>
        public LoadStatus Load { get; } = new LoadStatus();

        public BottomBarReader Reader { get; } = null!;

        /// <summary>What a right click on a consumable in an inventory window calls.</summary>
        public BagUse BagUse { get; } = null!;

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
            Observe(now);
            DrawBar(now);
        }

        /// <summary>The frame's first part, the presentation's: what is watched, selected and aimed, and the tick's refusals.</summary>
        public void Observe(float now)
        {
            Select();
            Clock.Observe(now);
            Rejections.Sync();
        }

        /// <summary>The frame's second part, the UI's.</summary>
        public void DrawBar(float now)
        {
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
            Sim.PutOnBar(hero, slot, skillKey, itemKey, isLooped);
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
            ExecuteEvents.Execute(target.gameObject, PointerEvent(button), ExecuteEvents.pointerClickHandler);
        }

        /// <summary>Opens the layout's lock, which is closed at the start.</summary>
        public void Unlock()
        {
            Click(View.Lock.Padlock.Control);
        }

        public void Hover(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, PointerEvent(), ExecuteEvents.pointerEnterHandler);
        }

        /// <summary>The pointer, pressed on a slot, moves; returns whether letting go there is still a click.</summary>
        public bool BeginDrag(SlotView slot)
        {
            var pointer = PointerEvent();
            pointer.eligibleForClick = true;
            ExecuteEvents.Execute(slot.gameObject, pointer, ExecuteEvents.beginDragHandler);
            return pointer.eligibleForClick;
        }

        /// <summary>Lets the drag of a slot go over another slot, as the input module does: the drop, then the drag's end.</summary>
        public void DropOn(SlotView dragged, SlotView target)
        {
            ExecuteEvents.Execute(target.gameObject, PointerEvent(), ExecuteEvents.dropHandler);
            EndDrag(dragged, target.gameObject);
        }

        /// <summary>Lets the drag of a slot go over an object, or over nothing.</summary>
        public void EndDrag(SlotView dragged, GameObject? over)
        {
            var pointer = PointerEvent();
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
            Units?.Dispose();
            Bodies?.Dispose();
            Rig?.Dispose();
            Sim.Dispose();
        }

        private void SyncSelection()
        {
            Watched.Refresh();
            Selection.Sync();
            Aiming.Sync();
            Roster.Read();
        }

        private PointerEventData PointerEvent(PointerEventData.InputButton button = PointerEventData.InputButton.Left)
        {
            return new PointerEventData(null) { button = button };
        }
    }
}
