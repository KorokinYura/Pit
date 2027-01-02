using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.Content;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    public sealed class BottomBarViewTests
    {
        private const float ScreenWidth = 1366f;

        private BottomBarStage _stage = null!;

        [SetUp]
        public void CreateStage()
        {
            _stage = new BottomBarStage();
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        [Test]
        public void View_MakesSlotsPerPage_AllWired()
        {
            int perPage = _stage.Ui.Config.SlotsPerPage;
            _stage.Sim.SetControlMode(_stage.Hero, ControlMode.Manual);
            for (int i = 0; i < BottomBarStage.SlotCount; i++)
            {
                _stage.SetSlot(_stage.Hero, i, itemKey: "rage_potion");
            }

            Assert.That(_stage.View.Slots, Has.Count.EqualTo(perPage));
            Assert.That(_stage.View.Slots, Is.Unique);
            for (int page = 0; page < 3; page++)
            {
                _stage.Refresh();
                for (int i = 0; i < perPage; i++)
                {
                    _stage.Orders.Sent.Clear();
                    _stage.Click(_stage.View.Slots[i]);
                    Assert.That(_stage.Orders.Sent.Select(sent => sent.Slot), Is.EqualTo(new[] { page * perPage + i }));
                    Assert.That(_stage.View.Slots[i].Icon.sprite, Is.Not.Null);
                }

                _stage.Click(_stage.View.PageUp);
            }
        }

        [Test]
        public void Draw_ManaBar_ShareAndText()
        {
            _stage.Refresh();
            var view = _stage.View;
            Assert.That(view.ManaFill.isActiveAndEnabled, Is.True);
            Assert.That((view.ManaText.text, view.ManaFill.fillAmount), Is.EqualTo(("100 / 100", 1f)));

            _stage.Sim.EntityManager.SetComponentData(_stage.Hero, new Mana { Current = 40 });
            _stage.Refresh();

            Assert.That((view.ManaText.text, view.ManaFill.fillAmount), Is.EqualTo(("40 / 100", 0.4f)));
            Assert.That(view.ManaText.color, Is.EqualTo(view.HealthText.color), "as the health's");
        }

        [Test]
        public void NoCharacter_ManaBarEmpty()
        {
            _stage.Refresh();
            Assert.That(_stage.View.ManaText.text, Is.Not.Empty, "precondition: drawn");
            _stage.Sim.Recall(_stage.Sim.EntityManager.GetComponentData<GroupMember>(_stage.Hero).Group);
            _stage.Refresh();

            Assert.That(_stage.Snapshot.IsEmpty, Is.True, "precondition");
            Assert.That(_stage.View.ManaText.text, Is.Empty);
            Assert.That(_stage.View.ManaFill.fillAmount, Is.Zero);
            Assert.That(_stage.View.ManaFill.isActiveAndEnabled, Is.True, "the empty track stays, as the health bar's");
        }

        [Test]
        public void SlotsPerPage_DividesSkillBarSlotCount()
        {
            var config = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);
            using var subscene = new SimulationSubscene();
            int slots = subscene.Find<SimConfigAuthoring>().SkillBarSlotCount;

            Assert.That(slots, Is.EqualTo(30));
            Assert.That(config.SlotsPerPage, Is.EqualTo(10));
            Assert.That(slots % config.SlotsPerPage, Is.Zero, "whole pages");
        }

        [Test]
        public void BottomBar_FitsAt1366([Values(1, 2)] int scale)
        {
            var bar = (RectTransform)_stage.View.transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_stage.View.Slots[0].transform.parent);
            float half = ScreenWidth / scale / 2f;
            var corners = new Vector3[4];

            Assert.That(bar.anchorMin, Is.EqualTo(new Vector2(0.5f, 0f)), "centered at the bottom");
            Assert.That(bar.anchorMax, Is.EqualTo(new Vector2(0.5f, 0f)));
            Assert.That(bar.anchoredPosition, Is.EqualTo(Vector2.zero));
            foreach (var graphic in bar.GetComponentsInChildren<Graphic>())
            {
                graphic.rectTransform.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    float x = Mathf.Abs(bar.InverseTransformPoint(corner).x);
                    Assert.That(x, Is.LessThanOrEqualTo(half), graphic.name);
                    Assert.That(x, Is.LessThanOrEqualTo(bar.rect.width / 2f + 0.01f), $"{graphic.name} is inside the bar's own rect");
                }
            }
        }

        [Test]
        public void UnchangedSnapshot_WritesNothing()
        {
            _stage.Sim.SetControlMode(_stage.Hero, ControlMode.Manual);
            _stage.Sim.Give(_stage.Hero, "rage_potion", 5);
            _stage.SetSlot(_stage.Hero, 0, itemKey: "rage_potion");
            _stage.SetSlot(_stage.Hero, 1, itemKey: "rage_potion");
            _stage.Refresh();
            var view = _stage.View;
            Assert.That(view.Slots[0].Count.text, Is.EqualTo("5"), "precondition: drawn");
            Assert.That(view.Name.text, Is.EqualTo("hero0"), "precondition: drawn");
            // Marks any write would undo.
            view.Slots[0].Count.text = "mark";
            view.Slots[0].Back.color = Color.magenta;
            view.Slots[1].Back.color = Color.magenta;
            view.Name.text = "mark";
            view.HealthText.text = "mark";
            view.HealthFill.fillAmount = 0.123f;
            view.ManaText.text = "mark";
            view.ManaFill.fillAmount = 0.123f;
            view.LevelText.text = "mark";
            view.ExperienceText.text = "mark";
            view.ExperienceFill.fillAmount = 0.123f;
            view.PageNumber.text = "mark";

            _stage.Refresh();
            Assert.That(view.Slots[1].Back.color, Is.EqualTo(Color.magenta), "the same snapshot");

            _stage.SetSlot(_stage.Hero, 1, skillKey: "battle_cry");
            _stage.Refresh();
            Assert.That(view.Slots[1].Back.color, Is.Not.EqualTo(Color.magenta), "the slot that changed is drawn");
            Assert.That(view.Slots[0].Back.color, Is.EqualTo(Color.magenta), "the rest is not written");
            Assert.That(view.Slots[0].Count.text, Is.EqualTo("mark"));
            Assert.That(view.Name.text, Is.EqualTo("mark"));
            Assert.That(view.HealthText.text, Is.EqualTo("mark"));
            Assert.That(view.HealthFill.fillAmount, Is.EqualTo(0.123f));
            Assert.That(view.ManaText.text, Is.EqualTo("mark"));
            Assert.That(view.ManaFill.fillAmount, Is.EqualTo(0.123f));
            Assert.That(view.LevelText.text, Is.EqualTo("mark"));
            Assert.That(view.ExperienceText.text, Is.EqualTo("mark"));
            Assert.That(view.ExperienceFill.fillAmount, Is.EqualTo(0.123f));
            Assert.That(view.PageNumber.text, Is.EqualTo("mark"));
        }

        [Test]
        public void HealthAndSwitchDrawn_EmptyWithNobodySelected()
        {
            _stage.Sim.RequestDamage(_stage.Hero, 7);
            _stage.Sim.Tick();
            _stage.Refresh();
            var view = _stage.View;
            var snapshot = _stage.Snapshot;

            Assert.That(view.HealthText.text, Is.EqualTo($"{snapshot.Health} / {snapshot.MaxHealth}"));
            Assert.That(view.HealthFill.fillAmount, Is.EqualTo((float)snapshot.Health / snapshot.MaxHealth));
            Assert.That(view.Switch.Control.interactable, Is.True);
            var glyph = view.Switch.transform.Find("Glyph").GetComponent<Image>();
            Assert.That(glyph.sprite.name, Is.EqualTo("icon_auto"));
            _stage.Sim.SetControlMode(_stage.Hero, ControlMode.Manual);
            _stage.Refresh();
            Assert.That(glyph.sprite.name, Is.EqualTo("icon_auto"), "in both modes; only the light tells them apart");
            Assert.That(view.Switch.HasLight, Is.False);
            Assert.That(view.InventoryButton.gameObject.activeSelf, Is.False, "no such window");
            Assert.That((view.WindowPanel.activeSelf, view.WindowPanelShadow.activeSelf), Is.EqualTo((false, false)), "no empty panel");
            view.ShowWindowButtons(true, false, true, false);
            Assert.That((view.WindowPanel.activeSelf, view.WindowPanelShadow.activeSelf), Is.EqualTo((true, true)), "with the first button");

            _stage.Sim.Recall(_stage.Sim.EntityManager.GetComponentData<GroupMember>(_stage.Hero).Group);
            _stage.Refresh();
            Assert.That(view.Name.text, Is.Empty);
            Assert.That(view.HealthText.text, Is.Empty);
            Assert.That(view.HealthFill.fillAmount, Is.Zero);
            Assert.That(view.Switch.Control.interactable, Is.False);
            Assert.That(view.Switch.HasLight, Is.False);
        }

        [Test]
        public void Slot_BackByRarityOrRole_CountAndDim()
        {
            _stage.Sim.SetControlMode(_stage.Hero, ControlMode.Manual);
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry");
            _stage.SetSlot(_stage.Hero, 1, itemKey: "rage_potion");
            _stage.Refresh();
            var config = _stage.Ui.Config;
            var slots = _stage.View.Slots;

            Assert.That(slots[0].Back.color, Is.EqualTo(config.SkillRoleColors.Buff));
            Assert.That(slots[0].Dim.enabled, Is.False);
            Assert.That(slots[0].Count.enabled, Is.False, "a skill has no count");
            Assert.That(slots[0].Cooldown.enabled, Is.False);
            Assert.That(slots[1].Back.color, Is.EqualTo(config.RarityColors[0]));
            Assert.That(slots[1].Dim.enabled, Is.True, "none left");
            Assert.That(slots[1].Count.text, Is.EqualTo("0"));
            Assert.That(slots[2].Back.color, Is.EqualTo(config.EmptySlotColor));
            Assert.That(slots[2].Dim.enabled, Is.False);
        }

        [Test]
        public void LoopLight_CyclesFrames_NoAllocation()
        {
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry", isLooped: true);
            _stage.SetSlot(_stage.Hero, 5, skillKey: "whirlwind", isLooped: true);
            _stage.SetSlot(_stage.Hero, 6, skillKey: "second_wind");
            _stage.Refresh();
            var view = _stage.View;
            float lap = _stage.Ui.Config.LoopLapSeconds;
            int frames = view.LoopFrames.Length;
            Assert.That(frames, Is.EqualTo(view.AutoFrames.Length));

            // One lap and a bit, in the middle of each frame.
            for (int i = 0; i < frames + 2; i++)
            {
                view.Animate((i + 0.5f) * lap / frames);
                Assert.That(view.Slots[0].Light.sprite, Is.SameAs(view.LoopFrames[i % frames]));
                Assert.That(view.Slots[5].Light.sprite, Is.SameAs(view.LoopFrames[i % frames]), "in phase");
                Assert.That(view.Switch.Light.sprite, Is.SameAs(view.AutoFrames[i % frames]));
            }

            Assert.That(view.Slots[0].Light.enabled, Is.True);
            Assert.That(view.Slots[6].Light.enabled, Is.False, "not looped");
            Assert.That(view.Switch.Light.enabled, Is.True, "autobattle");

            Assert.That(() => AnimateLap(lap, frames), Is.Not.AllocatingGCMemory());

            _stage.Sim.SetControlMode(_stage.Hero, ControlMode.Manual);
            _stage.Refresh();
            Assert.That(view.Switch.Light.enabled, Is.False, "manual control");
        }

        /// <summary>
        /// A switched-on toggle glows steadily while the loops' light runs on beside it; a sleeping one has its own, fainter
        /// ring, one that is off none.
        /// </summary>
        [Test]
        public void View_On_ShowsGlow_NoRunningLight()
        {
            using var stage = new ToggleBar().Create();
            stage.SetSlot(stage.Hero, 2, skillKey: "battle_cry", isLooped: true);
            var view = stage.View;
            var glow = view.Slots[0].Light;
            stage.Refresh();
            Assert.That(glow.enabled, Is.False, "off");

            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, true);
            stage.Refresh();
            AssertLights(stage, view.ToggleOn);

            stage.Sim.SetMana(stage.Hero, 0);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, false);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, true);
            stage.Refresh();
            AssertLights(stage, view.ToggleAsleep);

            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, false);
            stage.Refresh();
            Assert.That(glow.enabled, Is.False, "off again");
        }

        /// <summary>The prefab's two rings are the ones the art manifest names, as large as the light they are drawn in.</summary>
        [Test]
        public void ToggleRings_AreTheManifests()
        {
            var rings = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["toggle"]!;
            var view = _stage.View;

            Assert.That(view.ToggleOn.name, Is.EqualTo((string?)rings["on"]));
            Assert.That(view.ToggleAsleep.name, Is.EqualTo((string?)rings["asleep"]));
            Assert.That(new[] { view.ToggleOn.rect.size, view.ToggleAsleep.rect.size }, Has.All.EqualTo(view.Slots[0].Light.rectTransform.rect.size));
        }

        /// <summary>Only while it sleeps; the tooltip on show follows the state.</summary>
        [Test]
        public void Toggle_Asleep_TooltipSaysWhenItWakes()
        {
            const string Asleep = "Asleep: wakes at 30% mana";
            using var stage = new ToggleBar().Create();
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, true);
            stage.Refresh();
            stage.Hover(stage.View.Slots[0]);
            Assert.That(stage.Tooltip.Description.text, Does.Contain("Drains 0.5 mana per second").And.Not.Contain("Asleep"));

            stage.Sim.SetMana(stage.Hero, 0);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, false);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, true);
            stage.Refresh();
            Assert.That(default(DrawnText).Of(stage.Tooltip.Description), Does.Contain($"\nDrains 0.5 mana per second\nAutobattle doesn't switch it\n{Asleep}\n"));

            stage.Sim.SetMana(stage.Hero, 100);
            stage.Sim.Tick();
            stage.Refresh();
            Assert.That(stage.Tooltip.Description.text, Does.Not.Contain("Asleep"), "awake");
        }

        /// <summary>
        /// Without its weapon no mana wakes it: the tooltip leaves that to the requirement's line. With the weapon back but
        /// too little mana it says when it wakes, though it slept all the while.
        /// </summary>
        [Test]
        public void Toggle_AsleepWithoutItsWeapon_TooltipSaysNoMana()
        {
            const string Sword = "rusty_sword";
            const int MainHand = 0;
            using var stage = new ToggleBar().Create();
            stage.Sim.SetKnownLevel(stage.Hero, ToggleContent.BladeFocus, 1);
            stage.SetSlot(stage.Hero, 2, skillKey: ToggleContent.BladeFocus);
            stage.Sim.Equip(stage.Hero, Sword, MainHand);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.BladeFocus, true);
            stage.Refresh();
            stage.Hover(stage.View.Slots[2]);
            Assert.That(stage.Snapshot.Slots[2].Toggle, Is.EqualTo(ToggleState.On), "precondition");

            stage.Sim.MoveItem(stage.Sim.EquipmentOf(stage.Hero), MainHand, stage.Sim.InventoryOf(stage.Hero), 0);
            stage.Refresh();
            Assert.That(stage.Snapshot.Slots[2].Toggle, Is.EqualTo(ToggleState.Asleep), "precondition");
            Assert.That(stage.Tooltip.Description.text, Does.Contain("Weapon: ").And.Not.Contain("Asleep"), "no sword, full mana");

            stage.Sim.SetMana(stage.Hero, 0);
            stage.Sim.MoveItem(stage.Sim.InventoryOf(stage.Hero), 0, stage.Sim.EquipmentOf(stage.Hero), MainHand);
            stage.Refresh();
            Assert.That(stage.Snapshot.Slots[2].Toggle, Is.EqualTo(ToggleState.Asleep), "precondition");
            Assert.That(stage.Tooltip.Description.text, Does.Contain("Asleep: wakes at 30% mana"), "the sword is back, the mana isn't");
        }

        /// <summary>
        /// The cost's line is in the warning color while mana is all the slot lacks, and the tooltip on show follows the mana;
        /// with a requirement unmet too only that one's line is, as no mana would help.
        /// </summary>
        [Test]
        public void Skill_LacksMana_TooltipCostInWarningColor_FollowsTheMana()
        {
            var content = new TestContent().CreateWithBoundWhirlwind();
            content.Skills.Find(skill => skill.Key == "whirlwind").ManaCost = 8;
            content.Skills.Find(skill => skill.Key == "battle_cry").ManaCost = 12;
            using var stage = new BottomBarStage(content: content);
            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry");
            stage.SetSlot(stage.Hero, 1, skillKey: "whirlwind");
            string warning = default(ColorTag).Of(stage.Ui.Config.WarningColor);
            string mana = default(ColorTag).Of(stage.Ui.Config.LineColors.Mana);
            stage.Sim.SetMana(stage.Hero, 12);
            stage.Refresh();
            stage.Hover(stage.View.Slots[0]);
            Assert.That(stage.Tooltip.Description.text, Does.Contain($"\n{mana}Costs 12 mana</color>\n").And.Not.Contain(warning), "exactly the cost");

            stage.Sim.SetMana(stage.Hero, 11);
            stage.Refresh();
            Assert.That(stage.Tooltip.Description.text, Does.Contain($"\n{warning}Costs 12 mana</color>\n"), "the mana went");

            stage.Sim.SetMana(stage.Hero, 12);
            stage.Refresh();
            Assert.That(stage.Tooltip.Description.text, Does.Contain($"\n{mana}Costs 12 mana</color>\n").And.Not.Contain(warning), "the mana came back");

            stage.Sim.SetMana(stage.Hero, 0);
            stage.Refresh();
            stage.Hover(stage.View.Slots[1]);
            Assert.That(stage.Tooltip.Description.text, Does.Contain($"\n{mana}Costs 8 mana</color>\n").And.Contain($"{warning}Weapon: "), "it lacks more than mana");
        }

        [Test]
        public void HotkeyDigit_UsesHotkeyColor_CountUsesDigitColor()
        {
            var config = _stage.Ui.Config;
            Assert.That(_stage.View.Slots.Select(slot => slot.Hotkey.text), Is.EqualTo(new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" }));
            foreach (var slot in _stage.View.Slots)
            {
                Assert.That(slot.Hotkey.color, Is.EqualTo(config.HotkeyColor));
                Assert.That(slot.Count.color, Is.EqualTo(config.DigitColor));
            }

            Assert.That(_stage.View.PageNumber.color, Is.EqualTo(config.DigitColor));
            Assert.That(_stage.View.HealthText.color, Is.EqualTo(config.DigitColor));
            using var wide = new BottomBarStage(slotsPerPage: 12);
            Assert.That(wide.View.Slots[10].Hotkey.text, Is.Empty, "no key past the tenth");
        }

        [Test]
        public void Hover_ShowsTooltipOnTheCanvas_LeavingHidesIt()
        {
            _stage.SetSlot(_stage.Hero, 9, skillKey: "battle_cry");
            _stage.Refresh();
            var tooltip = _stage.Tooltip;

            _stage.Hover(_stage.View.Slots[8]);
            Assert.That(tooltip.gameObject.activeSelf, Is.False, "an empty slot has none");

            _stage.Hover(_stage.View.Slots[9]);
            Assert.That(tooltip.gameObject.activeSelf, Is.True);
            Assert.That(tooltip.Name.text, Is.EqualTo(_stage.Assets.SkillName(new ContentId("battle_cry"))));
            var rect = (RectTransform)tooltip.transform;
            var canvas = ((RectTransform)_stage.Ui.Canvas.transform).rect;
            Assert.That(rect.rect.width, Is.GreaterThan(0f));
            Assert.That(rect.anchoredPosition.x, Is.GreaterThanOrEqualTo(0f));
            Assert.That(rect.anchoredPosition.x + rect.rect.width, Is.LessThanOrEqualTo(canvas.width));
            Assert.That(rect.anchoredPosition.y + rect.rect.height, Is.LessThanOrEqualTo(canvas.height));

            ExecuteEvents.Execute(_stage.View.Slots[9].gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
            Assert.That(tooltip.gameObject.activeSelf, Is.False);
        }

        /// <summary>After a click the pointer is still on the slot, so a refusal's reason comes while the tooltip shows; the other way round too.</summary>
        [Test]
        public void Tooltip_LeavesTheBarAndTheRejectionFree([Values(0, 9)] int place, [Values] bool isRejectionFirst)
        {
            _stage.SetSlot(_stage.Hero, place, skillKey: "battle_cry");
            _stage.Refresh();
            var view = _stage.View;
            if (isRejectionFirst)
            {
                view.ShowRejection("The reason of a refusal, long enough to lie over the first slots and the last");
            }

            _stage.Hover(view.Slots[place]);
            if (!isRejectionFirst)
            {
                AssertApart(_stage.Tooltip, view);
                view.ShowRejection("The reason of a refusal, long enough to lie over the first slots and the last");
            }

            AssertApart(_stage.Tooltip, view);
            AssertApart(_stage.Tooltip, view.Rejection.transform);
            view.HideRejection();
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(Bounds(_stage.Tooltip).yMin, Is.LessThan(Bounds(view).yMax + 10f), "back down to the bar");
        }

        /// <summary>At scale 1 a canvas unit is a pixel: a glyph off it would draw unevenly.</summary>
        [Test]
        public void Texts_LieOnWholePixels()
        {
            var view = _stage.View;
            _stage.SetSlot(_stage.Hero, 0, itemKey: "rage_potion");
            _stage.Refresh();
            var texts = new[] { view.Name, view.HealthText, view.LevelText, view.ExperienceText, view.PageNumber, view.RejectionText, view.CooldownText, view.Slots[0].Count, view.Slots[0].Hotkey, view.Slots[1].Hotkey, _stage.Tooltip.Name, _stage.Tooltip.Description };
            _stage.Hover(view.Slots[0]);
            foreach (string value in new[] { "1", "i", "11", "9 / 10", "98 / 105", "A refusal.", "Another refusal." })
            {
                view.ShowRejection(value);
                view.ShowCooldown(value);
                foreach (var text in texts)
                {
                    text.SetText(value);
                    text.ForceMeshUpdate();
                    foreach (var quad in Quads(text))
                    {
                        var point = view.transform.InverseTransformPoint(text.transform.TransformPoint(quad.Corner));
                        Assert.That(point.x, Is.EqualTo(Mathf.Round(point.x)).Within(0.05f), $"{text.name} '{value}' x");
                        Assert.That(point.y, Is.EqualTo(Mathf.Round(point.y)).Within(0.05f), $"{text.name} '{value}' y");
                    }
                }
            }
        }

        /// <summary>They lie on bright pictures: an icon, the experience's gold.</summary>
        [Test]
        public void SlotDigitsAndXp_AreRingedInTheShadowColor()
        {
            var slot = _stage.View.Slots[0];
            Canvas.ForceUpdateCanvases();
            foreach (var text in new[] { slot.Hotkey, slot.Count, _stage.View.LevelText, _stage.View.ExperienceText })
            {
                text.enabled = true;
                text.SetText("12");
                text.ForceMeshUpdate();
                var quads = Quads(text);
                var face = quads.Where(quad => quad.Color.Equals((Color32)text.color)).Select(quad => quad.Corner).ToList();
                Assert.That(face, Has.Count.EqualTo(2), text.name);
                var ring = quads.Take(quads.Count - face.Count).ToList();
                Assert.That(ring.Select(quad => quad.Color), Has.All.EqualTo(new Color32(9, 7, 20, 255)), "the ring is drawn first, under the face");
                var around = from digit in face
                             from x in new[] { -1, 0, 1 }
                             from y in new[] { -1, 0, 1 }
                             where x != 0 || y != 0
                             select digit + new Vector3(x, y, 0f);
                Assert.That(ring.Select(quad => quad.Corner), Is.EquivalentTo(around), text.name);
            }
        }

        [Test]
        public void LongName_EndsWithAnEllipsis_ClearOfTheValue()
        {
            var view = _stage.View;
            view.HealthText.SetText("99999 / 99999");

            Assert.That(view.Name.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(view.HealthText.preferredWidth, Is.LessThanOrEqualTo(view.HealthText.rectTransform.rect.width));
            Assert.That(Bounds(view.Name).Overlaps(Bounds(view.HealthText)), Is.False);
            view.Name.SetText("A name far too long for the bar");
            view.Name.ForceMeshUpdate();
            Assert.That(view.Name.textInfo.characterInfo.Take(view.Name.textInfo.characterCount).Select(info => info.character), Does.Contain('\u2026'));
        }

        [Test]
        public void DragIcon_IsOverEverything()
        {
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry");
            _stage.Refresh();
            _stage.Unlock();
            new GameObject("Window", typeof(RectTransform)).transform.SetParent(_stage.Ui.Canvas.transform, false);

            _stage.BeginDrag(_stage.View.Slots[0]);

            var icon = _stage.Parts.DragIcon.transform;
            Assert.That(icon.parent, Is.SameAs(_stage.Ui.Canvas.transform));
            Assert.That(icon.GetSiblingIndex(), Is.EqualTo(icon.parent.childCount - 1));
        }

        /// <summary>The input module drops only a pointer that is no longer a click, and clicks one that still is.</summary>
        [Test]
        public void Drag_IsNoClick()
        {
            _stage.Unlock();
            var pointer = new PointerEventData(null) { button = PointerEventData.InputButton.Right, eligibleForClick = true };
            _stage.View.Slots[0].OnBeginDrag(pointer);
            Assert.That(pointer.eligibleForClick, Is.True, "the right button drags nothing");

            pointer.button = PointerEventData.InputButton.Left;
            _stage.View.Slots[0].OnBeginDrag(pointer);
            Assert.That(pointer.eligibleForClick, Is.False);
        }

        /// <summary>The layout is locked: there is no drag, so a press that moves is let go as an ordinary click.</summary>
        [Test]
        public void Locked_PressThatMoves_IsAClick()
        {
            _stage.SetSlot(_stage.Hero, 0, skillKey: "battle_cry");
            _stage.Refresh();

            Assert.That(_stage.BeginDrag(_stage.View.Slots[0]), Is.True);
            Assert.That(_stage.Parts.IsDragIconShown, Is.False);
        }

        /// <summary>At once after a drop, and not when a line over the bar comes or goes later.</summary>
        [Test]
        public void Tooltip_BackAfterADrop()
        {
            _stage.SetSlot(_stage.Hero, 0, itemKey: "rage_potion");
            _stage.SetSlot(_stage.Hero, 1, skillKey: "battle_cry");
            _stage.Refresh();
            _stage.Unlock();
            var (dragged, target) = (_stage.View.Slots[0], _stage.View.Slots[1]);
            _stage.Hover(dragged);
            string potion = _stage.Tooltip.Name.text;
            _stage.BeginDrag(dragged);
            ExecuteEvents.Execute(dragged.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
            _stage.Hover(target);
            _stage.View.ShowRejection("A refusal.");
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, "precondition: something is dragged");

            _stage.DropOn(dragged, target);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True);
            _stage.SetSlot(_stage.Hero, 1);
            _stage.Refresh();
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, "the slot was emptied");
            _stage.SetSlot(_stage.Hero, 1, itemKey: "rage_potion");
            _stage.Refresh();
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True, "and filled");
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(potion));
        }

        [Test]
        public void Lock_LooksAsItIs_TooltipSaysWhatItDoes()
        {
            _stage.Refresh();
            var layoutLock = _stage.View.Lock;
            var padlock = layoutLock.Padlock;
            var tooltip = _stage.Tooltip;
            Assert.That(padlock.Control.image.sprite, Is.SameAs(padlock.Closed));
            Assert.That(padlock.Control.spriteState.highlightedSprite, Is.SameAs(padlock.ClosedHover));
            Assert.That(padlock.Control.spriteState.pressedSprite, Is.SameAs(padlock.ClosedPressed));

            _stage.Hover(layoutLock);
            Assert.That(tooltip.gameObject.activeSelf, Is.True);
            Assert.That(tooltip.Name.text, Is.EqualTo("Skill bar locked"));
            AssertApart(tooltip, _stage.View);

            _stage.Unlock();
            Assert.That(tooltip.Name.text, Is.EqualTo("Skill bar unlocked"), "the tooltip on show follows");
            Assert.That(padlock.Control.image.sprite, Is.SameAs(padlock.Open));
            Assert.That(padlock.Control.spriteState.highlightedSprite, Is.SameAs(padlock.OpenHover));
            Assert.That(padlock.Control.spriteState.pressedSprite, Is.SameAs(padlock.OpenPressed));

            _stage.View.ShowRejection("The reason of a refusal, long enough to lie over the lock as well as over the slots");
            AssertApart(tooltip, _stage.View.Rejection.transform);
            ExecuteEvents.Execute(layoutLock.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
            Assert.That(tooltip.gameObject.activeSelf, Is.False);
        }

        /// <summary>The keys come from the input actions, whatever the keyboard's layout; the tooltip stands over the bar.</summary>
        [Test]
        public void WindowButtons_TooltipNamesKeys_InventoryIAndTab_SkillsK_StatsT()
        {
            NameKeys();
            // The stage has no windows, so its controller hides their buttons.
            _stage.View.ShowWindowButtons(true, true, true, true);
            var buttons = new (Component, string, string)[]
            {
                (_stage.View.InventoryButton, "Inventory (I, Tab)", "Open or close the inventory window."),
                (_stage.View.SkillsButton, "Skills (K)", "Open or close the skills window."),
                (_stage.View.StatsButton, "Stats (T)", "Open or close the stats window."),
            };
            foreach (var (button, title, description) in buttons)
            {
                _stage.Hover(button);
                Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True, title);
                Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(title));
                Assert.That(_stage.Tooltip.Description.text, Is.EqualTo(description));
                AssertApart(_stage.Tooltip, _stage.View);
                ExecuteEvents.Execute(button.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
                Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, title);
            }
        }

        [Test]
        public void AutoSwitch_TooltipNamesSpace()
        {
            NameKeys();

            _stage.Hover(_stage.View.Switch);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Autobattle (Space)"));
            Assert.That(_stage.Tooltip.Description.text, Is.Not.Empty);
            AssertApart(_stage.Tooltip, _stage.View);
        }

        /// <summary>A control no key works shows no key.</summary>
        [Test]
        public void Lock_TooltipWithoutKey()
        {
            NameKeys();

            _stage.Hover(_stage.View.Lock);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(_stage.Tooltip.Name.text, Does.Not.Contain("("));
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Skill bar locked"));
        }

        /// <summary>On the canvases of 1920x1080, drawn at twice the size, and of the smallest screen.</summary>
        [TestCase(960f, 540f)]
        [TestCase(1366f, 768f)]
        public void CooldownMessage_Centered_JustOverTheBar_TakesNoPointer(float width, float height)
        {
            ((RectTransform)_stage.Ui.Canvas.transform).sizeDelta = new Vector2(width, height);
            _stage.Refresh();
            var view = _stage.View;

            view.ShowCooldown("Battle Cry: 12 s");

            Assert.That(view.CooldownLine.activeSelf, Is.True);
            Assert.That(view.CooldownText.text, Is.EqualTo("Battle Cry: 12 s"));
            var line = Bounds(view.CooldownLine.transform);
            Assert.That(line.center.x, Is.EqualTo(Bounds(_stage.Ui.Canvas).center.x).Within(0.51f), "centered at whole units");
            Assert.That(line.yMin - Bounds(view).yMax, Is.InRange(0f, 10f), "just over the bar");
            Assert.That(line.width, Is.GreaterThan(view.CooldownText.preferredWidth));
            Assert.That(view.CooldownLine.GetComponentsInChildren<Graphic>(true), Has.All.Matches<Graphic>(graphic => !graphic.raycastTarget));

            view.HideCooldown();
            Assert.That(view.CooldownLine.activeSelf, Is.False);
        }

        /// <summary>Whichever came first: the refusal is the one nearest the bar.</summary>
        [Test]
        public void CooldownMessage_OverTheRefusal_DownWhenItGoes([Values] bool isRejectionFirst)
        {
            _stage.Refresh();
            var view = _stage.View;
            view.ShowCooldown("Battle Cry: 12 s");
            float alone = Bounds(view.CooldownLine.transform).yMin;
            view.HideCooldown();

            if (isRejectionFirst)
            {
                view.ShowRejection("A refusal.");
                view.ShowCooldown("Battle Cry: 12 s");
            }
            else
            {
                view.ShowCooldown("Battle Cry: 12 s");
                view.ShowRejection("A refusal.");
            }

            var refusal = Bounds(view.Rejection.transform);
            Assert.That(refusal.yMin - Bounds(view).yMax, Is.InRange(0f, 10f), "the refusal just over the bar");
            Assert.That(Bounds(view.CooldownLine.transform).yMin - refusal.yMax, Is.InRange(0f, 10f), "the cooldown just over it");

            view.HideRejection();
            Assert.That(Bounds(view.CooldownLine.transform).yMin, Is.EqualTo(alone).Within(0.01f));
        }

        /// <summary>Placing the lines over the bar makes no garbage. Through HideCooldown: the texts of a line newly shown are strings of their own.</summary>
        [Test]
        public void PlaceLines_NoAllocation()
        {
            var view = _stage.View;
            view.ShowRejection("A refusal.");
            view.HideCooldown();

            Assert.That(() => view.HideCooldown(), Is.Not.AllocatingGCMemory());

            Assert.That(view.Rejection.activeSelf, Is.True);
        }

        /// <summary>A click on a slot that cools down leaves the pointer on it, so the message comes while the tooltip shows.</summary>
        [Test]
        public void Tooltip_LeavesTheCooldownMessageFree([Values] bool hasRejection)
        {
            _stage.SetSlot(_stage.Hero, 5, skillKey: "battle_cry");
            _stage.Refresh();
            var view = _stage.View;
            _stage.Hover(view.Slots[5]);
            if (hasRejection)
            {
                view.ShowRejection("A refusal.");
            }

            view.ShowCooldown("Battle Cry: 12 s");

            AssertApart(_stage.Tooltip, view.CooldownLine.transform);
            AssertApart(_stage.Tooltip, view);
            view.HideCooldown();
            view.HideRejection();
            Assert.That(Bounds(_stage.Tooltip).yMin, Is.LessThan(Bounds(view).yMax + 10f), "back down to the bar");
        }

        [Test]
        public void BottomBar_ShowsXpAndLevel()
        {
            _stage.SetXp(_stage.Hero, 45);
            _stage.Refresh();
            var view = _stage.View;
            long needed = XpToNext(1);

            Assert.That(view.LevelText.text, Is.EqualTo("Level 1"));
            Assert.That(view.ExperienceText.text, Is.EqualTo($"45/{needed}"));
            Assert.That(view.ExperienceFill.fillAmount, Is.EqualTo(45f / needed).Within(1e-4f));
            Assert.That(view.ExperienceFill.sprite.name, Is.EqualTo("bar_xp"));
            Assert.That(view.LevelText.color, Is.EqualTo(_stage.Ui.Config.DigitColor));
            Assert.That(view.ExperienceText.color, Is.EqualTo(_stage.Ui.Config.DigitColor));
            Assert.That(Bounds(view.LevelText).Overlaps(Bounds(view.ExperienceText)), Is.False);
            view.ExperienceText.SetText("999999999/999999999");
            Assert.That(view.ExperienceText.preferredWidth, Is.LessThanOrEqualTo(view.ExperienceText.rectTransform.rect.width));
        }

        [Test]
        public void BottomBar_Xp_FollowsALevelUp()
        {
            _stage.Refresh();
            _stage.SetXp(_stage.Hero, XpToNext(1) + 7);
            _stage.Sim.Tick();
            _stage.Refresh();

            Assert.That(_stage.View.LevelText.text, Is.EqualTo("Level 2"));
            Assert.That(_stage.View.ExperienceText.text, Is.EqualTo($"7/{XpToNext(2)}"));
            Assert.That(_stage.View.ExperienceFill.fillAmount, Is.EqualTo(7f / XpToNext(2)).Within(1e-4f));
        }

        [Test]
        public void BottomBar_Xp_EmptyWithNobodySelected()
        {
            _stage.SetXp(_stage.Hero, 45);
            _stage.Refresh();
            _stage.Sim.Recall(_stage.Sim.EntityManager.GetComponentData<GroupMember>(_stage.Hero).Group);
            _stage.Refresh();

            Assert.That(_stage.Snapshot.IsEmpty, Is.True, "precondition");
            Assert.That(_stage.View.LevelText.text, Is.Empty);
            Assert.That(_stage.View.ExperienceText.text, Is.Empty);
            Assert.That(_stage.View.ExperienceFill.fillAmount, Is.Zero);
        }

        /// <summary>The layout the art manifest's bar block says.</summary>
        [Test]
        public void VitalsXpSlotsAndLock_LieWhereTheManifestSays()
        {
            var bar = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["bar"]!;
            var vitals = bar["vitals"]!;
            var health = (RectTransform)_stage.View.HealthFill.transform.parent;

            AssertPlace(health, vitals["hp"]!["x"]!, vitals["y"]!, vitals["hp"]!["w"]!, vitals["h"]!);
            var mana = (RectTransform)_stage.View.ManaFill.transform.parent;
            AssertPlace(mana, vitals["mana"]!["x"]!, vitals["y"]!, vitals["mana"]!["w"]!, vitals["h"]!);
            var place = bar["layoutLock"]!;
            var experience = (RectTransform)_stage.View.ExperienceFill.transform.parent;
            AssertPlace(experience, bar["xp"]!["x"]!, bar["xp"]!["y"]!, bar["xp"]!["w"]!, bar["xp"]!["h"]!);
            var slots = (RectTransform)_stage.View.Slots[0].transform.parent;
            Assert.That(slots.anchoredPosition, Is.EqualTo(new Vector2((float)bar["slots"]!["x"]!, -(float)bar["slots"]!["y"]!)));
            Assert.That(((RectTransform)_stage.View.transform).rect.height, Is.EqualTo((float)bar["center"]!["h"]!));
            AssertPlace(_stage.View.Lock.Rect, place["x"]!, place["y"]!, place["w"]!, place["h"]!);
            float inset = (float)vitals["fillInset"]!;
            Assert.That(_stage.View.ExperienceFill.rectTransform.rect.size, Is.EqualTo(experience.rect.size - new Vector2(2f * inset, 2f * inset)));
            Assert.That(_stage.View.HealthFill.rectTransform.rect.size, Is.EqualTo(health.rect.size - new Vector2(2f * inset, 2f * inset)));
            Assert.That(_stage.View.ManaFill.rectTransform.rect.size, Is.EqualTo(mana.rect.size - new Vector2(2f * inset, 2f * inset)));
        }

        private long XpToNext(int level)
        {
            return _stage.Sim.GetSingleton<LevelingRules>().CalculateXpToNextLevel(level);
        }

        /// <summary>A rect from its parent's top left, as the manifest gives it.</summary>
        private void AssertPlace(RectTransform rect, JToken x, JToken y, JToken width, JToken height)
        {
            Assert.That(rect.anchorMin, Is.EqualTo(new Vector2(0f, 1f)), rect.name);
            Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2((float)x, -(float)y)), rect.name);
            Assert.That(rect.rect.size, Is.EqualTo(new Vector2((float)width, (float)height)), rect.name);
        }

        /// <summary>As the UI's start does, once the input has started.</summary>
        private void NameKeys()
        {
            _stage.Controls.Start();
            _stage.Controller.NameKeys();
            _stage.Refresh();
        }

        private void AssertApart(Component one, Component other)
        {
            Assert.That(Bounds(one).Overlaps(Bounds(other)), Is.False, $"{one.name} {Bounds(one)} and {other.name} {Bounds(other)}");
        }

        private Rect Bounds(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>A text's drawn glyphs, in drawing order: the bottom left corner and the color.</summary>
        private List<(Vector3 Corner, Color32 Color)> Quads(TMP_Text text)
        {
            var vertices = text.mesh.vertices;
            var colors = text.mesh.colors32;
            var quads = new List<(Vector3, Color32)>();
            for (int i = 0; i < vertices.Length; i += 4)
            {
                if (vertices[i] != vertices[i + 2])
                {
                    quads.Add((vertices[i], colors[i]));
                }
            }

            return quads;
        }

        /// <summary>Over a whole lap slot 0 keeps its ring and slot 2 its running light.</summary>
        private void AssertLights(BottomBarStage stage, Sprite ring)
        {
            var view = stage.View;
            float lap = stage.Ui.Config.LoopLapSeconds;
            for (int i = 0; i < view.LoopFrames.Length; i++)
            {
                view.Animate((i + 0.5f) * lap / view.LoopFrames.Length);
                Assert.That(view.Slots[0].Light.enabled, Is.True);
                Assert.That(view.Slots[0].Light.sprite, Is.SameAs(ring), $"frame {i}");
                Assert.That(view.Slots[2].Light.sprite, Is.SameAs(view.LoopFrames[i]));
            }
        }

        private void AnimateLap(float lap, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _stage.View.Animate((i + 0.5f) * lap / frames);
            }
        }
    }
}
