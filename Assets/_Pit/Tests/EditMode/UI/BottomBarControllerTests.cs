using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Unity.Entities;
using UnityEditor;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory.
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    public sealed class BottomBarControllerTests
    {
        private BottomBarStage _stage = null!;

        [SetUp]
        public void CreateStage()
        {
            // Whirlwind tied to swords and axes, as shipped; the heroes hold none. It and Second wind cost mana.
            var content = new StunContent().Add(new TestContent().CreateWithBoundWhirlwind());
            content.Skills.Find(skill => skill.Key == "whirlwind").ManaCost = 8;
            content.Skills.Find(skill => skill.Key == "second_wind").ManaCost = 20;
            _stage = new BottomBarStage(heroes: 2, content: content);
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage?.Dispose();
        }

        [Test]
        public void Lock_ClosedAtTheStart_NothingMoves_ClicksKeysAndLoopsWork()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 1, skillKey: "battle_cry");
            _stage.SetSlot(_stage.Hero, 2, skillKey: "whirlwind");
            _stage.Refresh();
            Assert.That(_stage.Controller.IsLocked, Is.True);

            _stage.BeginDrag(_stage.View.Slots[1]);
            _stage.Hover(_stage.View.PageUp);
            Assert.That(_stage.Controller.Page, Is.Zero, "no drag, so no page turn");
            _stage.DropOn(_stage.View.Slots[1], _stage.View.Slots[2]);
            _stage.BeginDrag(_stage.View.Slots[1]);
            _stage.DropOn(_stage.View.Slots[1], _stage.View.Slots[5]);
            _stage.BeginDrag(_stage.View.Slots[1]);
            _stage.EndDrag(_stage.View.Slots[1], null);
            Assert.That(_stage.Bar.Sent, Is.Empty);
            Assert.That(_stage.Bar.Swaps, Is.Empty);

            _stage.Click(_stage.View.Slots[1]);
            _stage.Controller.UseSlot(1);
            _stage.Click(_stage.View.Slots[1], PointerEventData.InputButton.Right);
            AssertUsed((1, "battle_cry", null), (1, "battle_cry", null));
            AssertChanged((1, "battle_cry", true));
        }

        [Test]
        public void Lock_IsOneForAllCharacters_AndNeedsNone()
        {
            _stage.Refresh();
            _stage.Unlock();
            _stage.Selection.TrySelect(_stage.Heroes[1]);
            _stage.Refresh();
            Assert.That(_stage.Controller.IsLocked, Is.False);

            _stage.Sim.Recall(_stage.Sim.EntityManager.GetComponentData<GroupMember>(_stage.Hero).Group);
            _stage.Refresh();
            Assert.That(_stage.Snapshot.IsEmpty, Is.True, "precondition: nothing selected");
            _stage.Click(_stage.View.Lock.Padlock.Control);
            Assert.That(_stage.Controller.IsLocked, Is.True);
        }

        [Test]
        public void Lock_ClosedDuringDrag_CancelsIt()
        {
            _stage.SetSlot(_stage.Hero, 1, skillKey: "battle_cry");
            _stage.Refresh();
            _stage.Unlock();
            _stage.BeginDrag(_stage.View.Slots[1]);
            Assert.That(_stage.Parts.IsDragIconShown, Is.True, "precondition: dragged");

            _stage.Click(_stage.View.Lock.Padlock.Control);
            Assert.That(_stage.Parts.IsDragIconShown, Is.False);
            _stage.DropOn(_stage.View.Slots[1], _stage.View.Slots[5]);

            Assert.That(_stage.Bar.Sent, Is.Empty);
        }

        [Test]
        public void DropOnAFilledSlot_SwapsThem_OnAnotherPageToo()
        {
            _stage.SetSlot(_stage.Hero, 1, skillKey: "battle_cry", isLooped: true);
            _stage.SetSlot(_stage.Hero, 2, itemKey: "rage_potion");
            _stage.SetSlot(_stage.Hero, 14, skillKey: "whirlwind");
            _stage.Refresh();
            _stage.Unlock();

            _stage.BeginDrag(_stage.View.Slots[1]);
            _stage.DropOn(_stage.View.Slots[1], _stage.View.Slots[2]);
            _stage.BeginDrag(_stage.View.Slots[1]);
            _stage.Hover(_stage.View.PageUp);
            _stage.Refresh();
            _stage.DropOn(_stage.View.Slots[1], _stage.View.Slots[4]);

            Assert.That(_stage.Bar.Sent, Is.Empty);
            var cry = new SkillBarSlot { SkillId = new ContentId("battle_cry"), IsLooped = true };
            Assert.That(_stage.Bar.Swaps, Is.EqualTo(new[]
            {
                new SentSwap(_stage.Hero, 1, cry, 2, new SkillBarSlot { ItemId = new ContentId("rage_potion") }),
                new SentSwap(_stage.Hero, 1, cry, 14, new SkillBarSlot { SkillId = new ContentId("whirlwind") }),
            }));
        }

        /// <summary>What was dragged is named, not what is in the slot by now: the simulation refuses the swap.</summary>
        [Test]
        public void DropOnAFilledSlot_DraggedChangedMeanwhile_NamesWhatWasSeen()
        {
            _stage.SetSlot(_stage.Hero, 1, skillKey: "battle_cry");
            _stage.SetSlot(_stage.Hero, 2, itemKey: "rage_potion");
            _stage.Refresh();
            _stage.Unlock();
            _stage.BeginDrag(_stage.View.Slots[1]);
            _stage.SetSlot(_stage.Hero, 1, skillKey: "whirlwind");
            _stage.Refresh();

            _stage.DropOn(_stage.View.Slots[1], _stage.View.Slots[2]);

            Assert.That(_stage.Bar.Swaps.Single().FromSeen.SkillId, Is.EqualTo(new ContentId("battle_cry")));
        }

        [Test]
        public void CoolingSlot_SendsNothing_SaysTheSecondsLeft()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry");
            _stage.SetSlot(_stage.Hero, 1, itemKey: "rage_potion");
            _stage.Sim.Give(_stage.Hero, "rage_potion", 1);
            SetReady("battle_cry", 25);
            SetReady("drink_rage", 5);
            _stage.Refresh();

            _stage.Click(_stage.View.Slots[0]);
            AssertCooldown($"{_stage.Assets.SkillName(new ContentId("battle_cry"))}: 3 s");
            _stage.Click(_stage.View.Slots[1]);
            AssertCooldown($"{_stage.Assets.ItemName(new ContentId("rage_potion"))}: 1 s");

            Assert.That(_stage.Orders.Sent, Is.Empty);
        }

        /// <summary>Waiting wouldn't help: the simulation refuses it with "None left.".</summary>
        [Test]
        public void CoolingItem_NoneLeft_AsksAnyway_SaysNoSeconds()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, itemKey: "rage_potion");
            SetReady("drink_rage", 100);
            _stage.Refresh();

            _stage.Click(_stage.View.Slots[0]);

            AssertUsed((0, null, "rage_potion"));
            Assert.That(_stage.View.CooldownLine.activeSelf, Is.False);
        }

        /// <summary>Waiting wouldn't help either: the simulation refuses it with "Requirements not met.".</summary>
        [Test]
        public void CoolingSkill_RequirementsNotMet_AsksAnyway_SaysNoSeconds()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: "whirlwind");
            SetReady("whirlwind", 100);
            _stage.Refresh();
            Assert.That(_stage.Snapshot.Slots[0].CanBeUsed, Is.False, "precondition: no sword or axe");
            Assert.That(_stage.Snapshot.Slots[0].SecondsLeft, Is.GreaterThan(0), "precondition: cooling");

            _stage.Click(_stage.View.Slots[0]);

            AssertUsed((0, "whirlwind", null));
            Assert.That(_stage.View.CooldownLine.activeSelf, Is.False);
        }

        /// <summary>The seconds aren't what holds it back first: the simulation refuses it with "Stunned.".</summary>
        [Test]
        public void CoolingSkill_Stunned_AsksAnyway_SaysNoSeconds()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry");
            _stage.Sim.LandEffect(_stage.Hero, StunContent.Stunned);
            SetReady("battle_cry", 100);
            _stage.Refresh();

            _stage.Click(_stage.View.Slots[0]);

            AssertUsed((0, "battle_cry", null));
            Assert.That(_stage.View.CooldownLine.activeSelf, Is.False);
        }

        /// <summary>Ready but without the mana: the simulation refuses it with "Not enough mana.".</summary>
        [Test]
        public void Slot_NoMana_ClickSendsUse()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: "second_wind");
            _stage.Sim.SetMana(_stage.Hero, 19);
            _stage.Refresh();
            Assert.That(_stage.Snapshot.Slots[0].CanBeUsed, Is.False, "precondition: dimmed");

            _stage.Click(_stage.View.Slots[0]);

            AssertUsed((0, "second_wind", null));
            Assert.That(_stage.View.CooldownLine.activeSelf, Is.False);
        }

        /// <summary>Mana comes back while it cools down, so the seconds are the answer, not the simulation's "Not ready yet.".</summary>
        [Test]
        public void Slot_NoManaCoolingDown_ClickSaysSeconds()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: "second_wind");
            _stage.Sim.SetMana(_stage.Hero, 19);
            SetReady("second_wind", 25);
            _stage.Refresh();
            Assert.That(_stage.Snapshot.Slots[0].CanBeUsed, Is.False, "precondition: dimmed");

            _stage.Click(_stage.View.Slots[0]);

            AssertCooldown($"{_stage.Assets.SkillName(new ContentId("second_wind"))}: 3 s");
            Assert.That(_stage.Orders.Sent, Is.Empty);
        }

        /// <summary>The cooldown line names the skill as its tooltip does: by the name a working upgrade gives it.</summary>
        [Test]
        public void CoolingSlot_UpgradedSkill_SaysItsNewName()
        {
            _stage.Dispose();
            _stage = null!;
            _stage = new BottomBarStage(content: new ArcherContent().Create());
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: ArcherContent.PowerShot);
            _stage.Sim.Equip(_stage.Hero, BowContent.ShortBow, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            _stage.Sim.SetKnownLevel(_stage.Hero, ArcherContent.BurstingShot, 1);
            SetReady(ArcherContent.PowerShot, 25);
            _stage.Refresh();

            _stage.Click(_stage.View.Slots[0]);

            AssertCooldown("Bursting power shot: 3 s");
        }

        /// <summary>Mana missing too changes nothing: waiting doesn't bring the weapon, so the simulation is asked.</summary>
        [Test]
        public void Slot_RequirementUnmetCoolingDown_ClickSendsUse()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: "whirlwind");
            _stage.Sim.SetMana(_stage.Hero, 0);
            SetReady("whirlwind", 100);
            _stage.Refresh();

            _stage.Click(_stage.View.Slots[0]);

            AssertUsed((0, "whirlwind", null));
            Assert.That(_stage.View.CooldownLine.activeSelf, Is.False);
        }

        [Test]
        public void CooldownMessage_ShowsForItsTime_ANewClickStartsItAgain()
        {
            float time = _stage.Ui.Config.CooldownMessageSeconds;
            Assert.That(time, Is.GreaterThan(0f));
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry");
            SetReady("battle_cry", 100);
            _stage.Refresh(now: 10f);
            _stage.Click(_stage.View.Slots[0]);
            _stage.Refresh(now: 10f + time * 0.9f);
            Assert.That(_stage.View.CooldownLine.activeSelf, Is.True);

            _stage.Click(_stage.View.Slots[0]);
            _stage.Refresh(now: 10f + time * 1.8f);
            Assert.That(_stage.View.CooldownLine.activeSelf, Is.True);
            _stage.Refresh(now: 10f + time * 2f);
            Assert.That(_stage.View.CooldownLine.activeSelf, Is.False);
        }

        [Test]
        public void CooldownMessage_GoesWithItsCharacter()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry");
            SetReady("battle_cry", 100);
            _stage.Refresh();
            _stage.Click(_stage.View.Slots[0]);
            Assert.That(_stage.View.CooldownLine.activeSelf, Is.True, "precondition");

            _stage.Selection.TrySelect(_stage.Heroes[1]);
            _stage.Refresh();

            Assert.That(_stage.View.CooldownLine.activeSelf, Is.False);
        }

        [Test]
        public void CoolingSlot_Autobattle_SaysNothing()
        {
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry");
            SetReady("battle_cry", 100);
            _stage.Refresh();

            _stage.Click(_stage.View.Slots[0]);

            Assert.That(_stage.View.CooldownLine.activeSelf, Is.False);
            Assert.That(_stage.Orders.Sent, Is.Empty);
        }

        [Test]
        public void LeftClick_Manual_SendsUseSlotWithSeenContent()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 3, skillKey: "battle_cry");
            _stage.SetSlot(_stage.Hero, 4, itemKey: "rage_potion");
            _stage.Refresh();

            _stage.Click(_stage.View.Slots[3]);
            _stage.Click(_stage.View.Slots[4]);

            AssertUsed((3, "battle_cry", null), (4, null, "rage_potion"));
        }

        [Test]
        public void LeftClick_Autobattle_SendsNothing()
        {
            _stage.SetSlot(_stage.Hero, 3, skillKey: "battle_cry");
            _stage.Refresh();

            _stage.Click(_stage.View.Slots[3]);

            Assert.That(_stage.Orders.Sent, Is.Empty);
        }

        [Test]
        public void PageUp_NextPage_PageDown_Previous()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 13, skillKey: "battle_cry");
            _stage.Refresh();
            Assert.That(_stage.View.Slots[3].Icon.enabled, Is.False, "precondition: page 1 has nothing there");
            Assert.That(_stage.View.PageDown.interactable, Is.False, "no page before the first");

            TurnUp();
            Assert.That(_stage.View.PageNumber.text, Is.EqualTo("2"));
            Assert.That(_stage.View.Slots[3].Icon.enabled, Is.True);
            _stage.Click(_stage.View.Slots[3]);
            AssertUsed((13, "battle_cry", null));

            TurnUp();
            Assert.That(_stage.Controller.Page, Is.EqualTo(2));
            Assert.That(_stage.View.PageUp.interactable, Is.False, "no page after the last");
            TurnUp();
            Assert.That(_stage.Controller.Page, Is.EqualTo(2));

            _stage.Click(_stage.View.PageDown);
            _stage.Refresh();
            Assert.That(_stage.Controller.Page, Is.EqualTo(1));
        }

        [Test]
        public void DragOverPageArrow_SwitchesPage_DropLandsOnThatPage()
        {
            _stage.SetSlot(_stage.Hero, 1, skillKey: "battle_cry", isLooped: true);
            _stage.Refresh();
            _stage.Unlock();
            _stage.Hover(_stage.View.PageUp);
            Assert.That(_stage.Controller.Page, Is.EqualTo(0), "hovering without a drag turns nothing");

            _stage.BeginDrag(_stage.View.Slots[1]);
            _stage.Hover(_stage.View.PageUp);
            _stage.Refresh();
            Assert.That(_stage.Controller.Page, Is.EqualTo(1));
            _stage.DropOn(_stage.View.Slots[1], _stage.View.Slots[2]);

            AssertChanged((12, "battle_cry", true));
        }

        [Test]
        public void DragOverPageDown_GoesAPageBack()
        {
            _stage.SetSlot(_stage.Hero, 11, skillKey: "battle_cry");
            _stage.Refresh();
            _stage.Unlock();
            TurnUp();
            Assert.That(_stage.Controller.Page, Is.EqualTo(1), "precondition");

            _stage.BeginDrag(_stage.View.Slots[1]);
            _stage.Hover(_stage.View.PageDown);
            _stage.Refresh();
            Assert.That(_stage.Controller.Page, Is.EqualTo(0));
            _stage.DropOn(_stage.View.Slots[1], _stage.View.Slots[2]);

            AssertChanged((2, "battle_cry", false));
        }

        [Test]
        public void DropOnAnEmptySlot_MovesIt_OnItsOwn_Nothing()
        {
            _stage.SetSlot(_stage.Hero, 1, itemKey: "rage_potion");
            _stage.Refresh();
            _stage.Unlock();

            _stage.BeginDrag(_stage.View.Slots[1]);
            Assert.That(_stage.Parts.IsDragIconShown, Is.True, "the icon follows the pointer");
            _stage.DropOn(_stage.View.Slots[1], _stage.View.Slots[1]);
            Assert.That(_stage.Bar.Sent, Is.Empty);
            Assert.That(_stage.Parts.IsDragIconShown, Is.False);

            _stage.BeginDrag(_stage.View.Slots[1]);
            _stage.DropOn(_stage.View.Slots[1], _stage.View.Slots[6]);
            Assert.That(_stage.Bar.Sent, Has.Count.EqualTo(1));
            Assert.That(_stage.Bar.Sent[0].Slot, Is.EqualTo(6));
            Assert.That(_stage.Bar.Sent[0].ItemId, Is.EqualTo(new ContentId("rage_potion")));
        }

        [Test]
        public void Page_IsPerCharacter_NotShared()
        {
            _stage.Refresh();
            TurnUp();
            Assert.That(_stage.Controller.Page, Is.EqualTo(1), "precondition");

            _stage.Selection.TrySelect(_stage.Heroes[1]);
            _stage.Refresh();
            Assert.That(_stage.Snapshot.Character, Is.EqualTo(_stage.Heroes[1]), "precondition");
            Assert.That(_stage.Controller.Page, Is.EqualTo(0));

            _stage.Selection.TrySelect(_stage.Heroes[0]);
            _stage.Refresh();
            Assert.That(_stage.Controller.Page, Is.EqualTo(1));
            Assert.That(_stage.View.PageNumber.text, Is.EqualTo("2"));
        }

        [Test]
        public void Hotkey_UsesVisiblePageSlot()
        {
            TakeControl();
            foreach (int slot in new[] { 0, 9, 10, 19 })
            {
                _stage.SetSlot(_stage.Hero, slot, skillKey: "battle_cry");
            }

            _stage.Refresh();
            _stage.Controller.UseSlot(0);
            _stage.Controller.UseSlot(9);
            TurnUp();
            _stage.Controller.UseSlot(0);
            _stage.Controller.UseSlot(9);

            AssertUsed((0, "battle_cry", null), (9, "battle_cry", null), (10, "battle_cry", null), (19, "battle_cry", null));
        }

        /// <summary>The keys the controller reads, in order; that a press reaches it is played in UiSmokeTests.</summary>
        [Test]
        public void SlotKeys_AreTheDigitRow()
        {
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Pit/Scripts/Presentation/Input/PitControls.inputactions");
            for (int i = 1; i <= 10; i++)
            {
                var action = actions.FindActionMap("Ui").FindAction($"Slot{i}", throwIfNotFound: true);
                Assert.That(action.bindings.Select(binding => binding.path), Is.EqualTo(new[] { $"<Keyboard>/{i % 10}" }));
            }
        }

        [Test]
        public void Hotkey_Autobattle_SendsNothing()
        {
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry");
            _stage.Refresh();

            _stage.Controller.UseSlot(0);

            Assert.That(_stage.Orders.Sent, Is.Empty);
        }

        [Test]
        public void Hotkey_EmptySlot_SendsNothing()
        {
            TakeControl();
            _stage.Refresh();

            _stage.Controller.UseSlot(5);

            Assert.That(_stage.Orders.Sent, Is.Empty);
        }

        [Test]
        public void LeftClick_EmptySlot_SendsNothing()
        {
            TakeControl();
            _stage.Refresh();

            _stage.Click(_stage.View.Slots[5]);

            Assert.That(_stage.Orders.Sent, Is.Empty);
        }

        [Test]
        public void Hotkey_PastSlotsPerPage_SendsNothing()
        {
            using var stage = new BottomBarStage(slotsPerPage: 8);
            stage.Sim.SetControlMode(stage.Hero, ControlMode.Manual);
            for (int i = 0; i < BottomBarStage.SlotCount; i++)
            {
                stage.SetSlot(stage.Hero, i, itemKey: "rage_potion");
            }

            stage.Refresh();
            stage.Controller.UseSlot(8);
            stage.Controller.UseSlot(9);
            Assert.That(stage.Orders.Sent, Is.Empty);

            // 30 slots by 8: the last page has 6, its other 2 places are inert.
            for (int i = 0; i < 4; i++)
            {
                stage.Click(stage.View.PageUp);
                stage.Refresh();
            }

            Assert.That(stage.Controller.Page, Is.EqualTo(3), "four pages");
            Assert.That(stage.View.Slots[6].Control.interactable, Is.False);
            stage.Controller.UseSlot(6);
            Assert.That(stage.Orders.Sent, Is.Empty);
            stage.Controller.UseSlot(5);
            Assert.That(stage.Orders.Sent.Single().Slot, Is.EqualTo(29));
        }

        [Test]
        public void Hotkey_NothingSelected_SendsNothing()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry");
            _stage.Refresh();
            _stage.Sim.Recall(_stage.Sim.EntityManager.GetComponentData<GroupMember>(_stage.Hero).Group);
            _stage.Refresh();
            Assert.That(_stage.Snapshot.IsEmpty, Is.True, "precondition");

            _stage.Controller.UseSlot(0);

            Assert.That(_stage.Orders.Sent, Is.Empty);
        }

        /// <summary>No use, no aiming and no seconds of a cooldown, whatever the slot holds; its loop can still be changed.</summary>
        [Test]
        public void DeadOneSelected_SlotsUseNothing()
        {
            var dead = _stage.Heroes[1];
            _stage.Sim.SetControlMode(dead, ControlMode.Manual);
            _stage.SetSlot(dead, 0, skillKey: "battle_cry");
            _stage.SetSlot(dead, 1, itemKey: "rage_potion");
            _stage.Sim.RequestDamage(dead, 100000);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(_stage.Selection.TrySelect(dead), Is.True, "precondition");
            _stage.Refresh();
            Assert.That(_stage.Snapshot.Character, Is.EqualTo(dead), "precondition: the bar is its");

            _stage.Click(_stage.View.Slots[0]);
            _stage.Click(_stage.View.Slots[1]);
            new SkillCooldownEditor(_stage.Sim.EntityManager.GetBuffer<SkillCooldown>(dead)).SetReadyTick(new ContentId("battle_cry"), _stage.Sim.CurrentTick + 100);
            _stage.Refresh();
            _stage.Click(_stage.View.Slots[0]);

            Assert.That(_stage.Orders.Sent, Is.Empty);
            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That((_stage.View.CooldownLine.activeSelf, _stage.View.Rejection.activeSelf), Is.EqualTo((false, false)));

            _stage.Click(_stage.View.Slots[0], PointerEventData.InputButton.Right);
            Assert.That(_stage.Bar.Sent.Select(sent => (sent.Character, sent.Slot, sent.IsLooped)), Is.EqualTo(new[] { (dead, 0, true) }));
        }

        /// <summary>The character is gone under the pointer: no order is sent, the simulation refuses the skill bar changes, nothing throws.</summary>
        [Test]
        public void CharacterGoneUnderTheBar_EveryActionIsRefused()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry");
            _stage.Refresh();
            _stage.Unlock();
            _stage.BeginDrag(_stage.View.Slots[0]);
            var group = _stage.Sim.EntityManager.GetComponentData<GroupMember>(_stage.Hero).Group;
            _stage.Sim.EntityManager.GetBuffer<GroupMemberEntry>(group).RemoveAt(0);
            _stage.Sim.EntityManager.DestroyEntity(_stage.Hero);

            _stage.Click(_stage.View.Slots[0]);
            _stage.Click(_stage.View.Switch);
            _stage.DropOn(_stage.View.Slots[0], _stage.View.Slots[3]);
            Assert.That(_stage.Parts.IsDragIconShown, Is.False, "the drag is over");
            _stage.BeginDrag(_stage.View.Slots[0]);
            _stage.EndDrag(_stage.View.Slots[0], null);
            _stage.Click(_stage.View.Slots[0], PointerEventData.InputButton.Right);

            Assert.That(_stage.Orders.Sent, Is.Empty);
            AssertChanged((3, "battle_cry", false), (0, null, false), (0, "battle_cry", true));
            _stage.Sim.SetSkillBarSlot(_stage.Hero, 3, "battle_cry", null, isLooped: false);
            _stage.Refresh();
            Assert.That(_stage.Rejections.Reasons, Is.EqualTo(new[] { "Only a character has a skill bar." }));
            Assert.That(_stage.Snapshot.Character, Is.EqualTo(_stage.Heroes[1]));
        }

        /// <summary>A whole frame of the bar: the reading, a cooldown drawn anew each frame, the lights, the buttons and a reason on show.</summary>
        [Test]
        public void Refresh_NoAllocationSteadyState()
        {
            TakeControl();
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry", isLooped: true);
            _stage.SetSlot(_stage.Hero, 1, itemKey: "rage_potion");
            _stage.Sim.SetSkillBarSlot(_stage.Hero, 99, "battle_cry", null, isLooped: false);
            _stage.Refresh(now: 10f);
            uint now = _stage.Sim.CurrentTick;
            new SkillCooldownEditor(_stage.Sim.EntityManager.GetBuffer<SkillCooldown>(_stage.Hero)).SetReadyTick(new ContentId("battle_cry"), now + 200);
            using var clocks = _stage.Sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<SimClock>());
            var clock = clocks.GetSingletonEntity();
            _stage.Refresh(now: 10f);
            RefreshFrames(clock, now);
            uint version = _stage.Reader.Snapshot.Version;

            Assert.That(() => RefreshFrames(clock, now), Is.Not.AllocatingGCMemory());

            Assert.That(_stage.Reader.Snapshot.Version, Is.GreaterThan(version + 40), "the cooldown kept changing");
            Assert.That(_stage.View.Rejection.activeSelf, Is.True);
        }

        [Test]
        public void RightClick_TogglesLoop()
        {
            _stage.SetSlot(_stage.Hero, 2, skillKey: "battle_cry");
            _stage.SetSlot(_stage.Hero, 3, skillKey: "whirlwind", isLooped: true);
            _stage.Refresh();

            _stage.Click(_stage.View.Slots[2], PointerEventData.InputButton.Right);
            _stage.Click(_stage.View.Slots[3], PointerEventData.InputButton.Right);
            _stage.Click(_stage.View.Slots[4], PointerEventData.InputButton.Right);

            AssertChanged((2, "battle_cry", true), (3, "whirlwind", false));
            Assert.That(_stage.Orders.Sent, Is.Empty);
        }

        /// <summary>A toggle is switched, not used: on manual control and on autobattle, where no other slot takes a click.</summary>
        [Test]
        public void Click_ToggleOff_SwitchesOn([Values] ControlMode mode)
        {
            using var stage = new ToggleBar().Create();
            stage.Sim.SetControlMode(stage.Hero, mode);
            stage.Refresh();

            stage.Click(stage.View.Slots[0]);

            Assert.That(stage.Bar.Switched, Is.EqualTo(new[] { (stage.Hero, IdOf(ToggleContent.Berserker), true) }));
            Assert.That(stage.Orders.Sent, Is.Empty, "no use of the slot");
        }

        /// <summary>A sleeping toggle is switched on, so a click switches it off, as one that works.</summary>
        [Test]
        public void Click_ToggleAsleep_SwitchesOff([Values] bool isAsleep)
        {
            using var stage = new ToggleBar().Create();
            stage.Sim.SetMana(stage.Hero, isAsleep ? 0 : 50);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, true);
            stage.Refresh();
            Assert.That(stage.Snapshot.Slots[0].Toggle, Is.EqualTo(isAsleep ? ToggleState.Asleep : ToggleState.On), "precondition");

            stage.Click(stage.View.Slots[0]);

            Assert.That(stage.Bar.Switched, Is.EqualTo(new[] { (stage.Hero, IdOf(ToggleContent.Berserker), false) }));
        }

        [Test]
        public void Key_Toggle_OnAutobattle_Switches()
        {
            using var stage = new ToggleBar().Create();
            using var input = new EditModeInput();
            stage.Controls.Start();
            stage.Refresh();
            Assert.That(stage.Snapshot.Mode, Is.EqualTo(ControlMode.Auto), "precondition");

            input.Press(Key.Digit1);
            stage.Refresh();
            input.Release();

            Assert.That(stage.Bar.Switched, Is.EqualTo(new[] { (stage.Hero, IdOf(ToggleContent.Berserker), true) }));
        }

        [Test]
        public void Click_Toggle_InHub_Switches()
        {
            using var stage = new ToggleBar().Create();
            stage.Sim.Recall(stage.Sim.EntityManager.GetComponentData<GroupMember>(stage.Hero).Group);
            stage.Select();
            Assert.That(stage.Selection.TrySelect(stage.Hero), Is.True, "precondition");
            stage.Refresh();

            stage.Click(stage.View.Slots[0]);

            Assert.That(stage.Bar.Switched, Is.EqualTo(new[] { (stage.Hero, IdOf(ToggleContent.Berserker), true) }));
        }

        [Test]
        public void RightClick_Toggle_SaysCantLoop()
        {
            using var stage = new ToggleBar().Create();
            stage.Refresh(now: 10f);

            stage.Click(stage.View.Slots[0], PointerEventData.InputButton.Right);

            Assert.That(stage.Bar.Sent, Is.Empty);
            Assert.That(stage.Bar.Switched, Is.Empty);
            Assert.That(stage.View.Rejection.activeSelf, Is.True);
            Assert.That(stage.View.RejectionText.text, Is.EqualTo("A toggle can't be looped."));
            stage.Refresh(now: 10f + stage.Ui.Config.RejectionSeconds + 0.1f);
            Assert.That(stage.View.Rejection.activeSelf, Is.False);
        }

        /// <summary>
        /// Two clicks before a tick ran are one switch, not one on and one off; another toggle is not held with it. The next
        /// tick frees the slot, also after a refusal, which changes nothing the slot shows.
        /// </summary>
        [Test]
        public void DoubleClick_Toggle_SentOnce()
        {
            using var stage = new ToggleBar().Create();
            stage.Refresh();

            stage.Click(stage.View.Slots[0]);
            stage.Click(stage.View.Slots[0]);
            stage.Refresh();
            stage.Click(stage.View.Slots[0]);
            Assert.That(stage.Bar.Switched, Is.EqualTo(new[] { (stage.Hero, IdOf(ToggleContent.Berserker), true) }));
            stage.Click(stage.View.Slots[1]);
            Assert.That(stage.Bar.Switched, Has.Count.EqualTo(2), "the other stance");

            stage.Sim.Tick();
            stage.Refresh();
            stage.Click(stage.View.Slots[0]);

            Assert.That(stage.Bar.Switched, Has.Count.EqualTo(3), "still off: asked again");
        }

        [Test]
        public void DragOffBar_ClearsSlot()
        {
            _stage.SetSlot(_stage.Hero, 2, skillKey: "battle_cry");
            _stage.Refresh();
            _stage.Unlock();

            _stage.BeginDrag(_stage.View.Slots[2]);
            _stage.EndDrag(_stage.View.Slots[2], _stage.View.gameObject);
            Assert.That(_stage.Bar.Sent, Is.Empty, "let go over the bar's frame");

            _stage.BeginDrag(_stage.View.Slots[2]);
            _stage.EndDrag(_stage.View.Slots[2], null);

            AssertChanged((2, null, false));
            Assert.That(_stage.Bar.Sent[0].ItemId.IsNone, Is.True);
        }

        [Test]
        public void DragOffBar_SlotChangedMeanwhile_SendsNothing()
        {
            _stage.SetSlot(_stage.Hero, 2, skillKey: "battle_cry");
            _stage.Refresh();
            _stage.Unlock();
            _stage.BeginDrag(_stage.View.Slots[2]);
            _stage.SetSlot(_stage.Hero, 2, itemKey: "rage_potion");
            _stage.Refresh();

            _stage.EndDrag(_stage.View.Slots[2], null);

            Assert.That(_stage.Bar.Sent, Is.Empty);
        }

        [Test]
        public void ItemPayloadOnBarSlot_ConsumableSetsSlot_EquipmentRefused()
        {
            _stage.Refresh();
            _stage.Unlock();

            DragItem("iron_sword", _stage.Hero);
            Assert.That(_stage.View.Slots[3].Lit.enabled, Is.False);
            Drop(3);
            Assert.That(_stage.Bar.Sent, Is.Empty);

            DragItem("rage_potion", _stage.Hero);
            Assert.That(_stage.View.Slots.Select(slot => slot.Lit.enabled), Has.All.True);
            Drop(3);
            Assert.That(_stage.View.Slots.Select(slot => slot.Lit.enabled), Has.All.False);
            Assert.That(_stage.Bar.Sent.Select(sent => (sent.Character, sent.Slot, sent.ItemId, sent.IsLooped)), Is.EqualTo(new[] { (_stage.Hero, 3, new ContentId("rage_potion"), false) }));
        }

        /// <summary>An active skill goes into a filled slot too, in place of what was there.</summary>
        [Test]
        public void SkillPayloadOnBarSlot_ActiveSetsSlot_PassiveRefused()
        {
            _stage.SetSlot(_stage.Hero, 2, skillKey: "whirlwind");
            _stage.Refresh();
            _stage.Unlock();
            string passive = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().First(skill => skill.IsPassive).name;

            DragSkill(passive, _stage.Hero);
            Drop(2);
            Assert.That(_stage.Bar.Sent, Is.Empty);

            DragSkill("battle_cry", _stage.Hero);
            Drop(2);
            AssertChanged((2, "battle_cry", false));
        }

        [Test]
        public void ItemOrSkillPayloadFromOtherCharacter_OnBar_SendsNothing()
        {
            _stage.Refresh();
            _stage.Unlock();

            DragItem("rage_potion", _stage.Heroes[1]);
            Assert.That(_stage.View.Slots[0].Lit.enabled, Is.False);
            Drop(0);
            DragSkill("battle_cry", _stage.Heroes[1]);
            Drop(0);

            Assert.That(_stage.Bar.Sent, Is.Empty);
        }

        [Test]
        public void PayloadOnLockedBar_NotLit_SendsNothing_ShowsLockedLine()
        {
            _stage.Refresh(now: 10f);
            DragItem("iron_sword", _stage.Hero);
            Drop(0);
            Assert.That(_stage.View.Rejection.activeSelf, Is.False, "an open lock would not help");

            DragItem("rage_potion", _stage.Hero);
            Assert.That(_stage.View.Slots[0].Lit.enabled, Is.False);
            Drop(0);

            Assert.That(_stage.Bar.Sent, Is.Empty);
            Assert.That(_stage.View.Rejection.activeSelf, Is.True);
            Assert.That(_stage.View.RejectionText.text, Is.EqualTo("The skill bar is locked."));
            _stage.Refresh(now: 10f + _stage.Ui.Config.RejectionSeconds + 0.1f);
            Assert.That(_stage.View.Rejection.activeSelf, Is.False);
        }

        [Test]
        public void SameItemElsewhereOnBar_MovesKeepingLoop()
        {
            _stage.SetSlot(_stage.Hero, 12, itemKey: "rage_potion", isLooped: true);
            _stage.Refresh();
            _stage.Unlock();

            DragItem("rage_potion", _stage.Hero);
            Drop(1);
            Assert.That(_stage.Bar.Sent.Select(sent => (sent.Slot, sent.ItemId, sent.IsLooped)), Is.EqualTo(new[] { (1, new ContentId("rage_potion"), true) }));

            TurnUp();
            DragItem("rage_potion", _stage.Hero);
            Drop(2);
            Assert.That(_stage.Bar.Sent, Has.Count.EqualTo(1), "it is in that slot already");
        }

        [Test]
        public void ItemDragOverPageArrow_TurnsPage()
        {
            _stage.Refresh();
            DragItem("rage_potion", _stage.Hero);
            _stage.Hover(_stage.View.PageUp);
            Assert.That(_stage.Controller.Page, Is.Zero, "locked");
            _stage.Parts.Drag.TryCancel();
            _stage.Unlock();

            DragItem("iron_sword", _stage.Hero);
            _stage.Hover(_stage.View.PageUp);
            Assert.That(_stage.Controller.Page, Is.Zero, "nothing the bar takes");
            DragItem("rage_potion", _stage.Hero);
            _stage.Hover(_stage.View.PageUp);
            Assert.That(_stage.Controller.Page, Is.EqualTo(1));
            Drop(0);
            Assert.That(_stage.Bar.Sent[0].Slot, Is.EqualTo(10));
        }

        [Test]
        public void SelectionChangesDuringDrag_DragIsOff()
        {
            _stage.SetSlot(_stage.Hero, 2, skillKey: "battle_cry");
            _stage.Refresh();
            _stage.Unlock();
            _stage.BeginDrag(_stage.View.Slots[2]);
            _stage.Selection.TrySelect(_stage.Heroes[1]);
            _stage.Refresh();
            Assert.That(_stage.Parts.IsDragIconShown, Is.False);

            _stage.DropOn(_stage.View.Slots[2], _stage.View.Slots[5]);

            Assert.That(_stage.Bar.Sent, Is.Empty);
        }

        [Test]
        public void Switch_TogglesAuto()
        {
            AssertSwitchToggles(PointerEventData.InputButton.Left);
        }

        [Test]
        public void Switch_RightClick_TogglesAuto()
        {
            AssertSwitchToggles(PointerEventData.InputButton.Right);
        }

        private void AssertSwitchToggles(PointerEventData.InputButton button)
        {
            _stage.Refresh();
            _stage.Click(_stage.View.Switch, button);
            TakeControl();
            _stage.Refresh();
            _stage.Click(_stage.View.Switch, button);

            Assert.That(_stage.Orders.Sent.Select(sent => (sent.Kind, sent.Character, sent.Mode)), Is.EqualTo(new[]
            {
                (SentCommandKind.ControlMode, _stage.Hero, ControlMode.Manual),
                (SentCommandKind.ControlMode, _stage.Hero, ControlMode.Auto),
            }));
        }

        /// <summary>Drags an item out of a character's bag, as its window will.</summary>
        private void DragItem(string item, Entity character)
        {
            _stage.Parts.Drag.Start(new TestDragSource(), _stage.View.gameObject, new DragPayload(character, _stage.Sim.InventoryOf(character), 0, new ContentId(item), Entity.Null), item);
        }

        /// <summary>Drags a skill of a character, as its window will.</summary>
        private void DragSkill(string skill, Entity character)
        {
            _stage.Parts.Drag.Start(new TestDragSource(), _stage.View.gameObject, new DragPayload(character, new ContentId(skill)), skill);
        }

        /// <summary>Lets the drag go over a slot.</summary>
        private void Drop(int place)
        {
            var slot = _stage.View.Slots[place].gameObject;
            ExecuteEvents.Execute(slot, new PointerEventData(null), ExecuteEvents.dropHandler);
            _stage.Parts.Drag.Release(slot);
        }

        /// <summary>100 frames, a tick each, within the time a reason shows.</summary>
        private void RefreshFrames(Entity clock, uint tick)
        {
            for (uint i = 0; i < 100; i++)
            {
                _stage.Sim.EntityManager.SetComponentData(clock, new SimClock { Tick = tick + i });
                _stage.Controller.Refresh(10f + i * 0.02f);
            }
        }

        /// <summary>The hero's skill is ready again so many ticks from now.</summary>
        private void SetReady(string skillKey, int ticks)
        {
            new SkillCooldownEditor(_stage.Sim.EntityManager.GetBuffer<SkillCooldown>(_stage.Hero)).SetReadyTick(new ContentId(skillKey), _stage.Sim.CurrentTick + (uint)ticks);
        }

        private void AssertCooldown(string message)
        {
            Assert.That(_stage.View.CooldownLine.activeSelf, Is.True);
            Assert.That(_stage.View.CooldownText.text, Is.EqualTo(message));
        }

        private void TakeControl()
        {
            _stage.Sim.SetControlMode(_stage.Hero, ControlMode.Manual);
        }

        private void TurnUp()
        {
            _stage.Click(_stage.View.PageUp);
            _stage.Refresh();
        }

        private void AssertUsed(params (int Slot, string? Skill, string? Item)[] expected)
        {
            Assert.That(_stage.Orders.Sent.Select(sent => sent.Kind), Has.All.EqualTo(SentCommandKind.UseSlot));
            Assert.That(
                _stage.Orders.Sent.Select(sent => (sent.Character, sent.Slot, sent.SkillId, sent.ItemId)),
                Is.EqualTo(expected.Select(use => (_stage.Hero, use.Slot, IdOf(use.Skill), IdOf(use.Item)))));
        }

        private void AssertChanged(params (int Slot, string? Skill, bool IsLooped)[] expected)
        {
            Assert.That(
                _stage.Bar.Sent.Select(sent => (sent.Character, sent.Slot, sent.SkillId, sent.IsLooped)),
                Is.EqualTo(expected.Select(change => (_stage.Hero, change.Slot, IdOf(change.Skill), change.IsLooped))));
        }

        private ContentId IdOf(string? key)
        {
            return key != null ? new ContentId(key) : default;
        }
    }
}
