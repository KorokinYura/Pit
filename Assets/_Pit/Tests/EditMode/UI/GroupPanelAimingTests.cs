using System;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Input;
using Pit.Presentation.Loot;
using Pit.Presentation.PixelFont;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    /// <summary>
    /// The target of an aimed skill picked on the group panel: the shipped panel over the bottom bar and the field
    /// (<see cref="AimingStage"/>). Three heroes in the arena, the selected one with a heal for one ally, a resurrection and its
    /// scroll; the second stands out of the heal's reach.
    /// </summary>
    public sealed class GroupPanelAimingTests
    {
        private const int Plain = AimingStage.Plain;
        private const int Circle = AimingStage.Circle;
        private const int Mend = AimingStage.Mend;
        private const int RaiseSlot = AimingStage.RaiseSlot;
        private const int ScrollSlot = AimingStage.ScrollSlot;
        private const int Nothing = -1;
        private const string OnlyMembers = "Only a living member of the group.";
        private const string NobodyToRaise = "Nobody to raise there.";
        private const string NoLongerRaisable = "This one can't be raised any more.";
        // A double click's second one.
        private const float Soon = 0.1f;

        private AimingStage _stage = null!;
        private FieldLabelFactory _labels = null!;
        private UnitOutline _outline = null!;
        private AimedUnitHighlight _highlight = null!;
        private WindowStack _windows = null!;
        private GroupPanelView _view = null!;
        private GroupPanelController _panel = null!;

        /// <summary>Whose entry the aimed skill can't be used on.</summary>
        public enum Refused
        {
            StrangerBeside = 0,
            StrangerElsewhere = 10,
            StrangerInTheHub = 20,
            Dead = 30,
            Living = 40,
            DeadStranger = 50,
            GettingUp = 60,
        }

        private SimTestWorld Sim => _stage.Sim;

        private Entity Member => _stage.Bar.Heroes[1];

        private Entity Other => _stage.Bar.Heroes[2];

        private Entity Group => Sim.EntityManager.GetComponentData<GroupMember>(_stage.Hero).Group;

        private float Guard => _stage.Rig.Config.AimClickGuard;

        [SetUp]
        public void CreateStage()
        {
            _stage = new AimingStage(content => new ManaTransferContent().Add(new ReviveContent().Add(content)), heroes: 3);
            _stage.ArmToRaise();
            var bar = _stage.Bar;
            var rig = _stage.Rig;
            _labels = new FieldLabelFactory(rig.Scene, rig.Config, new PixelTextFactory(rig.Config), rig.Destroyer);
            _outline = new UnitOutline(rig.Scene, rig.Config, rig.Destroyer);
            _highlight = new AimedUnitHighlight(Sim.World, bar.AimedUnits, bar.Units, bar.Bodies, new SpriteFigures(), _outline, _labels, rig.Scene, rig.Config, rig.NameColors, rig.Destroyer);
            var ui = bar.Ui;
            _windows = ui.CreateStack();
            _view = Object.Instantiate(ui.Config.GroupPanelPrefab, ui.Canvas.transform, false);
            _view.Attach(ui.Config, bar.Assets, bar.Parts.Facts, bar.Tooltip, ((RectTransform)ui.Config.BottomBarPrefab.transform).rect.height);
            var focus = new RosterFocus(Sim.World, bar.Roster, bar.Watched, bar.Selection, _stage.Camera, bar.Orders);
            _panel = new GroupPanelController(_view, bar.Roster, new QuestsReader(Sim.World, bar.Assets), bar.Watched, bar.Selection, new SendableLocations(Sim.World, bar.Assets), focus, bar.Orders, _windows, bar.Controls, bar.Keys, bar.Aiming, bar.Strike);
            Draw();
        }

        [TearDown]
        public void DisposeStage()
        {
            // In reverse, and only what SetUp got to build before a throw.
            _windows?.Dispose();
            _highlight?.Dispose();
            _outline?.Dispose();
            _labels?.Dispose();
            _stage?.Dispose();
            _windows = null!;
            _highlight = null!;
            _outline = null!;
            _labels = null!;
            _stage = null!;
        }

        /// <summary>One use on that member, out of the heal's reach as the member is, and nothing else: nobody is selected.</summary>
        [Test]
        public void Heal_ClickOnEntry_UsedOnThatMember_AndEnds([Values] bool isOnTheScreen)
        {
            LookAway(isOnTheScreen);
            _stage.Press(Mend);

            ClickEntry(Member);
            Draw(Soon);

            AssertUsed(Mend, Member);
        }

        [Test]
        public void Heal_ClickOnOwnEntry_UsedOnOneself()
        {
            _stage.Press(Mend);

            ClickEntry(_stage.Hero);
            Draw(Soon);

            AssertUsed(Mend, _stage.Hero);
        }

        [Test]
        public void Raise_ClickOnDeadMembersEntry_UsedOnThatOne([Values(RaiseSlot, ScrollSlot)] int slot, [Values] bool isOnTheScreen)
        {
            _stage.Fall((Member, new float2(2.5f, 5.5f)), (Other, new float2(4.3f, 5.5f)));
            LookAway(isOnTheScreen);
            _stage.Press(slot);

            ClickEntry(Member);
            Draw(Soon);

            AssertUsed(slot, Member);
        }

        /// <summary>The words of a click on the figure; nothing is sent, nobody selected or watched, nobody outlined, and the next click may hit.</summary>
        [TestCase(Mend, Refused.StrangerBeside, OnlyMembers)]
        [TestCase(Mend, Refused.StrangerElsewhere, OnlyMembers)]
        [TestCase(Mend, Refused.StrangerInTheHub, OnlyMembers)]
        [TestCase(Mend, Refused.Dead, OnlyMembers)]
        [TestCase(RaiseSlot, Refused.Living, NobodyToRaise)]
        [TestCase(RaiseSlot, Refused.DeadStranger, NobodyToRaise)]
        [TestCase(RaiseSlot, Refused.GettingUp, NoLongerRaisable)]
        [TestCase(ScrollSlot, Refused.Living, NobodyToRaise)]
        public void ClickOnEntry_WhereItCantBeUsed_SaysWhy_AimingGoesOn(int slot, Refused refused, string reason)
        {
            var clicked = Arrange(refused);
            Draw();
            _stage.Press(slot);
            HoverEntry(clicked);
            Draw(Soon);
            Assert.That(_highlight.Shown, Is.EqualTo(Entity.Null), "nobody to outline");

            ClickEntry(clicked);
            Draw(Soon);

            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(_stage.Hero));
            Assert.That(_stage.Aiming.IsAt(_stage.Hero, slot), Is.True);
            Assert.That(_stage.Reason, Is.EqualTo(reason));

            var target = slot == Mend ? _stage.Hero : Other;
            ClickEntry(target);
            Draw(Soon);
            AssertUsed(slot, target);
        }

        /// <summary>Mana for one who knows the skill, oneself too: no outline, the click says why and the aiming goes on to another.</summary>
        [Test]
        public void ClickOnEntry_OfOneWhoKnowsTheSkill_SaysWhy_AimingGoesOn([Values] bool isOneself)
        {
            const int slot = AimingStage.GiveSlot;
            _stage.ArmToGive(Member);
            Draw();
            var knower = isOneself ? _stage.Hero : Member;
            _stage.Press(slot);
            HoverEntry(knower);
            Draw(Soon);
            Assert.That(_highlight.Shown, Is.EqualTo(Entity.Null), "nobody to outline");

            ClickEntry(knower);
            Draw(Soon);

            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(_stage.Aiming.IsAt(_stage.Hero, slot), Is.True);
            Assert.That(_stage.Reason, Is.EqualTo("Not on one who knows this skill."));

            HoverEntry(Other);
            Draw(Soon);
            Assert.That(_highlight.Shown, Is.EqualTo(Other));
            ClickEntry(Other);
            Draw(Soon);
            AssertUsed(slot, Other);
        }

        [Test]
        public void AimedAtNoAlly_ClickOnEntry_Selects([Values(Nothing, Plain, Circle)] int slot)
        {
            Aim(slot);
            HoverEntry(Member);
            Draw(Soon);
            Assert.That(_highlight.Shown, Is.EqualTo(Entity.Null), "no member is its target");

            ClickEntry(Member);
            Draw(Soon);

            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(Member));
            Assert.That(_stage.Aiming.IsOn, Is.False, "another character");
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>A dead one is somebody else too: the aiming ends, and nothing is said.</summary>
        [Test]
        public void AimedAtNoAlly_ClickOnDeadMembersEntry_SelectsIt([Values(Nothing, Plain, Circle)] int slot)
        {
            _stage.Fall((Member, new float2(2.5f, 5.5f)));
            Aim(slot);

            ClickEntry(Member);
            Draw(Soon);

            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(Member));
            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Reason, Is.Null);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);

            _stage.Press(Mend);
            Assert.That(_stage.Aiming.IsOn, Is.False, "a dead one aims nothing");
        }

        [Test]
        public void HealAimed_ClickOnGroupsHeader_WatchesIt_AimingGoesOn()
        {
            var others = Sim.EntityManager.GetComponentData<GroupMember>(AddStranger("cellar")).Group;
            Draw();
            _stage.Press(Mend);

            _stage.Bar.Click(_view.Groups.Single(group => group.Group == others));

            Assert.That(_stage.Bar.Orders.Sent.Select(sent => (sent.Kind, sent.Target)), Is.EqualTo(new[] { (SentCommandKind.ObserveGroup, others) }));
            Assert.That(_stage.Aiming.IsOn, Is.True);
        }

        [Test]
        public void HealAimed_RightClickOnEntry_NotTheAimings()
        {
            _stage.Press(Mend);

            _stage.Bar.Click(Entry(Member), PointerEventData.InputButton.Right);
            Draw(Soon);

            Assert.That(_stage.Aiming.IsAt(_stage.Hero, Mend), Is.True);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>The second click of a double click on the entry, whichever the first was on; once the guard is over a click selects.</summary>
        [Test]
        public void DoubleClick_SecondOnEntryDoesNothing_LaterOneSelects([Values] bool isFirstOnFigure)
        {
            _stage.Press(Mend);
            if (isFirstOnFigure)
            {
                _stage.Orders.Click(_stage.BodyOnScreen(Member));
            }
            else
            {
                ClickEntry(Member);
            }

            ClickEntry(Member);
            Draw(Soon);
            ClickEntry(Member);
            AssertUsed(Mend, Member);

            Draw(Guard);
            ClickEntry(Member);
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(Member));
        }

        /// <summary>The click was on its way to the entry when the heal began to cool down.</summary>
        [Test]
        public void EndedByItself_ClickOnEntryDoesNothing_LaterOneSelects()
        {
            _stage.Press(Mend);
            _stage.Cool(Mend, 100);
            Draw(Soon);
            Assert.That(_stage.Aiming.IsOn, Is.False, "precondition: ended");

            ClickEntry(Member);
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(_stage.Hero));

            Draw(Guard);
            ClickEntry(Member);
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(Member));
        }

        [Test]
        public void CalledOff_ClickOnEntrySelectsAtOnce()
        {
            _stage.Press(Mend);
            _stage.Orders.Order(_stage.BodyOnScreen(Member));

            ClickEntry(Member);

            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(Member));
        }

        /// <summary>An aiming that took no entries holds no click on one back, only those on the world.</summary>
        [Test]
        public void AfterABlow_ClickOnEntrySelectsAtOnce()
        {
            var rat = _stage.AddRat(_stage.Center + new float2(-0.9f, 0f));
            _stage.Press(Plain);
            _stage.Orders.Click(_stage.BodyOnScreen(rat));
            Assert.That(_stage.Aiming.HoldsClicks, Is.True, "precondition: just struck");

            ClickEntry(Member);

            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(Member));
        }

        /// <summary>The user goes to autobattle before the frame sees it: the click was the aiming's, so it selects nobody.</summary>
        [Test]
        public void UserTakesNoOrders_ClickOnEntryEndsSilently()
        {
            _stage.Press(Mend);
            Sim.SetControlMode(_stage.Hero, ControlMode.Auto);

            ClickEntry(Member);
            ClickEntry(Member);
            Draw(Soon);

            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Reason, Is.Null);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(_stage.Hero));
        }

        /// <summary>The panel still shows it alive.</summary>
        [Test]
        public void DiesBetweenHoverAndClick_SaysSo_OutlineGone()
        {
            _stage.Press(Mend);
            HoverEntry(Member);
            Draw(Soon);
            Assert.That(_highlight.Shown, Is.EqualTo(Member), "precondition");
            Sim.RequestDamage(Member, 100000);
            Sim.Tick();
            Assert.That(Entry(Member).Drawn.IsDead, Is.False, "precondition: drawn alive");

            ClickEntry(Member);
            Draw(Soon);

            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(_stage.Reason, Is.EqualTo(OnlyMembers));
            Assert.That(_stage.Aiming.IsOn, Is.True);
            Assert.That(_highlight.Shown, Is.EqualTo(Entity.Null));
        }

        /// <summary>In the very frame the cursor comes onto the entry or the slot is pressed over it, and until it leaves.</summary>
        [Test]
        public void HoverEntry_MemberOutlined_UntilTheCursorLeaves([Values] bool isAimedFirst, [Values] bool isOnTheScreen, [Values] bool isOneself)
        {
            var member = isOneself ? _stage.Hero : Member;
            LookAway(isOnTheScreen);
            if (isAimedFirst)
            {
                _stage.Press(Mend);
            }

            HoverEntry(member);
            Draw(Soon);
            if (!isAimedFirst)
            {
                Assert.That(_highlight.Shown, Is.EqualTo(Entity.Null), "nothing is aimed");
                _stage.Press(Mend);
                Draw(Soon);
            }

            Assert.That(_highlight.Shown, Is.EqualTo(member));
            Assert.That(IsOutlined(member), Is.True);
            Assert.That(Names(), Is.Empty, "it stands and is known");

            LeaveEntry(member);
            Draw(Soon);
            Assert.That(_highlight.Shown, Is.EqualTo(Entity.Null));
            Assert.That(IsOutlined(member), Is.False);
        }

        /// <summary>A body off the screen has no name there: its entry says it.</summary>
        [Test]
        public void HoverDeadMembersEntry_BodyOutlined_NamedOnTheScreenOnly([Values(RaiseSlot, ScrollSlot)] int slot, [Values] bool isOnTheScreen)
        {
            _stage.Fall((Member, new float2(2.5f, 5.5f)));
            LookAway(isOnTheScreen);
            _stage.Press(slot);

            HoverEntry(Member);
            Draw(Soon);

            Assert.That(_highlight.Shown, Is.EqualTo(Member));
            Assert.That(_stage.FallenView(Member).Layers.GetComponentsInChildren<SpriteRenderer>(true).Length, Is.GreaterThan(_stage.FallenView(Member).Renderers.Length), "outlined");
            string[] names = isOnTheScreen ? new[] { Sim.EntityManager.GetComponentData<CharacterName>(Member).Value.ToString() } : Array.Empty<string>();
            Assert.That(Names().Select(name => name.text), Is.EqualTo(names));
        }

        /// <summary>
        /// Somebody else stands in the field where the cursor is: one outline, the entry's, also in a frame where the cursor over the
        /// UI was sampled before the entry heard of it.
        /// </summary>
        [Test]
        public void HoverEntry_FigureUnderThePanel_OnlyTheEntrysMember([Values] bool isOverUiSampled)
        {
            _stage.Move(Other, _stage.Center + new float2(0f, 2f));
            _stage.Press(Mend);
            _stage.Orders.Hover(_stage.BodyOnScreen(Other));
            Draw(Soon);
            Assert.That(_highlight.Shown, Is.EqualTo(Other), "precondition: under the cursor");

            _stage.Bar.OverUi.IsOver = isOverUiSampled;
            _stage.Orders.Hover(_stage.BodyOnScreen(Other));
            HoverEntry(Member);
            Draw(Soon);

            Assert.That(_highlight.Shown, Is.EqualTo(Member));
            Assert.That((IsOutlined(Member), IsOutlined(Other)), Is.EqualTo((true, false)));
        }

        /// <summary>The members change places under the resting cursor, though the two entries look the same.</summary>
        [Test]
        public void EntryRedrawnForAnother_ThatOneOutlinedAndUsedOn()
        {
            foreach (var member in new[] { Member, Other })
            {
                Sim.EntityManager.SetComponentData(member, new CharacterName { Value = "Twin" });
            }

            Draw();
            _stage.Press(Mend);
            var entry = Entry(Member);
            HoverEntry(Member);
            Draw(Soon);
            Assert.That(_highlight.Shown, Is.EqualTo(Member), "precondition");

            var members = Sim.EntityManager.GetBuffer<GroupMemberEntry>(Group);
            (members[1], members[2]) = (members[2], members[1]);
            // The panel is drawn after the outline, which hears of it in the next frame.
            Draw(Soon);
            Draw(Soon);

            Assert.That(entry.Drawn.Character, Is.EqualTo(Other), "precondition: the same entry");
            Assert.That(_highlight.Shown, Is.EqualTo(Other));
            _stage.Bar.Click(entry);
            Draw(Soon);
            AssertUsed(Mend, Other);
        }

        /// <summary>A hidden entry hears no more of the pointer: its member isn't hovered any more, though it could be healed.</summary>
        [Test]
        public void EntryHiddenUnderTheCursor_NobodyOutlined()
        {
            _stage.Press(Mend);
            var entry = Entry(Other);
            HoverEntry(Other);
            Draw(Soon);
            Assert.That(_highlight.Shown, Is.EqualTo(Other), "precondition");

            Sim.EntityManager.GetBuffer<GroupMemberEntry>(Group).RemoveAt(2);
            Draw(Soon);
            Draw(Soon);

            Assert.That(entry.gameObject.activeSelf, Is.False, "precondition: hidden");
            Assert.That(_highlight.Shown, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void EntryHovered_NoAllocation([Values(Mend, RaiseSlot)] int slot)
        {
            if (slot == RaiseSlot)
            {
                _stage.Fall((Member, new float2(4.3f, 5.5f)));
            }

            _stage.Press(slot);
            HoverEntry(Member);
            Draw();
            Draw();
            Assert.That(_highlight.Shown, Is.EqualTo(Member), "precondition");

            Assert.That(() => _highlight.Sync(), Is.Not.AllocatingGCMemory());
        }

        private Entity Arrange(Refused refused)
        {
            var near = new float2(4.3f, 5.5f);
            switch (refused)
            {
                case Refused.StrangerBeside:
                    return AddStranger("arena");

                case Refused.StrangerElsewhere:
                    return AddStranger("cellar");

                case Refused.StrangerInTheHub:
                    return AddStranger(null);

                case Refused.Dead:
                    _stage.Fall((Member, near));
                    return Member;

                case Refused.Living:
                    _stage.Fall((Other, near));
                    return Member;

                case Refused.DeadStranger:
                    var stranger = AddStranger("arena");
                    _stage.Fall((Other, near), (stranger, new float2(7.5f, 3.5f)));
                    return stranger;

                case Refused.GettingUp:
                    _stage.Fall((Other, near), (Member, new float2(2.5f, 5.5f)));
                    Sim.Queue(new ReviveRequest { Character = Member, Percent = 30 });
                    Sim.Tick();
                    return Member;

                default:
                    throw new ArgumentOutOfRangeException(nameof(refused), refused, null);
            }
        }

        /// <summary>A character in a group of its own, in a location or, for none, in the hub.</summary>
        private Entity AddStranger(string? location)
        {
            var stranger = Sim.Hire("stranger", "warrior");
            var group = Sim.CreateGroup(stranger);
            if (location != null)
            {
                Sim.SendGroup(group, location);
            }

            Assert.That(Sim.EntityManager.Exists(group), Is.True, "precondition: the group");
            Assert.That(Sim.EntityManager.GetComponentData<Group>(group).Location != Entity.Null, Is.EqualTo(location != null), "precondition: where it is");
            return stranger;
        }

        private void Aim(int slot)
        {
            if (slot != Nothing)
            {
                _stage.Press(slot);
                Assert.That(_stage.Aiming.IsOn, Is.True, "precondition");
            }
        }

        /// <summary>For false the camera goes far off, so nobody of the arena is on the screen.</summary>
        private void LookAway(bool isOnTheScreen)
        {
            if (!isOnTheScreen)
            {
                _stage.Rig.Scene.Camera.transform.position += new Vector3(1000f, 1000f, 0f);
            }

            Draw();
        }

        /// <summary>A frame in the loops' order: the outline is drawn before the panel.</summary>
        private void Draw(float seconds = 1f)
        {
            _stage.Draw(seconds);
            _highlight.Sync();
            _panel.Refresh(_stage.Now);
        }

        private MemberEntryView Entry(Entity character)
        {
            return _view.Groups.SelectMany(group => group.Members).Single(member => member.gameObject.activeInHierarchy && member.Drawn.Character == character);
        }

        private void ClickEntry(Entity character)
        {
            _stage.Bar.Click(Entry(character));
        }

        private void HoverEntry(Entity character)
        {
            _stage.Bar.Hover(Entry(character));
        }

        private void LeaveEntry(Entity character)
        {
            ExecuteEvents.Execute(Entry(character).gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
        }

        /// <summary>One use of the slot, on this unit, and no other order; the aiming is over, nothing is said, and the hero is still selected.</summary>
        private void AssertUsed(int slot, Entity unit)
        {
            Assert.That(_stage.Bar.Orders.Sent.Select(sent => (sent.Kind, sent.Slot, sent.Aim.Kind, sent.Aim.Unit)), Is.EqualTo(new[] { (SentCommandKind.UseSlot, slot, AimKind.Unit, unit) }));
            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(_stage.Hero));
        }

        private bool IsOutlined(Entity unit)
        {
            Assert.That(_stage.Bar.Units.TryGetView(unit, out var view), Is.True, "it is drawn");
            return view!.Layers.GetComponentsInChildren<SpriteRenderer>(true).Length > view.Renderers.Length;
        }

        private TextMeshPro[] Names()
        {
            return _stage.Rig.Scene.ViewRoot.GetComponentsInChildren<TextMeshPro>();
        }
    }
}
