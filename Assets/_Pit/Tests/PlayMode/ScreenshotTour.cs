using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.UI;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Settings;
using Pit.UI.Skills;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// Pictures of the real game for agents to look at: the fight, the village and every window, one stop each, at
    /// 1920×1080 in TestResults/screenshots/. A stop checks that what it shows is open, not how it looks. Run it only with
    /// tools/run-editmode-tests.ps1 -Screenshots: a normal PlayMode run leaves the category out. It names no class,
    /// location or item, so new content changes the pictures and breaks no stop.
    /// </summary>
    [Explicit("Run with tools/run-editmode-tests.ps1 -Screenshots")]
    [Category("Screenshots")]
    public sealed class ScreenshotTour
    {
        private const int Width = 1920;
        private const int Height = 1080;
        private const float FightSeconds = 5f;
        // The follow camera's damping.
        private const float SettleSeconds = 1f;
        private const float WaitSeconds = 30f;

        private readonly GameScenes _game = new GameScenes();
        private SimulatedKeyboard? _keyboard;
        private float _timeScale;
        // Set once the game is in the field; the stop gives it back watched.
        private Entity _group;
        // Null: the camera and the canvas are as the game has them.
        private CameraScreen? _screen;
        // Puts back what a stop wrote into the world for its picture; null when it wrote nothing.
        private Action? _restore;
        // Switches off the toggle a stop switched on, a tick before _restore: the simulation takes the effect with its
        // modifiers, and only while the hero still knows the skill. Null when no stop did.
        private Action? _switchOff;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _keyboard = new SimulatedKeyboard();
        }

        /// <summary>Play mode lasts the whole run, so the next stop gets the game without this one's windows, in the field.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = _timeScale;
            _keyboard?.Dispose();
            _keyboard = null;
            _screen?.Dispose();
            _screen = null;
            if (_switchOff != null)
            {
                _switchOff();
                _switchOff = null;
                yield return _game.NextTick();
            }

            _restore?.Invoke();
            _restore = null;

            if (_group != Entity.Null)
            {
                CloseWindows();
                _game.Container.Resolve<ISimCommandSender>().ObserveGroup(_group);
                _group = Entity.Null;
                yield return _game.NextTick();
            }
        }

        [UnityTest]
        public IEnumerator FieldFight()
        {
            yield return StartInField();
            var hits = _game.Container.Resolve<HitNumbers>();
            yield return WaitUntil(() => hits.ActiveCount > 0, "the fight began");
            yield return Play(FightSeconds);
            Assert.That(_game.HasLivingMember(_group), Is.True, "the group in the field has a living member");
            AssertOpenWindows(0);
            Shoot("01-field-fight");
        }

        [UnityTest]
        public IEnumerator Village()
        {
            yield return StartInVillage();
            AssertOpenWindows(0);
            Shoot("02-village");
        }

        [UnityTest]
        public IEnumerator Inventory()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.I, WindowId.Inventory, Selected(), "03-inventory");
        }

        [UnityTest]
        public IEnumerator Skills()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.K, WindowId.Skills, Selected(), "04-skills");
        }

        /// <summary>
        /// The hero knows an active skill tied to weapon types and a passive one tied to body armor types, and holds and
        /// wears nothing: both are dimmed and grey on the bar and in the skills window, next to lit ones, and the pointer
        /// on the active one shows what it needs in the warning color. The skills are the hero's class's own, picked by
        /// their requirements; the world is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator SkillsUnusable()
        {
            yield return StartInField();
            var hero = Selected();
            var (active, passive) = TeachUnusableSkills(hero);
            yield return OpenByKey(Key.K);
            // The window reads the gear when it opens, the bar only when the roster walks (a tick), so wait for one.
            yield return _game.NextTick();
            yield return Frames(3);
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(WindowId.Skills, hero), Is.True, "the skills window is open");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SkillsView>();
            var bar = Object.FindAnyObjectByType<BottomBarView>();

            var dimmed = SlotOf(view.ActiveGrid, active);
            AssertDimmed(dimmed, true, "the active skill without its weapon");
            Assert.That(view.ActiveGrid.Slots, Has.Some.Matches<SlotView>(slot => slot.Icon.enabled && !slot.Dim.enabled), "a lit skill beside it");
            Assert.That(bar.Slots, Has.Some.Matches<SlotView>(slot => slot.Dim.enabled && IsGrey(slot.Icon) && IsGrey(slot.Back)), "dimmed on the bar too");
            yield return Hover(dimmed);
            Shoot("14-skills-unusable");

            Click(view.Tabs[(int)SkillTab.Passive]);
            yield return Frames(2);
            var passiveSlot = SlotOf(view.PassiveGrid, passive);
            AssertDimmed(passiveSlot, true, "the passive skill without its body armor");
            yield return Hover(passiveSlot);
            Shoot("15-skills-unusable-passive");
        }

        /// <summary>
        /// Skill levels (Plan 06 M3 Task 4): the hero knows its first known skill of three levels or more at level 2; the Learn
        /// tab lists its next level after the skills to learn, with Raise and the pointer on it, and the Active or Passive
        /// tab shows the level in the icon's corner. The world is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator SkillLevels()
        {
            yield return StartInField();
            var hero = Selected();
            var (skill, isPassive) = RaiseFirstLevelledSkill(hero);
            yield return OpenByKey(Key.K);
            yield return _game.NextTick();
            yield return Frames(3);
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(WindowId.Skills, hero), Is.True, "the skills window is open");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SkillsView>();

            Click(view.Tabs[(int)SkillTab.Learn]);
            view.LearnScroll.verticalNormalizedPosition = 0f;
            yield return Frames(2);
            SkillRowView? raise = null;
            foreach (var row in view.Rows)
            {
                raise = raise == null && row.gameObject.activeSelf && row.Drawn.Skill == skill ? row : raise;
            }

            Assert.That(raise, Is.Not.Null, "the skill's next level is listed");
            Assert.That(raise!.Learn.Label.text, Is.EqualTo("Raise"));
            yield return Hover(raise);
            Shoot("18-skills-raise");

            Click(view.Tabs[(int)(isPassive ? SkillTab.Passive : SkillTab.Active)]);
            yield return Frames(2);
            var slot = SlotOf(isPassive ? view.PassiveGrid : view.ActiveGrid, skill);
            Assert.That((slot.Level.enabled, slot.Level.text), Is.EqualTo((true, "2")), "the level in the icon's corner");
            // No pointer on it: its tooltip would lie over the corner.
            Shoot("19-skills-levelled");
        }

        /// <summary>
        /// The item card (Plan 06 M2 Task 6): the hero wears the first two pieces of the content's first set of three or more,
        /// and the card of the second shows the set's block with those pieces and the steps they reach lit; then the hero
        /// holds the content's first enhanceable one-handed weapon at +3, and its card shows its name with +3 and the
        /// enhanced stat with its parts. The world is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator ItemCards()
        {
            yield return StartInField();
            var hero = Selected();
            var (piece, weapon) = DressForCards(hero);
            yield return OpenByKey(Key.I);
            // The window reads the gear when it opens; a tick and frames let it draw.
            yield return _game.NextTick();
            yield return Frames(3);
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(WindowId.Inventory, hero), Is.True, "the inventory is open");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Inventory.InventoryView>();
            var card = _game.Container.Resolve<ItemCard>();

            Click(view.Equipment[piece].Slot);
            yield return Frames(2);
            Assert.That(card.IsOpen, Is.True, "the set piece's card is open");
            card.Box.Description.ForceMeshUpdate();
            Assert.That(card.Box.Description.GetParsedText(), Does.Contain(" (2/").And.Contain(" pieces: "), "the set's block, two pieces worn");
            Shoot("16-item-card-set");

            Click(view.Equipment[weapon].Slot);
            yield return Frames(2);
            Assert.That(card.IsOpen, Is.True, "the weapon's card is open");
            card.Box.Name.ForceMeshUpdate();
            Assert.That(card.Box.Name.GetParsedText(), Does.StartWith("+3 "), "the enhancement before the name");
            Assert.That(card.Box.Type.gameObject.activeSelf, Is.False, "no type at the name's right, the kind line names it");
            card.Box.Description.ForceMeshUpdate();
            Assert.That(card.Box.Description.GetParsedText(), Does.StartWith("One-handed sword"), "the kind line names the weapon's type");
            Shoot("17-item-card-enhanced");
        }

        /// <summary>
        /// A toggle on the bar (Plan 06 M4): the hero knows its class's first toggle skill and it is switched on, as a click
        /// does, with part of the mana gone: its slot has the steady ring beside a loop's running light, and the pointer is on
        /// its effect's icon at the group panel. Then the mana runs out and it sleeps: the fainter ring, without the pointer,
        /// whose hover frame is gold too, and once more with it, for the tooltip that says when it wakes. Last, with no mana, the
        /// pointer on a skill that costs some: its cost is in the warning color. The world is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator BarToggle()
        {
            yield return StartInField();
            var hero = Selected();
            var (skill, effect, place) = TeachToggle(hero);
            var sender = _game.Container.Resolve<ICharacterCommandSender>();
            _switchOff = () => sender.SwitchToggle(hero, skill, false);
            sender.SwitchToggle(hero, skill, true);
            yield return _game.NextTick();
            SetMana(hero, 60);
            yield return _game.NextTick();
            yield return Frames(3);
            var bar = Object.FindAnyObjectByType<BottomBarView>();
            var slot = bar.Slots[place];
            Assert.That((slot.Light.enabled, slot.Light.sprite), Is.EqualTo((true, bar.ToggleOn)), "the ring of a toggle that works");
            Assert.That(bar.Slots, Has.Some.Matches<SlotView>(other => other.HasLight && Array.IndexOf(bar.LoopFrames, other.Light.sprite) >= 0), "a looped slot beside it");
            var picture = _game.Container.Resolve<ContentAssetIndex>().EffectIcon(effect);
            var icon = Array.Find(_game.Container.Resolve<GroupPanelView>().GetComponentsInChildren<EffectIconView>(), shown => shown.Icon.sprite == picture);
            Assert.That(icon, Is.Not.Null, "its effect's icon at the group panel");
            yield return Hover(icon!);
            Shoot("20-bar-toggle-on");
            Leave(icon!);

            SetMana(hero, 0);
            yield return WaitUntil(() => IsAsleep(hero, skill), "the toggle without mana sleeps");
            SetMana(hero, 15);
            yield return _game.NextTick();
            yield return Frames(3);
            Assert.That((slot.Light.enabled, slot.Light.sprite), Is.EqualTo((true, bar.ToggleAsleep)), "the ring of a sleeping toggle");
            Assert.That(slot.Dim.enabled, Is.False, "too little mana doesn't dim a toggle");
            Shoot("21-bar-toggle-asleep");
            yield return Hover(slot);
            Assert.That(_game.Container.Resolve<Tooltip>().Description.GetParsedText(), Does.Contain("Asleep: wakes at "), "it says when it wakes");
            Shoot("22-bar-toggle-asleep-tip");
            Leave(slot);

            SetMana(hero, 0);
            yield return _game.NextTick();
            yield return Frames(3);
            string unmetCost = default(ColorTag).Of(_game.Container.Resolve<UiConfig>().WarningColor) + "Costs ";
            var tooltip = _game.Container.Resolve<Tooltip>();
            SlotView? costly = null;
            for (int i = 0; i < bar.Slots.Count && costly == null; i++)
            {
                // An empty slot shows no tooltip.
                if (!bar.Slots[i].Dim.enabled)
                {
                    continue;
                }

                yield return Hover(bar.Slots[i]);
                if (tooltip.Description.text.Contains(unmetCost))
                {
                    costly = bar.Slots[i];
                }
                else
                {
                    Leave(bar.Slots[i]);
                }
            }

            Assert.That(costly, Is.Not.Null, "a skill on the bar costs mana the hero doesn't have");
            Shoot("23-bar-cost-unmet");
            Leave(costly!);
        }

        [UnityTest]
        public IEnumerator Stats()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.T, WindowId.Stats, Selected(), "05-stats");
        }

        [UnityTest]
        public IEnumerator Groups()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.G, WindowId.Groups, Entity.Null, "06-groups");
        }

        [UnityTest]
        public IEnumerator Quests()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.J, WindowId.Quests, Entity.Null, "07-quests");
        }

        [UnityTest]
        public IEnumerator Stash()
        {
            yield return ShootBuildingWindow(BuildingKind.Storehouse, WindowId.Stash, "08-stash");
        }

        [UnityTest]
        public IEnumerator Shop()
        {
            yield return ShootBuildingWindow(BuildingKind.Shop, WindowId.Shop, "09-shop");
        }

        [UnityTest]
        public IEnumerator Forge()
        {
            yield return ShootBuildingWindow(BuildingKind.Forge, WindowId.Forge, "10-forge");
        }

        [UnityTest]
        public IEnumerator Tavern()
        {
            yield return ShootBuildingWindow(BuildingKind.Tavern, WindowId.Tavern, "11-tavern");
        }

        /// <summary>Esc with no window to close opens the settings; then the tooltips of the two switches that share the healing between them.</summary>
        [UnityTest]
        public IEnumerator Settings()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.Escape, WindowId.Settings, Entity.Null, "12-settings");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SettingsView>();
            var numbers = new List<SettingsLineView>();
            foreach (var line in view.LinesOf(0))
            {
                if (line.Line.Label is "Heal numbers" or "Regeneration numbers")
                {
                    numbers.Add(line);
                }
            }

            Assert.That(numbers, Has.Count.EqualTo(2), "the switches of the heal and the regeneration numbers");
            yield return Hover(numbers[0].Tip);
            Shoot("24-settings-heal-tip");
            Leave(numbers[0].Tip);
            yield return Hover(numbers[1].Tip);
            Shoot("25-settings-regeneration-tip");
        }

        [UnityTest]
        public IEnumerator Debug()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.Backquote, WindowId.Debug, Entity.Null, "13-debug");
        }

        /// <summary>The game at the tour's size: Quick start's group in the field, watched, and no window open.</summary>
        private IEnumerator StartInField()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Screenshots, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            _group = _game.Container.Resolve<WatchedLocation>().Group;
            // A new game opens the tavern by itself.
            CloseWindows();
            ShowOnCamera();
            yield return Play(SettleSeconds);
        }

        /// <summary>The hub view, by the group panel's button, while the group stays in the field.</summary>
        private IEnumerator StartInVillage()
        {
            yield return StartInField();
            var watched = _game.Container.Resolve<WatchedLocation>();
            _game.Container.Resolve<GroupPanelView>().HubButton.onClick.Invoke();
            yield return WaitUntil(() => watched.IsHub, "the hub view is watched");
            yield return Play(SettleSeconds);
        }

        private IEnumerator ShootOpenedByKey(Key key, WindowId id, Entity character, string name)
        {
            yield return OpenByKey(key);
            yield return ShootWindow(id, character, name);
        }

        private IEnumerator OpenByKey(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState());
        }

        private IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        /// <summary>
        /// A setup shortcut, as <see cref="GameScenes.Dress"/>: the hero learns its class's first active skill tied to weapon
        /// types and first passive one tied to body armor types, the active one goes on the bar's first free slot, and its
        /// hands and body are emptied. Written after a frame's world update, before the presentation's walk; the tear-down
        /// puts the hero's skills, bar and gear back.
        /// </summary>
        private (ContentId Active, ContentId Passive) TeachUnusableSkills(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            ref var learnable = ref content.Classes[content.FindClass(entityManager.GetComponentData<Character>(hero).ClassId)].Learnable;
            ContentId active = default, passive = default;
            for (int i = 0; i < learnable.Length; i++)
            {
                ref var skill = ref content.Skills[content.FindSkill(learnable[i].SkillId)];
                if (!skill.IsPassive && skill.Weapons != WeaponType.None && active.IsNone)
                {
                    active = skill.Id;
                }
                else if (skill.IsPassive && skill.Armors != ArmorType.None && passive.IsNone)
                {
                    passive = skill.Id;
                }
            }

            Assert.That(active.IsNone || passive.IsNone, Is.False, "the hero's class has an active skill tied to weapons and a passive one tied to armor");
            var known = entityManager.GetBuffer<KnownSkill>(hero);
            int knownCount = known.Length;
            known.Add(new KnownSkill { SkillId = active });
            known.Add(new KnownSkill { SkillId = passive });

            var bar = entityManager.GetBuffer<SkillBarSlot>(hero);
            var previousBar = bar.ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            int free = Array.FindIndex(previousBar, slot => slot.SkillId.IsNone && slot.ItemId.IsNone);
            Assert.That(free, Is.InRange(0, Object.FindAnyObjectByType<BottomBarView>().Slots.Count - 1), "a free slot on the bar's first page");
            bar[free] = new SkillBarSlot { SkillId = active };

            var equipment = entityManager.GetBuffer<EquipmentSlot>(hero);
            var previousGear = equipment.ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            for (int i = 0; i < equipment.Length; i++)
            {
                var kind = equipment[i].Kind;
                if (kind == EquipmentSlotKind.MainHand || kind == EquipmentSlotKind.OffHand || kind == EquipmentSlotKind.Armor)
                {
                    equipment[i] = new EquipmentSlot { Kind = kind };
                }
            }

            entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            _restore = () =>
            {
                if (!entityManager.Exists(hero))
                {
                    return;
                }

                entityManager.GetBuffer<KnownSkill>(hero).ResizeUninitialized(knownCount);
                entityManager.GetBuffer<SkillBarSlot>(hero).CopyFrom(previousBar);
                entityManager.GetBuffer<EquipmentSlot>(hero).CopyFrom(previousGear);
                entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            };
            return (active, passive);
        }

        /// <summary>
        /// A setup shortcut: the hero learns its class's first toggle skill and has it on the bar's first free slot. Returns
        /// it, its effect and its place on the bar; the tear-down puts the hero's skills, bar and mana back.
        /// </summary>
        private (ContentId Skill, ContentId Effect, int Place) TeachToggle(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            ref var learnable = ref content.Classes[content.FindClass(entityManager.GetComponentData<Character>(hero).ClassId)].Learnable;
            ContentId toggle = default, effect = default;
            for (int i = 0; i < learnable.Length && toggle.IsNone; i++)
            {
                ref var skill = ref content.Skills[content.FindSkill(learnable[i].SkillId)];
                if (skill.IsToggle && skill.Weapons == WeaponType.None && skill.Armors == ArmorType.None)
                {
                    (toggle, effect) = (skill.Id, skill.EffectId);
                }
            }

            Assert.That(toggle.IsNone, Is.False, "the hero's class can learn a toggle that needs no gear");
            var known = entityManager.GetBuffer<KnownSkill>(hero);
            int knownCount = known.Length;
            known.Add(new KnownSkill { SkillId = toggle, Level = 1 });

            var bar = entityManager.GetBuffer<SkillBarSlot>(hero);
            var previousBar = bar.ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            int free = Array.FindIndex(previousBar, slot => slot.SkillId.IsNone && slot.ItemId.IsNone);
            Assert.That(free, Is.InRange(0, Object.FindAnyObjectByType<BottomBarView>().Slots.Count - 1), "a free slot on the bar's first page");
            bar[free] = new SkillBarSlot { SkillId = toggle };

            var previousMana = entityManager.GetComponentData<Mana>(hero);
            _restore = () =>
            {
                if (!entityManager.Exists(hero))
                {
                    return;
                }

                entityManager.GetBuffer<KnownSkill>(hero).ResizeUninitialized(knownCount);
                entityManager.GetBuffer<SkillBarSlot>(hero).CopyFrom(previousBar);
                if (entityManager.HasComponent<Mana>(hero))
                {
                    entityManager.SetComponentData(hero, previousMana);
                }

                Assert.That(entityManager.GetBuffer<ActiveToggle>(hero, true).IsEmpty, Is.True, "the toggle is off for the next stops");
            };
            return (toggle, effect, free);
        }

        /// <summary>A share of the hero's maximum mana, written past the rules.</summary>
        private void SetMana(Entity hero, int percent)
        {
            var entityManager = _game.World.EntityManager;
            int max = entityManager.GetComponentData<FinalStats>(hero).Value.MaxMana;
            entityManager.SetComponentData(hero, new Mana { Current = max * percent / 100 });
        }

        private bool IsAsleep(Entity hero, ContentId skill)
        {
            var toggles = _game.World.EntityManager.GetBuffer<ActiveToggle>(hero, true);
            int entry = new ActiveToggleEditor(toggles).IndexOf(skill);
            return entry >= 0 && toggles[entry].IsAsleep;
        }

        /// <summary>
        /// A setup shortcut: the hero's first known skill of more than one level is set to level 2, as a raise would. Returns
        /// it and whether it is passive; the tear-down puts its level back.
        /// </summary>
        private (ContentId Skill, bool IsPassive) RaiseFirstLevelledSkill(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            var known = entityManager.GetBuffer<KnownSkill>(hero);
            int entry = -1;
            for (int i = 0; i < known.Length && entry < 0; i++)
            {
                int index = content.FindSkill(known[i].SkillId);
                entry = index >= 0 && content.Skills[index].MaxLevel > 2 ? i : entry;
            }

            Assert.That(entry, Is.GreaterThanOrEqualTo(0), "the hero knows a skill of three levels or more");
            var previous = known[entry];
            bool isPassive = content.Skills[content.FindSkill(previous.SkillId)].IsPassive;
            known[entry] = new KnownSkill { SkillId = previous.SkillId, Level = 2 };
            entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            _restore = () =>
            {
                if (!entityManager.Exists(hero))
                {
                    return;
                }

                var skills = entityManager.GetBuffer<KnownSkill>(hero);
                for (int i = 0; i < skills.Length; i++)
                {
                    if (skills[i].SkillId == previous.SkillId)
                    {
                        skills[i] = previous;
                    }
                }

                entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            };
            return (previous.SkillId, isPassive);
        }

        /// <summary>
        /// A setup shortcut, as <see cref="GameScenes.Dress"/>: the hero's set slots are emptied and the first two pieces of
        /// the content's first set of three or more go on, and the main hand gets the first enhanceable one-handed weapon as
        /// an instance at +3 (the off hand emptied). Returns the second piece's and the weapon's equipment slots; the
        /// tear-down puts the gear back and destroys the instance.
        /// </summary>
        private (int Piece, int Weapon) DressForCards(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            int set = -1;
            for (int i = 0; i < content.Sets.Length && set < 0; i++)
            {
                set = content.Sets[i].ItemIds.Length >= 3 ? i : -1;
            }

            Assert.That(set, Is.GreaterThanOrEqualTo(0), "a set of three pieces or more");
            int weapon = -1;
            for (int i = 0; i < content.Items.Length && weapon < 0; i++)
            {
                ref var item = ref content.Items[i];
                weapon = item.Equipment == EquipmentType.OneHandedWeapon && item.MaxEnhancementLevel >= 3 && item.EnhancementModifiers.Length > 0 ? i : -1;
            }

            Assert.That(weapon, Is.GreaterThanOrEqualTo(0), "an enhanceable one-handed weapon");
            var layout = default(EquipmentLayout);
            var fit = default(EquipmentFit);
            var equipment = entityManager.GetBuffer<EquipmentSlot>(hero);
            var previousGear = equipment.ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            ref var pieces = ref content.Sets[set].ItemIds;
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                for (int i = 0; i < pieces.Length; i++)
                {
                    if (fit.Fits(content.Items[content.FindItem(pieces[i])].Equipment, equipment[slot].Kind))
                    {
                        equipment[slot] = new EquipmentSlot { Kind = equipment[slot].Kind };
                    }
                }
            }

            int pieceSlot = -1;
            for (int i = 0; i < 2; i++)
            {
                pieceSlot = layout.SlotOf(KindOf(content.Items[content.FindItem(pieces[i])].Equipment));
                equipment[pieceSlot] = new EquipmentSlot { Kind = layout.KindAt(pieceSlot), ItemId = pieces[i] };
            }

            var instance = entityManager.CreateEntity();
            var weaponId = content.Items[weapon].Id;
            entityManager.AddComponentData(instance, new ItemInstance { ItemId = weaponId });
            entityManager.AddComponentData(instance, new Enhancement { Level = 3 });
            // Creating the instance moved the hero's buffers.
            equipment = entityManager.GetBuffer<EquipmentSlot>(hero);
            int mainHand = layout.SlotOf(EquipmentSlotKind.MainHand);
            equipment[mainHand] = new EquipmentSlot { Kind = EquipmentSlotKind.MainHand, ItemId = weaponId, Instance = instance };
            equipment[layout.SlotOf(EquipmentSlotKind.OffHand)] = new EquipmentSlot { Kind = EquipmentSlotKind.OffHand };

            entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            _restore = () =>
            {
                if (entityManager.Exists(instance))
                {
                    entityManager.DestroyEntity(instance);
                }

                if (!entityManager.Exists(hero))
                {
                    return;
                }

                entityManager.GetBuffer<EquipmentSlot>(hero).CopyFrom(previousGear);
                entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            };
            return (pieceSlot, mainHand);
        }

        /// <summary>The slot an armor piece goes on.</summary>
        private EquipmentSlotKind KindOf(EquipmentType type)
        {
            var layout = default(EquipmentLayout);
            for (int slot = 0; slot < layout.Count; slot++)
            {
                if (default(EquipmentFit).Fits(type, layout.KindAt(slot)))
                {
                    return layout.KindAt(slot);
                }
            }

            Assert.Fail($"no slot for {type}");
            return EquipmentSlotKind.None;
        }

        private SlotView SlotOf(SkillGridView grid, ContentId skill)
        {
            int index = -1;
            for (int i = 0; i < grid.Skills.Count; i++)
            {
                index = grid.Skills[i] == skill ? i : index;
            }

            Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{skill.Value} is in the grid");
            return grid.Slots[index];
        }

        private void AssertDimmed(SlotView slot, bool isDimmed, string what)
        {
            Assert.That(slot.Dim.enabled, Is.EqualTo(isDimmed), what);
            Assert.That(IsGrey(slot.Icon), Is.EqualTo(isDimmed), $"{what}: its icon grey");
            Assert.That(IsGrey(slot.Back), Is.EqualTo(isDimmed), $"{what}: its background grey too");
        }

        private bool IsGrey(Image image)
        {
            return image.material != null && image.material.shader.name == "Pit/UI/GreyIcon";
        }

        /// <summary>The pointer comes onto the slot, as the event system tells it; its tooltip shows.</summary>
        private IEnumerator Hover(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            yield return Frames(2);
            var tooltip = _game.Container.Resolve<Tooltip>();
            Assert.That(tooltip.gameObject.activeSelf, Is.True, "the tooltip shows");
            tooltip.Description.ForceMeshUpdate();
            Assert.That(tooltip.Description.GetParsedText(), Does.Not.Contain("<color"), "drawn without its markup");
        }

        /// <summary>The pointer goes off it: the bar and the panel stay for the next stops, which must not see it hovered.</summary>
        private void Leave(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
        }

        private void Click(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
        }

        /// <summary>The window a click on a building of the village opens.</summary>
        private IEnumerator ShootBuildingWindow(BuildingKind building, WindowId id, string name)
        {
            yield return StartInVillage();
            _game.Container.Resolve<BuildingOpeners>().Open(building);
            yield return ShootWindow(id, Entity.Null, name);
        }

        private IEnumerator ShootWindow(WindowId id, Entity character, string name)
        {
            // It draws and lays itself out in the frames after the one that opened it.
            yield return null;
            yield return null;
            yield return null;
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(id, character), Is.True, $"the {id} window is open");
            AssertOpenWindows(1);
            Shoot(name);
        }

        private void AssertOpenWindows(int count)
        {
            // Closed views are inactive, so not found.
            var views = _game.Container.Resolve<WindowStack>().Layer.GetComponentsInChildren<WindowView>();
            Assert.That(views, Has.Length.EqualTo(count), "the windows on the screen");
        }

        /// <summary>Writes the screen as TestResults/screenshots/&lt;name&gt;.png.</summary>
        private void Shoot(string name)
        {
            string path;
            var picture = _game.Capture(_game.Container.Resolve<PresentationScene>().Camera);
            try
            {
                Assert.That((picture.width, picture.height), Is.EqualTo((Width, Height)));
                Assert.That(IsOneColor(picture), Is.False, "the picture is one flat color");
                path = _game.Save(picture, $"screenshots/{name}.png");
            }
            finally
            {
                Object.Destroy(picture);
            }

            Assert.That(File.Exists(path), Is.True, path);
        }

        private bool IsOneColor(Texture2D picture)
        {
            var pixels = picture.GetPixels32();
            return Array.TrueForAll(pixels, pixel => pixel.Equals(pixels[0]));
        }

        /// <summary>The camera and the canvas draw the tour's size from now on, so the windows are laid out for it too.</summary>
        private void ShowOnCamera()
        {
            var container = _game.Container;
            _screen = new CameraScreen(container.Resolve<PresentationScene>().Camera, container.Resolve<Canvas>(), container.Resolve<CanvasScaler>(), Width, Height);
            _screen.Show(container.Resolve<UiScale>().ScaleFor(Height));
        }

        private void CloseWindows()
        {
            var windows = _game.Container.Resolve<WindowStack>();
            while (windows.TryCloseFocused())
            {
            }
        }

        private Entity Selected()
        {
            var selected = _game.Container.Resolve<Selection>().Selected;
            Assert.That(selected, Is.Not.EqualTo(Entity.Null), "a character is selected");
            return selected;
        }

        /// <summary>Lets the game run at its normal speed.</summary>
        private IEnumerator Play(float seconds)
        {
            Time.timeScale = 1f;
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return null;
            }
        }

        private IEnumerator WaitUntil(Func<bool> isReached, string what)
        {
            Time.timeScale = 1f;
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (!isReached() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(isReached(), Is.True, $"{what} within {WaitSeconds} s");
        }
    }
}
