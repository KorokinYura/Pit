using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Sim.Content;
using Pit.Sim.Physics;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class PlayerOrdersTests
    {
        /// <summary>She gives the one-time rat hunt; the soldier gives nothing.</summary>
        private const string Bruna = "sergeant_bruna";
        private const string Soldier = "soldier";
        private const string Hunt = "rat_hunt";
        /// <summary>Of the field's passage to the arena.</summary>
        private readonly float2 _doorPlace = new float2(10.5f, 12.5f);
        /// <summary>Where that passage is drawn, half of it past the map's edge.</summary>
        private readonly PassageArea _doorArea = new PassageArea { Min = new float2(18f, 12f), Size = new float2(4f, 2f) };

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private RecordingCommandSender _commands = null!;
        private TestPointerOverUi _ui = null!;
        private WatchedLocation _watched = null!;
        private TickClock _clock = null!;
        private IsoProjection _projection = null!;
        private UnitViews _units = null!;
        private Bodies _bodies = null!;
        private Selection _selection = null!;
        private CameraRig _camera = null!;
        private WorldPointer _pointer = null!;
        private PlayerOrders _orders = null!;
        private NpcViews _npcs = null!;
        private PassageMarks _passages = null!;
        private HoveredPassage _hoveredPassage = null!;
        private QuestsReader _quests = null!;
        private NpcQuests _npcQuests = null!;
        private Entity _a;
        private Entity _b;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            var content = new TestContent().Create();
            var field = content.Locations.Find(location => location.Key == "field");
            field.Npcs.Add(new NpcDefinition { Key = Bruna, Cell = new int2(10, 2), Faces = new float2(-1f, 0f) });
            field.Npcs.Add(new NpcDefinition { Key = Soldier, Cell = new int2(13, 2), Faces = new float2(-1f, 0f) });
            field.Passages.Add(new PassageDefinition { Position = _doorPlace, Area = _doorArea, Target = "arena", IsFoundByWalking = true });
            var hunt = content.Quests.Find(quest => quest.Key == Hunt);
            (hunt.Giver, hunt.IsRepeatable) = (Bruna, false);
            _sim = new SimTestWorld(content);
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _commands = new RecordingCommandSender();
            _ui = new TestPointerOverUi();
            _watched = new WatchedLocation(_sim.World);
            _clock = new TickClock(_sim.World);
            _projection = new IsoProjection(_rig.Scene);
            _units = _rig.CreateUnitViews(_sim, _watched, _clock, _projection, out _bodies);
            _npcs = _rig.CreateNpcViews(_sim, _watched, _projection);
            _passages = _rig.CreatePassageMarks(_sim, _watched, _projection);
            _hoveredPassage = new HoveredPassage();
            _quests = new QuestsReader(_sim.World, _rig.Assets);
            _npcQuests = new NpcQuests(_quests, _rig.Assets);
            _selection = new Selection(_sim.World, _watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World));
            _camera = new CameraRig(_rig.Scene, _rig.Config, _selection, _units, _watched, _projection, _rig.Assets);
            _pointer = new WorldPointer(_rig.Scene, _projection, _watched, _units);
            var characterOrders = new CharacterOrders(_sim.World, _commands, _watched);
            var aiming = new Aiming(_sim.World, _watched, _selection, characterOrders, new Controls(), _pointer, _rig.Config);
            _orders = new PlayerOrders(_pointer, _rig.CreateHubPointer(_sim, _watched, _clock, _projection), _rig.CreateNpcPointer(_sim, _watched, _projection, _npcs, _npcQuests), _rig.CreatePassagePointer(_sim, _watched, _projection, _passages), _ui, _selection, characterOrders, _camera, new BuildingOpeners(), new HoveredBuilding(), _hoveredPassage, aiming, CreateStrike(aiming, _pointer, characterOrders));

            _a = _sim.Hire("a", "warrior");
            _b = _sim.Hire("b", "warrior");
            var group = _sim.CreateGroup(_a, _b);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _sim.Teleport(_b, new float2(4.5f, 1.5f));
            // Orders reach only characters under manual control; the tests of autobattle switch one back.
            _sim.SetControlMode(_a, ControlMode.Manual);
            _sim.SetControlMode(_b, ControlMode.Manual);
            _sim.Tick();
            _rig.Scene.Camera.transform.position = new Vector3(0f, 0f, -10f);
            _rig.Scene.Camera.orthographicSize = 12f;
            Draw();
            Assert.That(_selection.Selected, Is.EqualTo(_a), "precondition: a is selected");
        }

        [TearDown]
        public void DisposeWorld()
        {
            _npcs.Dispose();
            _passages.Dispose();
            _bodies.Dispose();
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void RightClickGround_MovesSelection()
        {
            var target = new float2(5.5f, 6.5f);

            _orders.Order(GroundOnScreen(target));

            Assert.That(_commands.Sent.Count, Is.EqualTo(1), string.Join("; ", _commands.Sent));
            Assert.That(_commands.Sent[0].Kind, Is.EqualTo(SentCommandKind.Move));
            Assert.That(_commands.Sent[0].Character, Is.EqualTo(_a));
            Assert.That(math.distance(_commands.Sent[0].Position, _watched.Origin + target), Is.LessThan(1e-3f));
        }

        [Test]
        public void LeftClick_GroundOrEnemy_DoesNothing()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 12.5f));
            _sim.Tick();
            Draw();

            _orders.Click(GroundOnScreen(new float2(5.5f, 6.5f)));
            _orders.Click(BodyCenterOnScreen(rat));

            Assert.That(_commands.Sent, Is.Empty, string.Join("; ", _commands.Sent));
            Assert.That(_selection.Selected, Is.EqualTo(_a));
        }

        [Test]
        public void AutoCharacter_RightClickAndStopSendNothing()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 12.5f));
            _sim.SetControlMode(_a, ControlMode.Auto);
            _sim.Tick();
            Draw();

            _orders.Order(GroundOnScreen(new float2(5.5f, 6.5f)));
            _orders.Order(BodyCenterOnScreen(rat));
            _orders.Order(BodyCenterOnScreen(_b));
            _orders.Stop();

            Assert.That(_commands.Sent, Is.Empty, string.Join("; ", _commands.Sent));
        }

        [Test]
        public void AutoCharacter_ClickOwnCharacterSelects()
        {
            _sim.SetControlMode(_b, ControlMode.Auto);
            Draw();

            _orders.Click(BodyCenterOnScreen(_b));

            Assert.That(_selection.Selected, Is.EqualTo(_b));
            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void RightClickEnemy_AttacksWithSelection()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 12.5f));
            _sim.Tick();
            Draw();

            _orders.Order(BodyCenterOnScreen(rat));

            var attacks = Sent(SentCommandKind.Attack);
            Assert.That(attacks.Length, Is.EqualTo(1), string.Join("; ", _commands.Sent));
            Assert.That(attacks[0].Character, Is.EqualTo(_a));
            Assert.That(attacks[0].Target, Is.EqualTo(rat));
            Assert.That(Sent(SentCommandKind.Move), Is.Empty);
        }

        [Test]
        public void PointerOverUi_NoRequest()
        {
            _ui.IsOver = true;

            _orders.Order(GroundOnScreen(new float2(5.5f, 6.5f)));
            _orders.Click(BodyCenterOnScreen(_b));

            Assert.That(_commands.Sent, Is.Empty);
            Assert.That(_selection.Selected, Is.EqualTo(_a), "a click over the UI selects nothing");
        }

        [Test]
        public void PointerBlockers_AnyBlockerBlocks()
        {
            // No EventSystem in an EditMode test: only the added blockers can block.
            var blockers = new PointerBlockers(new EventSystemPointer());
            Assert.That(blockers.IsPointerOverUi(), Is.False, "no blockers");

            blockers.Add(new TestPointerOverUi());
            Assert.That(blockers.IsPointerOverUi(), Is.False, "a blocker that is not under the pointer");

            blockers.Add(new TestPointerOverUi { IsOver = true });
            Assert.That(blockers.IsPointerOverUi(), Is.True);
        }

        [Test]
        public void HubView_ClicksAndKeysSendNothing()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 12.5f));
            _sim.Tick();
            Draw();
            var ratOnScreen = BodyCenterOnScreen(rat);
            var heroOnScreen = BodyCenterOnScreen(_b);

            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw();
            foreach (var point in new[] { GroundOnScreen(new float2(5.5f, 6.5f)), ratOnScreen, heroOnScreen })
            {
                _orders.Click(point);
                _orders.Order(point);
            }

            _orders.Stop();
            _orders.ToggleAuto();

            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void NoSelection_RightClickSendsNothing()
        {
            // A frame without the selection's sync: the watched location is drawn and nothing is selected yet.
            var orders = CreateOrders(new Selection(_sim.World, _watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World)));

            orders.Order(GroundOnScreen(new float2(5.5f, 6.5f)));

            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void RightClick_OffTheMap_SendsNothing()
        {
            _orders.Order(GroundOnScreen(new float2(-2.5f, 3.5f)));

            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void RightClickSelected_OrdersNothing()
        {
            _orders.Order(BodyCenterOnScreen(_a));

            Assert.That(_commands.Sent, Is.Empty, string.Join("; ", _commands.Sent));
            Assert.That(_selection.Selected, Is.EqualTo(_a));
        }

        [Test]
        public void RightClickAlly_FollowsWithSelection()
        {
            _orders.Order(BodyCenterOnScreen(_b));

            Assert.That(_commands.Sent.Select(sent => (sent.Kind, sent.Character, sent.Target)), Is.EqualTo(new[] { (SentCommandKind.Follow, _a, _b) }));
            Assert.That(_selection.Selected, Is.EqualTo(_a));
        }

        [Test]
        public void RightClickNpc_WithAQuest_WalksUpToIt()
        {
            _orders.Order(NpcOnScreen(Bruna));

            Assert.That(_commands.Sent.Select(sent => (sent.Kind, sent.Character, sent.Target)), Is.EqualTo(new[] { (SentCommandKind.Approach, _a, NpcOf(Bruna).Entity) }));
        }

        /// <summary>Nobody talks to one who gives no quest, or has none left: the click is the ground's.</summary>
        [Test]
        public void RightClickNpc_WithoutAQuestAtHand_Walks([Values] bool isQuestDone)
        {
            if (isQuestDone)
            {
                _sim.EntityManager.GetBuffer<CompletedQuest>(_sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId(Hunt) });
                _sim.Tick();
                Draw();
            }

            _orders.Order(NpcOnScreen(isQuestDone ? Bruna : Soldier));

            Assert.That(_commands.Sent.Select(sent => sent.Kind), Is.EqualTo(new[] { SentCommandKind.Move }));
        }

        /// <summary>A member who stands there already takes no click meant for the NPC; an enemy does.</summary>
        [Test]
        public void RightClickNpc_BeforeAMember_AfterAnEnemy([Values] bool hasEnemy)
        {
            var bruna = NpcOf(Bruna);
            // Lower on the screen, so in front.
            var place = bruna.LocalPosition - new float2(0.2f, 0.2f);
            // Seen there only after a tick; nothing may push it away in it.
            _sim.MakeImmovable(_b);
            _sim.Teleport(_b, place);
            _sim.Tick();
            Draw();
            var rat = hasEnemy ? _sim.SpawnEnemy("rat", "field", place) : Entity.Null;
            // No tick: physics would push the bodies away.
            Draw();
            var point = BodyCenterOnScreen(hasEnemy ? rat : _b);
            Assert.That(_pointer.Pick(point).Kind, Is.Not.EqualTo(PointerHitKind.Ground), "precondition");
            Assert.That(Vector2.Distance(point, NpcOnScreen(Bruna)), Is.LessThan(20f), "precondition: on her figure too");

            _orders.Order(point);

            Assert.That(_commands.Sent.Select(sent => (sent.Kind, sent.Target)), Is.EqualTo(new[] { hasEnemy ? (SentCommandKind.Attack, rat) : (SentCommandKind.Approach, bruna.Entity) }));
        }

        [Test]
        public void RightClickPassage_WalksUpToIt()
        {
            _orders.Order(GroundOnScreen(_doorPlace));

            Assert.That(_commands.Sent.Select(sent => (sent.Kind, sent.Character, sent.Target)), Is.EqualTo(new[] { (SentCommandKind.Approach, _a, Door) }));
        }

        /// <summary>A member who stands in the door takes no click meant for it; an enemy does.</summary>
        [Test]
        public void RightClickPassage_BeforeAMember_AfterAnEnemy([Values] bool hasEnemy)
        {
            _sim.Teleport(_b, _doorPlace);
            _sim.Tick();
            Draw();
            var rat = hasEnemy ? _sim.SpawnEnemy("rat", "field", _doorPlace) : Entity.Null;
            // No tick: physics would push the bodies away.
            Draw();
            // On the figure, just above its feet.
            var point = _rig.ToScreen(_projection.ToView(_doorPlace) + new Vector3(0f, 0.15f, 0f));
            Assert.That(_pointer.Pick(point).Kind, Is.Not.EqualTo(PointerHitKind.Ground), "precondition");

            _orders.Order(point);

            Assert.That(_commands.Sent.Select(sent => (sent.Kind, sent.Target)), Is.EqualTo(new[] { hasEnemy ? (SentCommandKind.Attack, rat) : (SentCommandKind.Approach, Door) }));
        }

        [TestCase(19f, 13f)]
        [TestCase(21f, 13f)]
        public void RightClickEntrance_WalksUpToItsPassage(float x, float y)
        {
            _orders.Order(GroundOnScreen(new float2(x, y)));

            Assert.That(_commands.Sent.Select(sent => (sent.Kind, sent.Character, sent.Target)), Is.EqualTo(new[] { (SentCommandKind.Approach, _a, Door) }));
        }

        /// <summary>Nothing says that it is one: the character walks there and finds it by arriving.</summary>
        [TestCase(19f, 13f)]
        [TestCase(21f, 13f)]
        public void RightClickEntrance_NotFoundYet_WalksToItsPlace(float x, float y)
        {
            _sim.CloseLocation("arena");
            Draw();
            var point = GroundOnScreen(new float2(x, y));

            _orders.Hover(point);
            _orders.Order(point);

            Assert.That(_hoveredPassage.IsAny, Is.False);
            Assert.That(_commands.Sent.Select(sent => (sent.Kind, sent.Character)), Is.EqualTo(new[] { (SentCommandKind.Move, _a) }));
            Assert.That(math.distance(_commands.Sent[0].Position, _watched.Origin + _doorPlace), Is.LessThan(1e-3f));
        }

        /// <summary>As on any ground: a passage that took the click would give itself away.</summary>
        [Test]
        public void RightClickMember_InAnUnfoundEntrance_Follows()
        {
            _sim.CloseLocation("arena");
            _sim.Teleport(_b, new float2(18.7f, 13f));
            _sim.Tick();
            Draw();

            _orders.Order(BodyCenterOnScreen(_b));

            Assert.That(_commands.Sent.Select(sent => (sent.Kind, sent.Target)), Is.EqualTo(new[] { (SentCommandKind.Follow, _b) }));
        }

        [Test]
        public void RightClickItself_BesideAPassage_DoesNothing()
        {
            var point = StandInTheDoor(_a);

            _orders.Order(point);
            _orders.Hover(point);

            Assert.That(_commands.Sent, Is.Empty);
            Assert.That(_hoveredPassage.IsAny, Is.False);
        }

        [Test]
        public void LeftClickPassage_DoesNothing()
        {
            _orders.Click(GroundOnScreen(_doorPlace));

            Assert.That(_commands.Sent, Is.Empty);
            Assert.That(_selection.Selected, Is.EqualTo(_a));
        }

        [Test]
        public void Hover_Passage_NamedOffTheUiOnly()
        {
            var door = GroundOnScreen(_doorPlace);

            _orders.Hover(door);
            Assert.That((_hoveredPassage.Target, _hoveredPassage.Point), Is.EqualTo((new ContentId("arena"), door)));

            _orders.Hover(GroundOnScreen(new float2(5.5f, 6.5f)));
            Assert.That(_hoveredPassage.IsAny, Is.False, "off it");

            _ui.IsOver = true;
            _orders.Hover(door);
            Assert.That(_hoveredPassage.IsAny, Is.False, "over the UI");
        }

        /// <summary>The name says what a right click there would do.</summary>
        [Test]
        public void Hover_PassageTheClickWouldNotTake_NotNamed()
        {
            var door = StandInTheDoor(_b);
            _orders.Hover(door);
            Assert.That(_hoveredPassage.IsAny, Is.True, "precondition: a member doesn't take the click");

            var rat = _sim.SpawnEnemy("rat", "field", _doorPlace);
            Draw();
            _orders.Hover(door);
            Assert.That(_hoveredPassage.IsAny, Is.False, "an enemy does");

            _sim.EntityManager.DestroyEntity(rat);
            _sim.SetControlMode(_a, ControlMode.Auto);
            _sim.Tick();
            Draw();
            _orders.Hover(door);
            Assert.That(_hoveredPassage.IsAny, Is.False, "autobattle takes no orders");
        }

        [Test]
        public void LeftClickNpc_DoesNothing()
        {
            _orders.Click(NpcOnScreen(Bruna));

            Assert.That(_commands.Sent, Is.Empty);
            Assert.That(_selection.Selected, Is.EqualTo(_a));
        }

        /// <summary>In a melee the margin of a body in front must not take the click meant for the enemy behind it.</summary>
        [Test]
        public void RightClickEnemy_OwnCharacterInFront_Attacks([Values] bool isSelected)
        {
            var front = isSelected ? _a : _b;
            // Local +x goes up the screen, so to the back. No tick: physics would push the bodies apart.
            var rat = _sim.SpawnEnemy("rat", "field", _sim.LocalPosition(front) + new float2(0.1f, 0f));
            Draw();
            var (near, far) = (FindVisible(front).PickBounds, FindVisible(rat).PickBounds);
            var point = _rig.ToScreen(0.5f * (Vector2.Max(near.min, far.min) + Vector2.Min(near.max, far.max)));
            Assert.That(_pointer.TryPickUnit(point, TeamKind.Enemies, out _), Is.True, "precondition: the enemy is under the pointer too");
            Assert.That(_pointer.Pick(point).Unit, Is.EqualTo(front), "precondition: drawn in front");

            _orders.Order(point);

            Assert.That(_commands.Sent.Select(sent => (sent.Kind, sent.Character, sent.Target)), Is.EqualTo(new[] { (SentCommandKind.Attack, _a, rat) }));
        }

        [Test]
        public void ClickOwnCharacter_SelectsWithoutRequests()
        {
            _orders.Click(BodyCenterOnScreen(_b));

            Assert.That(_selection.Selected, Is.EqualTo(_b));
            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void ClickOwnCharacter_FollowsAgain()
        {
            _camera.Pan(new Vector2(50f, 0f));
            Assert.That(_camera.IsFollowing, Is.False, "precondition: the camera was panned away");

            _orders.Click(BodyCenterOnScreen(_a));

            Assert.That(_camera.IsFollowing, Is.True);
            Assert.That(_selection.Selected, Is.EqualTo(_a));
            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void OtherGroupsCharacter_IsGround()
        {
            var stranger = _sim.Hire("stranger", "warrior");
            var otherGroup = _sim.CreateGroup(stranger);
            _sim.SendGroup(otherGroup, "field");
            _sim.Teleport(stranger, new float2(6.5f, 6.5f));
            _sim.Tick();
            Draw();

            _orders.Click(BodyCenterOnScreen(stranger));
            Assert.That(_commands.Sent, Is.Empty, "a left click");

            _orders.Order(BodyCenterOnScreen(stranger));

            Assert.That(_selection.Selected, Is.EqualTo(_a));
            var moves = Sent(SentCommandKind.Move);
            Assert.That(moves.Length, Is.EqualTo(1), string.Join("; ", _commands.Sent));
            Assert.That(moves[0].Character, Is.EqualTo(_a));
            Assert.That(Sent(SentCommandKind.Attack), Is.Empty);
        }

        [Test]
        public void Stop_StopsTheSelected()
        {
            _orders.Stop();

            Assert.That(_commands.Sent.Select(sent => (sent.Kind, sent.Character)), Is.EqualTo(new[] { (SentCommandKind.Stop, _a) }));
        }

        [Test]
        public void Stop_NoSelection_Nothing()
        {
            var orders = CreateOrders(new Selection(_sim.World, _watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World)));

            orders.Stop();

            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void ToggleAuto_SendsTheOtherMode()
        {
            _orders.ToggleAuto();
            _sim.SetControlMode(_a, ControlMode.Auto);
            _orders.ToggleAuto();

            Assert.That(_commands.Sent.Count, Is.EqualTo(2));
            Assert.That(_commands.Sent[0].Kind, Is.EqualTo(SentCommandKind.ControlMode));
            Assert.That(_commands.Sent[0].Character, Is.EqualTo(_a));
            Assert.That(_commands.Sent[0].Mode, Is.EqualTo(ControlMode.Auto), "manual control goes to autobattle");
            Assert.That(_commands.Sent[1].Kind, Is.EqualTo(SentCommandKind.ControlMode));
            Assert.That(_commands.Sent[1].Mode, Is.EqualTo(ControlMode.Manual), "autobattle goes to manual control");
        }

        /// <summary>A dead one takes no orders; its control mode, which it gets up with, can be switched, as in the hub.</summary>
        [Test]
        public void DeadOneSelected_NoOrders_SwitchWorks()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 12.5f));
            _sim.RequestDamage(_b, 100000);
            _sim.Tick();
            Draw();
            Assert.That(_selection.TrySelect(_b), Is.True, "precondition");
            Draw();

            _orders.Order(GroundOnScreen(new float2(5.5f, 6.5f)));
            _orders.Order(BodyCenterOnScreen(rat));
            _orders.Order(BodyCenterOnScreen(_a));
            _orders.Stop();
            Assert.That(_commands.Sent, Is.Empty, string.Join("; ", _commands.Sent));

            _orders.ToggleAuto();
            Assert.That(_commands.Sent.Select(sent => (sent.Kind, sent.Character)), Is.EqualTo(new[] { (SentCommandKind.ControlMode, _b) }));
        }

        [Test]
        public void ToggleAuto_NoSelection_Nothing()
        {
            var orders = CreateOrders(new Selection(_sim.World, _watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World)));

            orders.ToggleAuto();

            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void Zoom_WheelForwardZoomsIn()
        {
            float start = _camera.CurrentZoom;

            _orders.Zoom(120f);

            Assert.That(_camera.CurrentZoom, Is.EqualTo(start - _rig.Config.ZoomStep), "one step closer, whatever the scroll size");

            _orders.Zoom(-0.5f);

            Assert.That(_camera.CurrentZoom, Is.EqualTo(start));
        }

        [Test]
        public void Zoom_OverUi_Ignored()
        {
            float start = _camera.CurrentZoom;
            _ui.IsOver = true;

            _orders.Zoom(1f);

            Assert.That(_camera.CurrentZoom, Is.EqualTo(start));
        }

        [Test]
        public void Pan_MovesCameraAndFollowBringsItBack()
        {
            var followed = _rig.Scene.CameraTarget.position;

            _orders.BeginPan();
            _orders.Pan(new Vector2(30f, 10f));

            Assert.That(_camera.IsFollowing, Is.False);
            Assert.That(_rig.Scene.CameraTarget.position, Is.Not.EqualTo(followed));

            _orders.Follow();

            Assert.That(_camera.IsFollowing, Is.True);
        }

        [Test]
        public void Pan_OverUi_Ignored()
        {
            var followed = _rig.Scene.CameraTarget.position;
            _ui.IsOver = true;

            _orders.BeginPan();
            _ui.IsOver = false;
            _orders.Pan(new Vector2(30f, 10f));

            Assert.That(_camera.IsFollowing, Is.True, "a drag that started over the UI never pans, even off it");
            Assert.That(_rig.Scene.CameraTarget.position, Is.EqualTo(followed));

            _orders.BeginPan();
            _orders.Pan(new Vector2(30f, 10f));

            Assert.That(_camera.IsFollowing, Is.False, "the next drag, started off the UI, pans");
        }

        [Test]
        public void HubClick_Building_OpensThroughOpeners()
        {
            using var village = new VillageStage();
            village.ShowHub();
            var opener = new TestBuildingOpener();
            village.Openers.Add(opener);

            village.Orders.Click(village.PointOn(BuildingKind.Storehouse));
            village.Orders.Click(village.PointOn(BuildingKind.QuestBoard));
            village.Orders.Click(village.PointOn(BuildingKind.None));
            village.Orders.Click(village.PointOnObject("well_tile"));

            Assert.That(opener.Opened, Is.EqualTo(new[] { BuildingKind.Storehouse, BuildingKind.QuestBoard }), "a plain house or an object opens nothing");
            Assert.That(village.Commands.Sent, Is.Empty, "a click in the village orders nobody");
        }

        [Test]
        public void Click_OwnWalker_SelectsIt_CameraStays()
        {
            using var village = new VillageStage();
            var a = village.Sim.Hire("a", "warrior");
            village.ShowHub();
            var walker = village.WalkerOf(a);
            village.PlaceInSight(walker);
            var target = village.Rig.Scene.CameraTarget.position;

            village.Orders.Click(village.PointOn(walker));
            village.Draw(0f);

            Assert.That(village.Selection.Selected, Is.EqualTo(a), "the walker's character is selected");
            Assert.That(village.Rig.Scene.CameraTarget.position, Is.EqualTo(target), "the camera stays");
            Assert.That(village.Camera.IsFollowing, Is.False, "and doesn't follow in the village");
            Assert.That(village.Commands.Sent, Is.Empty, "selecting orders nobody");
        }

        [Test]
        public void HubRightClick_DoesNothing()
        {
            using var village = new VillageStage();
            var a = village.Sim.Hire("a", "warrior");
            village.ShowHub();
            var opener = new TestBuildingOpener();
            village.Openers.Add(opener);
            var walker = village.WalkerOf(a);
            village.PlaceInSight(walker);

            village.Orders.Order(village.PointOn(walker));
            village.Orders.Order(village.PointOn(BuildingKind.Tavern));

            Assert.That(village.Selection.Selected, Is.EqualTo(Entity.Null));
            Assert.That(opener.Opened, Is.Empty);
            Assert.That(village.Commands.Sent, Is.Empty);
        }

        [Test]
        public void Click_Villager_SelectsNothing()
        {
            using var village = new VillageStage();
            village.ShowHub();
            var villager = village.Walkers.Walkers.First(walker => walker.IsVillager);
            village.PlaceInSight(villager);

            Assert.That(village.Pointer.Pick(village.PointOn(villager)).Kind, Is.Not.EqualTo(PointerHitKind.OwnCharacter), "a villager is scenery");
            Assert.DoesNotThrow(() => village.Orders.Click(village.PointOn(villager)));

            Assert.That(village.Selection.Selected, Is.EqualTo(Entity.Null));
            Assert.That(village.Commands.Sent, Is.Empty);
        }

        [Test]
        public void Click_WalkerInFrontOfBuilding_WalkerWins()
        {
            using var village = new VillageStage();
            var a = village.Sim.Hire("a", "warrior");
            village.ShowHub();
            var opener = new TestBuildingOpener();
            village.Openers.Add(opener);
            var walker = village.WalkerOf(a);
            var pivot = village.FrontStripPivot(BuildingKind.Tavern);
            var body = village.Rig.Looks.PickBoundsOf(walker.View.Look!);

            // Feet just in front of the tavern's front strip (lower on screen), body over it.
            village.PlaceInView(walker, pivot + new Vector3(0f, -0.05f, 0f));
            var point = village.PointOn(walker);
            var viewPoint = pivot + new Vector3(0f, -0.05f, 0f) + (Vector3)body.center;
            int strip = village.Frame.Props.FindAt(viewPoint, buildingsOnly: true);
            Assert.That(strip >= 0 && village.Frame.Props.KindOf(strip) == BuildingKind.Tavern, Is.True, "precondition: the tavern's strip is under the walker's body");
            village.Orders.Click(point);

            Assert.That(village.Selection.Selected, Is.EqualTo(a), "the walker in front wins");
            Assert.That(opener.Opened, Is.Empty, "the tavern doesn't open");
            village.Orders.Hover(point);
            Assert.That(village.Hovered.Kind, Is.EqualTo(BuildingKind.None), "nor does it light up under the walker");
        }

        [Test]
        public void Click_WalkerBehindBuilding_BuildingWins()
        {
            using var village = new VillageStage();
            var a = village.Sim.Hire("a", "warrior");
            village.ShowHub();
            var opener = new TestBuildingOpener();
            village.Openers.Add(opener);
            var walker = village.WalkerOf(a);
            var pivot = village.FrontStripPivot(BuildingKind.Tavern);
            var body = village.Rig.Looks.PickBoundsOf(walker.View.Look!);

            // Feet behind the tavern's front strip (higher on screen, farther from the viewer), body under its wall.
            var feet = pivot + new Vector3(0f, 0.3f, 0f);
            village.PlaceInView(walker, feet);
            var point = village.PointOn(walker);
            int strip = village.Frame.Props.FindAt(feet + (Vector3)body.center, buildingsOnly: true);
            Assert.That(strip >= 0 && village.Frame.Props.KindOf(strip) == BuildingKind.Tavern, Is.True, "precondition: the tavern's strip is under the walker's body");
            Assert.That(village.Frame.Props.IsDrawnInFront(feet + (Vector3)body.center, feet), Is.True, "precondition: the strip is drawn in front of the walker");

            village.Orders.Hover(point);
            Assert.That(village.Hovered.Kind, Is.EqualTo(BuildingKind.Tavern), "the tavern lights up: the walker is hidden behind it");
            village.Orders.Click(point);

            Assert.That(opener.Opened, Is.EqualTo(new[] { BuildingKind.Tavern }), "the tavern opens");
            Assert.That(village.Selection.Selected, Is.EqualTo(Entity.Null), "the hidden walker isn't selected");
        }

        [Test]
        public void Click_WalkerWhoseCharacterLeft_NothingSelected_NoException()
        {
            using var village = new VillageStage();
            var a = village.Sim.Hire("a", "warrior");
            var group = village.Sim.CreateGroup(a);
            village.ShowHub();
            var walker = village.WalkerOf(a);
            village.PlaceInSight(walker);
            var point = village.PointOn(walker);

            // Sent out after the frame was drawn: the walker is still on the screen.
            village.Sim.SendGroup(group, "field");
            Assert.That(village.Pointer.Pick(point).Unit, Is.EqualTo(a), "precondition: the walker drawn last frame is under the pointer");

            Assert.DoesNotThrow(() => village.Orders.Click(point));
            Assert.That(village.Selection.Selected, Is.EqualTo(Entity.Null));
            Assert.That(village.Commands.Sent, Is.Empty);
        }

        [Test]
        public void HubClick_NoOpenerAdded_DoesNothing()
        {
            using var village = new VillageStage();
            village.ShowHub();

            Assert.DoesNotThrow(() => village.Orders.Click(village.PointOn(BuildingKind.Tavern)));

            Assert.That(village.Commands.Sent, Is.Empty);
            Assert.That(village.Selection.Selected, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void HubClick_OverUi_DoesNothing()
        {
            using var village = new VillageStage();
            village.ShowHub();
            var opener = new TestBuildingOpener();
            village.Openers.Add(opener);
            village.Ui.IsOver = true;

            village.Orders.Click(village.PointOn(BuildingKind.Tavern));

            Assert.That(opener.Opened, Is.Empty);
        }

        private PlayerOrders CreateOrders(Selection selection)
        {
            Assert.That(_watched.IsLocation, Is.True, "precondition: a location is watched");
            Assert.That(selection.Selected, Is.EqualTo(Entity.Null), "precondition: nothing is selected");
            var pointer = new WorldPointer(_rig.Scene, _projection, _watched, _units);
            var characterOrders = new CharacterOrders(_sim.World, _commands, _watched);
            var camera = new CameraRig(_rig.Scene, _rig.Config, selection, _units, _watched, _projection, _rig.Assets);
            var aiming = new Aiming(_sim.World, _watched, selection, characterOrders, new Controls(), pointer, _rig.Config);
            return new PlayerOrders(pointer, _rig.CreateHubPointer(_sim, _watched, _clock, _projection), _rig.CreateNpcPointer(_sim, _watched, _projection, _npcs, _npcQuests), _rig.CreatePassagePointer(_sim, _watched, _projection, _passages), _ui, selection, characterOrders, camera, new BuildingOpeners(), new HoveredBuilding(), _hoveredPassage, aiming, CreateStrike(aiming, pointer, characterOrders));
        }

        private AimedStrike CreateStrike(Aiming aiming, WorldPointer pointer, CharacterOrders characterOrders)
        {
            return new AimedStrike(aiming, new AimedPlaceReader(_sim.World, _watched, _units, _projection, pointer, aiming), new AimedUnitReader(_sim.World, _watched, pointer, aiming), characterOrders, new Rejections(_sim.World, _clock));
        }

        /// <summary>Puts a character on the passage's place and gives a point on its figure, just above its feet.</summary>
        private Vector2 StandInTheDoor(Entity character)
        {
            _sim.Teleport(character, _doorPlace);
            _sim.Tick();
            Draw();
            var point = _rig.ToScreen(_projection.ToView(_doorPlace) + new Vector3(0f, 0.15f, 0f));
            Assert.That(_pointer.Pick(point).Unit, Is.EqualTo(character), "precondition");
            return point;
        }

        /// <summary>One frame of the loop's order.</summary>
        private void Draw()
        {
            _now += 1f;
            _watched.Refresh();
            _clock.Observe(_now);
            _units.Sync(_now);
            _npcs.Sync(_now);
            _passages.Sync();
            _selection.Sync();
            _camera.Sync();
            _quests.Read();
        }

        private Entity Door => new PassageContent().Find(_sim, "arena");

        private SentCommand[] Sent(SentCommandKind kind)
        {
            return _commands.Sent.Where(command => command.Kind == kind).ToArray();
        }

        private Vector2 GroundOnScreen(float2 localPosition)
        {
            return _rig.ToScreen(_projection.ToView(localPosition));
        }

        private VisibleNpc NpcOf(string key)
        {
            return _npcs.Visible.Single(npc => npc.DefinitionId == new ContentId(key));
        }

        private Vector2 NpcOnScreen(string key)
        {
            var npc = NpcOf(key);
            return _rig.ToScreen(_rig.Looks.PickAreaOf(npc.View, npc.View.Position).center);
        }

        private Vector2 BodyCenterOnScreen(Entity unit)
        {
            return _rig.ToScreen(FindVisible(unit).PickBounds.center);
        }

        private VisibleUnit FindVisible(Entity unit)
        {
            foreach (var visible in _units.Visible)
            {
                if (visible.Entity == unit)
                {
                    return visible;
                }
            }

            throw new AssertionException($"{unit} is not visible.");
        }
    }
}
