using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Projectiles;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Presentation.Spells;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Crafting;
using Pit.Sim.Discovery;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.UI;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Menu;
using Pit.UI.NewGame;
using Pit.UI.Settings;
using Pit.UI.Skills;
using Pit.UI.Training;
using Pit.UI.Wiki;
using Pit.UI.Windowing;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// Pictures of the real game for agents to look at: the fight, the village and every window, one stop each, at
    /// 1920×1080 in TestResults/screenshots/. A stop checks that what it shows is open, not how it looks. Run it only with
    /// tools/run-editmode-tests.ps1 -Screenshots: a normal PlayMode run leaves the category out. It names no class,
    /// location or item, so new content changes the pictures and breaks no stop; but the stops of the fields, of the
    /// old forest and of its den are of those places and their enemies.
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
        // A staged fight's frames, all as long, so a moment of it is the same in every run.
        private const float StagedFrameSeconds = 0.01f;
        // Where a blow's flash, trail, star and blood are all drawn.
        private const float BlowSeconds = 0.04f;
        // On from there until two swords that parried fling the blow aside.
        private const float FlingSeconds = 0.26f;
        // Into a blow's own clip: the wound whole, the cracks run out.
        private const float OwnClipSeconds = 0.12f;
        // On from there until the cracks' clods and dust fly.
        private const float ClodsSeconds = 0.15f;
        // On from there until the cracks are left alone.
        private const float CracksSeconds = 0.3f;
        // Where an area's own clip shows best, with the stars of those it hits.
        private const float AreaSeconds = 0.08f;
        // Into a light on whom a cast helps: its circle whole, what climbs halfway up.
        private const float LightSeconds = 0.35f;
        // Into a bleeding's clip: drops still fall, the first are on the ground.
        private const float DripSeconds = 0.37f;
        // On from there until the spikes of the ring of frost all stand.
        private const float SpikesSeconds = 0.4f;
        // From a meteor's impact until its flames stand highest.
        private const float MeteorSeconds = 0.25f;
        // Longer than any effect or number lives.
        private const float ClearSeconds = 1.2f;
        // Into a rise: half up, the light still over the body.
        private const float RisingSeconds = 0.7f;
        private const int SwingTicks = 6;
        // The canvas is 360 units high then.
        private const float LowCanvasScale = 3f;
        // The wind's frames, for a GIF of four seconds at each zoom.
        private const int WindFrames = 60;
        private const float WindFrameSeconds = 1f / 15f;

        /// <summary>Whether a stop's hero becomes a character of this class.</summary>
        private delegate bool ClassChoice(ref ContentBlob content, ref ClassBlob characterClass);

        private delegate bool SkillChoice(ref SkillBlob skill);

        // The ticks of WalkALine: a stride and more, so somebody has just splashed.
        private const int LineSteps = 9;
        // How far to the side it moves in a tick, in cell widths.
        private const float LineStep = 0.12f;
        // A charge gives up after so many ticks.
        private const int MostChargeTicks = 30;
        private const string YoungBoar = "young_boar";
        private const string Boar = "boar";
        private const string WildDog = "wild_dog";
        private const string Wolf = "wolf";
        private const string Spider = "spider";
        private const string Looter = "looter";
        private const string Bear = "bear";
        private const string PackLeader = "pack_leader";
        // How much of a picture's middle ShootClose enlarges (its pixels), and how many times.
        private const int CloseScale = 3;
        // From the picture's middle up to that of _closeTall, so that a blocked hit's word is on it.
        private const int CloseTallRise = 150;
        private readonly Vector2Int _closeWide = new Vector2Int(640, 260);
        private readonly Vector2Int _closeSmall = new Vector2Int(300, 200);
        private readonly Vector2Int _closeTall = new Vector2Int(480, 560);

        private readonly GameScenes _game = new GameScenes();
        private readonly SceneTrips _scenes;
        private SimulatedKeyboard? _keyboard;
        private float _timeScale;
        // Set once the game is in the field; the stop gives it back watched.
        private Entity _group;
        // Null: the camera and the canvas are as the game has them.
        private CameraScreen? _screen;
        // The wind the stop found; null before it set the light one.
        private WindChoice? _windBefore;
        // Puts back what a stop wrote into the world for its picture; null when it wrote nothing.
        private Action? _restore;
        // Switches off the toggle a stop switched on, a tick before _restore: the simulation takes the effect with its
        // modifiers, and only while the hero still knows the skill. Null when no stop did.
        private Action? _switchOff;
        // A stop took the group out of the field to another location: the tear-down recalls it.
        private bool _isGroupAway;

        public ScreenshotTour()
        {
            _scenes = new SceneTrips(_game);
        }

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
            Time.captureDeltaTime = 0f;
            _keyboard?.Dispose();
            _keyboard = null;
            _screen?.Dispose();
            _screen = null;
            // Before what is put back below: that is the game's, and needs its world.
            yield return _scenes.BackToSlotOne();
            if (_windBefore is { } windBefore)
            {
                _game.SetWind(windBefore);
                _windBefore = null;
            }

            if (_switchOff != null)
            {
                _switchOff();
                _switchOff = null;
                yield return _game.NextTick();
            }

            _restore?.Invoke();
            _restore = null;

            if (_isGroupAway)
            {
                _isGroupAway = false;
                var watched = _game.Container.Resolve<WatchedLocation>();
                if (watched.IsLocation)
                {
                    _game.Container.Resolve<ISimCommandSender>().RecallGroup(_group);
                    yield return WaitUntil(() => watched.IsHub, "the group is recalled");
                    Time.timeScale = _timeScale;
                }
            }

            if (_group != Entity.Null)
            {
                CloseWindows();
                _game.Container.Resolve<ISimCommandSender>().ObserveGroup(_group);
                _group = Entity.Null;
                yield return _game.NextTick();
                yield return _game.FadeEnd();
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
            yield return OpenSkills(hero);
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
        /// tab lists its next level, with Raise and the pointer on it, and the Active or Passive
        /// tab shows the level in the icon's corner. The world is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator SkillLevels()
        {
            yield return StartInField();
            var hero = Selected();
            var (skill, isPassive) = RaiseFirstLevelledSkill(hero);
            yield return OpenSkills(hero);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SkillsView>();

            Click(view.Tabs[(int)SkillTab.Learn]);
            yield return Frames(2);
            SkillRowView? raise = null;
            int place = 0;
            for (int i = 0; i < view.Rows.Count; i++)
            {
                var row = view.Rows[i];
                if (raise == null && row.gameObject.activeSelf && row.Drawn.Skill == skill)
                {
                    (raise, place) = (row, i);
                }
            }

            Assert.That(raise, Is.Not.Null, "the skill's next level is listed");
            ScrollToRow(view, place);
            yield return Frames(2);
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
        /// The item card (Plan 06 M2 Task 6): the hero wears the first two pieces of the content's set with the most,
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
            // The canvas is drawn through the camera here, so it moves with it, and a card whose slot moves closes. Stopped time
            // holds the hero still, but not the canvas: in a paused game the camera glides on to whom it follows (CameraRig.Sync).
            Time.timeScale = 0f;
            yield return Frames(3);
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(WindowId.Inventory, hero), Is.True, "the inventory is open");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Inventory.InventoryView>();
            var card = _game.Container.Resolve<ItemCard>();

            Click(view.Equipment[piece].Slot);
            yield return Frames(2);
            Assert.That(card.IsOpen, Is.True, "the set piece's card is open");
            card.Box.Description.ForceMeshUpdate();
            Assert.That(card.Box.Description.GetParsedText(), Does.Contain(" (2/4)").And.Contain(" pieces: "), "the set's block, two pieces worn of the four slots they take");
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

        /// <summary>The card of the content's highest-rank weapon that shoots (a bow, Plan 06 M5), held by the hero: its shot stands after its stats. The hero's hands are put back after.</summary>
        [UnityTest]
        public IEnumerator BowCard()
        {
            yield return StartInField();
            var hero = Selected();
            HoldBow(hero);
            yield return OpenByKey(Key.I);
            // The window reads the gear when it opens; a tick and frames let it draw.
            yield return _game.NextTick();
            // As in ItemCards: stopped time holds the hero still, not the camera.
            Time.timeScale = 0f;
            yield return Frames(3);
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(WindowId.Inventory, hero), Is.True, "the inventory is open");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Inventory.InventoryView>();
            var card = _game.Container.Resolve<ItemCard>();

            Click(view.Equipment[default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand)].Slot);
            yield return Frames(2);
            Assert.That(card.IsOpen, Is.True, "the bow's card is open");
            card.Box.Description.ForceMeshUpdate();
            Assert.That(card.Box.Description.GetParsedText(), Does.Contain("\nRange "), "how far its shot flies");
            Shoot("37-item-card-bow");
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
            yield return SwitchOn(hero, skill);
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

        /// <summary>The stats window as it opens, with a base stat's tooltip, with max health's, which says the regeneration, with a weapon in each hand, then with the auto-loot box's tooltip and with that box off.</summary>
        [UnityTest]
        public IEnumerator Stats()
        {
            yield return StartInField();
            var hero = Selected();
            yield return ShootOpenedByKey(Key.T, WindowId.Stats, hero, "05-stats");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Stats.StatsView>();
            var tip = view.Rows[0].Tip;
            yield return Hover(tip);
            Shoot("05b-stats-base-stat-tip");
            Leave(tip);
            foreach (var row in view.Rows)
            {
                if (row.Stat == Pit.Sim.Stats.StatType.MaxHp)
                {
                    tip = row.Tip;
                }
            }

            yield return Hover(tip);
            Assert.That(_game.Container.Resolve<Tooltip>().Description.GetParsedText(), Does.Contain("Health regeneration "), "it says how much comes back");
            Shoot("05d-stats-max-health-tip");
            Leave(tip);
            HoldPair(hero);
            yield return _game.NextTick();
            yield return _game.NextTick();
            yield return Frames(3);
            Shoot("05c-stats-pair");
            yield return Hover(view.AutoLootTip);
            Shoot("05e-stats-auto-loot-tip");
            Leave(view.AutoLootTip);
            // 05-stats has both boxes on.
            _restore += () => _game.Container.Resolve<ICharacterCommandSender>().SetAutoLoot(hero, true);
            view.AutoLoot.onClick.Invoke();
            yield return _game.NextTick();
            yield return Frames(2);
            Assert.That((view.AutoLoot.IsOn, view.AutoAttack.IsOn), Is.EqualTo((false, true)));
            Shoot("05f-stats-auto-loot-off");
        }

        [UnityTest]
        public IEnumerator Groups()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.G, WindowId.Groups, Entity.Null, "06-groups");
        }

        /// <summary>
        /// The training's first quest taken, the only one: its text fits its place, so its scroll bar is hidden. The quest log is
        /// put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator Quests()
        {
            yield return StartInField();
            TakeAlone(FirstTraining().Quest);
            yield return _game.NextTick();
            yield return ShootOpenedByKey(Key.J, WindowId.Quests, Entity.Null, "07-quests");
            yield return AssertBarOnlyWhileTaller(_game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Quests.QuestsView>().DetailsScroll);
        }

        /// <summary>
        /// The training behind the player and nobody at level 5: the main chain's first quest chosen, gray, the level it needs on the
        /// window's line, and Marta's two among the quests that can be taken. The levels and the quest log are put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator QuestWaitingForALevel()
        {
            var bread = new ContentId("bread_for_an_army");
            yield return StartInField();
            FreezeDecisions();
            CapLevels(4);
            LeaveTrainingBehind();
            yield return _game.NextTick();
            yield return OpenByKey(Key.J);
            yield return Frames(3);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Quests.QuestsView>();
            var rows = view.Rows.Where(row => row.gameObject.activeSelf).ToList();
            Assert.That(rows.Select(row => row.Quest), Is.SupersetOf(new[] { new ContentId("nobodys_dogs"), new ContentId("tusks_for_the_fence") }), "Marta's");
            Click(rows.Single(row => row.Quest == bread).Button);
            yield return Frames(3);
            Assert.That((view.Chosen, view.Message.text), Is.EqualTo((bread, "Needs level 5")));
            yield return ShootWindow(WindowId.Quests, Entity.Null, "150-quest-needs-level");
        }

        /// <summary>
        /// The wiki on the page of an enemy with many drops and a rare list, on that of an enemy of a clan, scrolled down to its two
        /// rare lists, and on the page of an item that comes from many places. Each time the player has met one enemy alone and
        /// found part of its drops, so open lines stand beside closed ones. Then, by a link, the page of an item made at the forge,
        /// with the village closed, which would open every ingredient. The quest log, the village, the recipes and what the
        /// player has met and found are put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator Wiki()
        {
            yield return StartInField();
            FreezeDecisions();
            LeaveTrainingBehind();
            var facts = _game.Container.Resolve<WikiFacts>();
            facts.Read();
            var looter = facts.Enemies.Where(enemy => facts.RareListsOf(enemy).Any(list => list.Items.Count > 1)).OrderByDescending(enemy => facts.DropsOf(enemy).Count).First();
            var member = facts.Enemies.First(enemy => facts.ClanOf(enemy).Count > 1 && facts.RareListsOf(enemy).Count > 1);
            MeetAlone(looter, 1234, EveryOtherDrop(facts, looter));
            yield return _game.NextTick();
            yield return OpenByKey(Key.B);
            yield return Frames(3);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<WikiView>();
            yield return ChooseEntry(view.Enemies, looter);
            Assert.That(view.EnemyPage.Killed.text, Is.EqualTo("Killed: 1,234"));
            var drops = view.Details.GetComponentsInChildren<DropRowView>();
            Assert.That(drops.Select(drop => drop.Name.Target.IsNone).Distinct().Count(), Is.EqualTo(2), "open drops and closed ones");
            AssertRareOpenAndClosed(view.Details);
            yield return ShootWindow(WindowId.Wiki, Entity.Null, "170-wiki-enemy");

            MeetAlone(member, 56, EveryOtherDrop(facts, member));
            yield return _game.NextTick();
            yield return Frames(3);
            yield return ChooseEntry(view.Enemies, member);
            Assert.That(view.EnemyPage.Killed.text, Is.EqualTo("Killed: 56"));
            // The page's first lines are the clan's, the enemy itself among them.
            var clan = facts.ClanOf(member);
            var helpers = view.Details.GetComponentsInChildren<WikiLineView>().Take(clan.Count);
            Assert.That(helpers.Select(line => line.Name.Text.text == WikiEntry.ClosedName), Is.EqualTo(clan.Select(helper => helper != member)).And.Some.True, "only itself is open");
            AssertRareOpenAndClosed(view.Details);
            view.Details.Scroll.verticalNormalizedPosition = 0f;
            yield return ShootWindow(WindowId.Wiki, Entity.Null, "173-wiki-clan");

            // Dropped by several, so that one of them may be closed, and with the most other parts on its page.
            var knowledge = _game.Container.Resolve<WikiKnowledge>();
            var items = _game.Container.Resolve<ContentAssetIndex>();
            var item = items.ItemIds.Where(id => facts.DroppedBy(id).Count(source => knowledge.IsListed(source.EnemyId)) > 1)
                .OrderByDescending(id => PartsOf(facts, knowledge, id)).ThenByDescending(id => facts.DroppedBy(id).Count).First();
            MeetAlone(facts.DroppedBy(item).First(source => knowledge.IsListed(source.EnemyId)).EnemyId, 7, new[] { item });
            yield return _game.NextTick();
            Click(view.Tabs[1]);
            Click(view.Filters[_game.Container.Resolve<ItemCategories>().Row.ToList().IndexOf(_game.Container.Resolve<ItemCategories>().Of(item))]);
            // Found by its name, wherever in the list it stands.
            view.Items.Search.Field.text = items.ItemName(item);
            yield return Frames(3);
            yield return ChooseEntry(view.Items, item);
            view.Items.Search.Field.text = "";
            yield return Frames(3);
            Assert.That(view.ItemPage.Name.text, Is.EqualTo(items.ItemName(item)));
            Assert.That(view.Details.GetComponentsInChildren<ValueLineView>().Select(line => line.Name.Text.text == WikiEntry.ClosedName).Distinct().Count(), Is.EqualTo(2), "open lines and closed ones");
            yield return ShootWindow(WindowId.Wiki, Entity.Null, "174-wiki-item");

            // Of those a new game can make of several things, the one with the longest card.
            var words = _game.Container.Resolve<ItemText>();
            var body = new StringBuilder();
            int LengthOf(ContentId id)
            {
                words.WriteBody(body, new ShownItem(id));
                return body.Length;
            }

            var forged = items.ItemIds.Where(id => facts.CanBeGot(id) && facts.RecipesFor(id).Any(recipe => facts.IngredientsOf(recipe).Count > 1)).OrderByDescending(LengthOf).First();
            var recipe = facts.RecipesFor(forged).First(candidate => facts.IngredientsOf(candidate).Count > 1);
            var ingredient = facts.IngredientsOf(recipe)[0].Item;
            FindAlone(forged, ingredient);
            if (!knowledge.IsRecipeKnown(recipe))
            {
                LearnForThePicture(recipe);
            }

            CloseVillage();
            yield return _game.NextTick();
            Click(view.Filters[0]);
            view.Items.Search.Field.text = items.ItemName(ingredient);
            yield return Frames(3);
            yield return ChooseEntry(view.Items, ingredient);
            view.Items.Search.Field.text = "";
            yield return Frames(3);
            Click(view.Details.GetComponentsInChildren<LinkView>().First(link => link.Target == forged));
            yield return Frames(3);
            Assert.That(view.ItemPage.Name.text, Is.EqualTo(items.ItemName(forged)));
            Assert.That(view.Items.Rows.Single(row => row.gameObject.activeSelf && row.Entry == forged).Button.IsChosen, Is.True, "its row is shown and chosen");
            Assert.That(view.Details.GetComponentsInChildren<DropRowView>().Select(row => row.Name.Target.IsNone).Distinct().Count(), Is.EqualTo(2), "open ingredients and closed ones");
            if (items.ItemIds.Count(knowledge.IsItemOpen) < view.Items.Rows.Count)
            {
                Assert.That(view.Items.Rows.Any(row => row.gameObject.activeSelf && !row.Button.interactable), Is.True, "closed rows after the open ones");
            }

            yield return ShootWindow(WindowId.Wiki, Entity.Null, "175-wiki-forged-item");
        }

        /// <summary>The buttons over the groups, all four there, with the dev tools' wrench and as a release build has them. The quest log and the buttons are put back after.</summary>
        [UnityTest]
        public IEnumerator ButtonsOverTheGroups()
        {
            yield return StartInField();
            LeaveTrainingBehind();
            yield return _game.NextTick();
            yield return Frames(3);
            var panel = _game.Container.Resolve<GroupPanelView>();
            Assert.That((panel.ToolButton.gameObject.activeSelf, panel.WikiButton.gameObject.activeSelf), Is.EqualTo((true, true)));
            Shoot("171-buttons-with-wrench");

            TakeWrenchAway(panel);
            yield return Frames(3);
            Shoot("172-buttons");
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

        /// <summary>
        /// The forge with every recipe that takes the rat king's fang, found by the word their names share, and what one of them takes in
        /// the stash, so that Make is on. The stash is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator ForgeFangWeapons()
        {
            yield return StartInVillage();
            var recipes = FangRecipes();
            StoreIngredients(recipes[0].Id);
            yield return _game.NextTick();
            _game.Container.Resolve<BuildingOpeners>().Open(BuildingKind.Forge);
            yield return Frames(3);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Forge.ForgeView>();
            string shared = _game.Container.Resolve<ContentAssetIndex>().ItemName(recipes[0].Result).Split(' ')[0];
            view.Search.Field.text = shared;
            yield return Frames(3);
            var rows = view.Rows.Where(row => row.gameObject.activeSelf).ToList();
            Assert.That(rows.Select(row => row.Recipe), Is.EquivalentTo(recipes.Select(recipe => recipe.Id)), "the fang's recipes and no other");
            Click(rows.Single(row => row.Recipe == recipes[0].Id).Button);
            yield return Frames(3);
            Assert.That((view.Chosen, view.Make.interactable), Is.EqualTo((recipes[0].Id, true)), "one of them can be made");
            yield return ShootWindow(WindowId.Forge, Entity.Null, "152-forge-fang-weapons");
        }

        /// <summary>
        /// The shop's recipes, one of them learned while it is open: its check mark and its tooltip beside the others; then the
        /// forge, which lists that recipe now, with what it takes in the stash. The stash and the learned recipes are put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator LearnedRecipe()
        {
            yield return StartInVillage();
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            _game.Container.Resolve<BuildingOpeners>().Open(BuildingKind.Shop);
            yield return Frames(3);
            var shop = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Shop.ShopView>();
            // The first word the recipe items' names share finds them.
            shop.Search.Field.text = assets.ItemName(assets.ItemIds.First(id => assets.TryGetItem(id, out var item) && item.Kind == ItemKind.Recipe)).Split(' ')[0];
            yield return Frames(3);
            var goods = shop.Goods.Views.Where(slot => slot.gameObject.activeSelf && !slot.Item.IsNone).ToList();
            var learned = goods[0];
            Assert.That(assets.TryGetItem(learned.Item.Id, out var page) && page.TaughtRecipe != null, Is.True, "a recipe is sold");
            var recipe = new ContentId(page!.TaughtRecipe!.name);
            StoreIngredients(recipe);
            LearnForThePicture(recipe);
            yield return Frames(3);
            Assert.That(goods.Select(slot => slot.Slot.Known.enabled), Has.Exactly(1).True.And.Some.False, "a known one and others");
            yield return Hover(learned);
            yield return ShootWindow(WindowId.Shop, Entity.Null, "168-shop-known-recipe");
            Leave(learned);

            _game.Container.Resolve<BuildingOpeners>().Open(BuildingKind.Forge);
            yield return Frames(3);
            var forge = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Forge.ForgeView>();
            forge.Search.Field.text = assets.ItemName(new ContentId(page.TaughtRecipe.Result!.name));
            yield return Frames(3);
            Assert.That((forge.Chosen, forge.Make.interactable), Is.EqualTo((recipe, true)), "the learned recipe is listed and can be made");
            yield return ShootWindow(WindowId.Forge, Entity.Null, "169-forge-learned-recipe");
        }

        /// <summary>The shop's Armor tab alone.</summary>
        [UnityTest]
        public IEnumerator ShopArmor()
        {
            yield return StartInVillage();
            _game.Container.Resolve<BuildingOpeners>().Open(BuildingKind.Shop);
            yield return Frames(3);
            var shop = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Shop.ShopView>();
            var categories = _game.Container.Resolve<ItemCategories>();
            Click(shop.Filters[categories.Row.ToList().IndexOf(ItemCategory.Armor)]);
            yield return Frames(3);
            var goods = shop.Goods.Views.Where(slot => slot.gameObject.activeSelf && !slot.Item.IsNone).ToList();
            Assert.That(goods, Is.Not.Empty);
            Assert.That(goods.Select(slot => categories.Of(slot.Item.Id)), Has.All.EqualTo(ItemCategory.Armor));
            yield return ShootWindow(WindowId.Shop, Entity.Null, "202-shop-armor");
        }

        /// <summary>
        /// The forge at the heavy body armor of the lowest rank's last step, its recipe learned and what it takes in the stash. The stash and the
        /// learned recipes are put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator ForgeArmor()
        {
            yield return StartInVillage();
            var armor = PiecesOf(EquipmentType.Armor, ArmorType.Heavy)[^1];
            var recipe = RecipeOf(armor);
            StoreIngredients(recipe);
            LearnForThePicture(recipe);
            yield return _game.NextTick();
            _game.Container.Resolve<BuildingOpeners>().Open(BuildingKind.Forge);
            yield return Frames(3);
            var forge = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Forge.ForgeView>();
            forge.Search.Field.text = _game.Container.Resolve<ContentAssetIndex>().ItemName(armor);
            yield return Frames(3);
            Assert.That((forge.Chosen, forge.Make.interactable), Is.EqualTo((recipe, true)), "the armor's recipe is listed and can be made");
            yield return ShootWindow(WindowId.Forge, Entity.Null, "203-forge-armor");
        }

        /// <summary>
        /// Every step of the lowest rank's armor on a character of its own in the village, without the canvas: a row a step, the last one the
        /// farthest and in its cloaks, and the types side by side. The village's other people aren't drawn; all is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator ArmorSteps()
        {
            // In tiles of the screen: between the types, and between the steps.
            const float Aside = 1.1f;
            const float Up = 2.6f;
            yield return StartInVillage();
            HideCanvas();
            var types = new[] { ArmorType.Robe, ArmorType.Light, ArmorType.Heavy };
            var bodies = types.Select(type => PiecesOf(EquipmentType.Armor, type)).ToList();
            var helmets = types.Select(type => PiecesOf(EquipmentType.Helmet, type)).ToList();
            var gloves = PiecesOf(EquipmentType.Gloves, ArmorType.None);
            var boots = PiecesOf(EquipmentType.Boots, ArmorType.None);
            var cloaks = PiecesOf(EquipmentType.Cloak, ArmorType.None);
            int steps = gloves.Count;
            Assert.That(bodies.Concat(helmets).Append(boots).Append(cloaks).Select(pieces => pieces.Count), Has.All.EqualTo(steps), "a piece of each kind in every step");

            var hero = _game.World.EntityManager.GetBuffer<GroupMemberEntry>(_group, true)[0].Character;
            var worn = new List<Entity>();
            var places = new List<float2>();
            for (int step = 0; step < steps; step++)
            {
                for (int type = 0; type < types.Length; type++)
                {
                    var companion = HireCompanion(hero);
                    // Both bodies in every step, the same in every run.
                    FixLook(companion, (step + type) % 2 == 0 ? BodyType.Male : BodyType.Female);
                    var outfit = new List<ContentId> { bodies[type][step], helmets[type][step], gloves[step], boots[step] };
                    if (step == steps - 1)
                    {
                        outfit.Add(cloaks[step]);
                    }

                    WearOnly(companion, outfit);
                    worn.Add(companion);
                    places.Add(OnScreen((type - 1) * Aside, (step - 1) * Up));
                }
            }

            yield return _game.NextTick();
            yield return Frames(3);
            var middle = OpenSpotFor(places);
            // The figures' middle rather than their feet's.
            yield return LookAt(_game.Container.Resolve<PresentationConfig>().MinZoom, middle + OnScreen(0f, 0.5f * Up));
            Time.timeScale = 0f;
            var hub = _game.Container.Resolve<HubWalkers>();
            HideWalkers(hub.Walkers.Where(walker => !worn.Contains(walker.Character)).ToList());
            var walkers = worn.Select(character => hub.Walkers.Single(walker => walker.Character == character)).ToList();
            // First each comes to its spot, so that it stands; then, on its way again while no time passes, it is drawn where it is put.
            foreach (var walker in walkers)
            {
                walker.Position = hub.Spots.CenterOf(walker.Spot);
                walker.Target = walker.Spot;
            }

            yield return Frames(2);
            for (int i = 0; i < walkers.Count; i++)
            {
                Assert.That(walkers[i].Target, Is.LessThan(0), "it stands");
                walkers[i].Position = middle + places[i];
                walkers[i].Target = walkers[i].Spot;
            }

            yield return Frames(3);
            Assert.That(places.All(place => View().Shows(middle + place)), Is.True, "all of them are on the screen");
            Shoot("204-village-armor-steps");
        }

        /// <summary>The Hire tab as it opens, then with the list's last class chosen: its stats and its starting gear, worn.</summary>
        [UnityTest]
        public IEnumerator Tavern()
        {
            yield return ShootBuildingWindow(BuildingKind.Tavern, WindowId.Tavern, "11-tavern");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Tavern.TavernView>();
            view.ClassScroll.content.anchoredPosition = new Vector2(0f, view.ClassScroll.content.sizeDelta.y);
            yield return Frames(3);
            Pit.UI.Tavern.ClassRowView? last = null;
            foreach (var row in view.ClassRows)
            {
                last = row.gameObject.activeSelf ? row : last;
            }

            Assert.That(last, Is.Not.Null, "a class in the list");
            Click(last!.Button);
            yield return Frames(3);
            Shoot("44-tavern-last-class");
        }

        /// <summary>The Appearance tab with a companion in the village, the hero out in the field: its Dismiss button, then what it asks.</summary>
        [UnityTest]
        public IEnumerator TavernAppearance()
        {
            yield return StartInVillage();
            HireCompanion(_game.World.EntityManager.GetBuffer<GroupMemberEntry>(_group, true)[0].Character);
            yield return _game.NextTick();
            _game.Container.Resolve<BuildingOpeners>().Open(BuildingKind.Tavern);
            yield return Frames(3);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Tavern.TavernView>();
            Click(view.Tabs[(int)Pit.UI.Tavern.TavernTab.Looks]);
            yield return ShootWindow(WindowId.Tavern, Entity.Null, "161-tavern-appearance");

            Assert.That(view.Dismiss.interactable, Is.True, "the companion can be dismissed");
            Click(view.Dismiss);
            yield return Frames(3);
            var dialog = _game.Container.Resolve<ConfirmDialog>();
            Assert.That(dialog.IsOpen, Is.True, "it asks first");
            Shoot("162-tavern-dismiss");
            Click(dialog.NoButton);
        }

        /// <summary>The longest question the shipped content makes, over the quests window. The quest log is put back after.</summary>
        [UnityTest]
        public IEnumerator AbandonQuestion()
        {
            var tusks = new ContentId("tusks_for_the_fence");
            yield return StartInField();
            TakeAlone(tusks);
            yield return _game.NextTick();
            yield return OpenByKey(Key.J);
            yield return Frames(3);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Quests.QuestsView>();
            Click(view.Tabs[(int)Pit.UI.Quests.QuestsTab.Taken]);
            yield return Frames(3);
            Click(view.Rows.Single(row => row.gameObject.activeSelf && row.Quest == tusks).Button);
            yield return Frames(3);
            Click(view.Abandon);
            yield return Frames(3);
            var dialog = _game.Container.Resolve<ConfirmDialog>();
            Assert.That(dialog.IsOpen, Is.True, "it asks first");
            Shoot("164-quest-abandon");
            Click(dialog.NoButton);
        }

        /// <summary>Esc with no window to close opens the settings. The first category's lines fit the panel, so its scroll bar is hidden. Then the tooltips of the two switches that share the healing between them.</summary>
        [UnityTest]
        public IEnumerator Settings()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.Escape, WindowId.Settings, Entity.Null, "12-settings");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SettingsView>();
            yield return AssertBarOnlyWhileTaller(view.Lines);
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

        /// <summary>The test tab Weather, with the wind as a new player has it.</summary>
        [UnityTest]
        public IEnumerator WeatherSettings()
        {
            yield return StartInField();
            _game.SetWind(WindChoice.Changing);
            // The window opens on the category last shown.
            var page = _game.Container.Resolve<SettingsPage>();
            int shown = page.Category;
            _restore += () => page.Category = shown;
            yield return OpenByKey(Key.Escape);
            yield return Frames(3);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SettingsView>();
            var tab = view.Categories[view.Categories.Count - 1];
            Assert.That(tab.name, Is.EqualTo("Weather"));
            tab.onClick.Invoke();
            yield return ShootWindow(WindowId.Settings, Entity.Null, "75-settings-weather");
        }

        [UnityTest]
        public IEnumerator Debug()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.Backquote, WindowId.Debug, Entity.Null, "13-debug");
        }

        /// <summary>
        /// The loot on the ground, then the same moment with Alt held: the names of the loot, and still only the bars of the wounded.
        /// The game stands still for both; the items and the units' health are written into the world and put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator FieldDetails()
        {
            yield return StartInField();
            yield return WaitUntil(() => UnitsOnScreen().Count >= 3, "three units on the screen");
            Time.timeScale = 0f;
            var settings = _game.Container.Resolve<GameSettings>();
            var healthBars = settings.HealthBars;
            _restore += () => settings.HealthBars = healthBars;
            settings.HealthBars = HealthBarDisplay.Wounded;
            yield return Frames(2);
            WoundHeroAndNearest();
            int labelled = DropLootAround(Selected());
            yield return Frames(2);
            AssertOpenWindows(0);
            Assert.That(LootNames(), Is.Zero, "no names without Alt");
            Shoot("26-field-loot");
            int bars = HealthBars();
            Assert.That(bars, Is.GreaterThan(0).And.LessThan(_game.Container.Resolve<UnitViews>().Visible.Count), "a bar over the wounded alone");

            var details = _game.Container.Resolve<FieldDetails>();
            yield return HoldAlt();
            Assert.That(LootNames(), Is.GreaterThanOrEqualTo(labelled), "a name over every item dropped");
            Assert.That(HealthBars(), Is.EqualTo(bars), "no more bars with Alt");
            Shoot("27-field-details");

            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState());
            yield return Frames(3);
            Assert.That(details.IsShown, Is.False, "off again");
            Assert.That(LootNames(), Is.Zero, "the names gone with it");
        }

        /// <summary>
        /// The hero in the content's first drawn helmet, with the helmets shown and then hidden: on the field, then in the
        /// open inventory, whose slot keeps the helmet. The game stands still, so only the setting changes the pictures; the
        /// setting and the hero's gear are put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator Helmets()
        {
            yield return StartInField();
            var hero = Selected();
            Time.timeScale = 0f;
            Wear(hero, EquipmentType.Helmet);
            var settings = _game.Container.Resolve<GameSettings>();
            bool showedHelmets = settings.ShowHelmets;
            _restore += () => settings.ShowHelmets = showedHelmets;
            settings.ShowHelmets = true;
            yield return _game.NextTick();
            yield return Frames(2);
            AssertOpenWindows(0);
            AssertHelmetDrawn(hero, true);
            Shoot("28-helmets-on");

            settings.ShowHelmets = false;
            yield return null;
            AssertHelmetDrawn(hero, false);
            Shoot("29-helmets-off");

            settings.ShowHelmets = true;
            yield return OpenByKey(Key.I);
            yield return Frames(3);
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(WindowId.Inventory, hero), Is.True, "the inventory is open");
            var window = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Inventory.InventoryView>();
            var drawn = window.Portrait.Layers[(int)UnitLayer.Helmet];
            Assert.That(drawn.enabled, Is.True, "the drawing wears the helmet");
            Shoot("30-inventory-helmets-on");

            settings.ShowHelmets = false;
            yield return null;
            Assert.That(drawn.enabled, Is.False, "the drawing without it");
            Assert.That(window.Equipment[default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet)].Slot.Icon.enabled, Is.True, "still in its slot");
            Shoot("31-inventory-helmets-off");
        }

        /// <summary>One of every enemy of the content in a row up from the hero, on open ground, standing on its shadow; taken away after.</summary>
        [UnityTest]
        public IEnumerator Enemies()
        {
            yield return StartInField();
            Time.timeScale = 0f;
            var enemies = LineUpEnemies(Selected());
            yield return Frames(2);
            AssertOpenWindows(0);
            var views = _game.Container.Resolve<UnitViews>();
            foreach (var enemy in enemies)
            {
                Assert.That(views.TryGetView(enemy, out var view), Is.True, "the enemy is drawn");
                Assert.That(view!.Shadow.enabled, Is.True, "on its shadow");
            }

            Shoot("32-enemies");
        }

        /// <summary>
        /// What a hit looks like, staged on the field's widest open ground, so every run gives the same pictures: the hero, on
        /// the left, and an enemy whose swing has a trail hit each other in one tick; the hero lands a crit; it is healed; and a
        /// crowd of every kind of enemy hits it from all sides. The blows are requests of set damage at the end of a swing
        /// that uses no skill.
        /// </summary>
        [UnityTest]
        public IEnumerator Hits()
        {
            yield return StartInField();
            var hero = Selected();
            Wear(hero, EquipmentType.OneHandedWeapon);
            yield return StageFight(hero);
            var views = _game.Container.Resolve<UnitViews>();
            var effects = _game.Container.Resolve<HitEffects>();

            var enemy = SpawnEnemies(hero, new[] { (KindWithTrail(), OnScreen(0.8f, 0f)) })[0];
            yield return ShowLastBlood(hero, enemy);
            yield return Strike(new[] { (hero, enemy, 9, false), (enemy, hero, 6, false) });
            Assert.That((FlashOf(views, enemy), FlashOf(views, hero)), Is.EqualTo(((FlashKind?)FlashKind.Enemy, (FlashKind?)FlashKind.Character)), "both flash");
            Assert.That(effects.ActiveCount, Is.EqualTo(8), "each its trail, star, blood and dust");
            Shoot("33-hit");

            yield return Step(ClearSeconds);
            Assert.That(effects.ActiveCount, Is.Zero, "nothing of the last blow");
            yield return Strike(new[] { (hero, enemy, 18, true) });
            Assert.That(FlashOf(views, enemy), Is.EqualTo((FlashKind?)FlashKind.Enemy), "the enemy flashes");
            Shoot("34-crit");

            yield return Step(ClearSeconds);
            var entityManager = _game.World.EntityManager;
            entityManager.SetComponentData(hero, new Health { Current = MaxHpOf(hero) / 2 });
            entityManager.AddComponentData(entityManager.CreateEntity(), new HealRequest { Target = hero, Amount = 20 * StatRules.Point });
            yield return _game.NextTick();
            yield return Step(BlowSeconds);
            Assert.That((FlashOf(views, hero), effects.ActiveCount), Is.EqualTo(((FlashKind?)FlashKind.Heal, 1)), "the heal's flash, its light only begun (155 shows it)");
            Shoot("35-heal");

            yield return Step(ClearSeconds);
            entityManager.DestroyEntity(enemy);
            entityManager.SetComponentData(hero, new Health { Current = MaxHpOf(hero) });
            var crowd = SpawnEnemies(hero, RingOfEnemies(1.7f));
            var blows = new List<(Entity, Entity, int, bool)> { (hero, crowd[0], 9, false) };
            foreach (var one in crowd)
            {
                blows.Add((one, hero, 3, false));
            }

            yield return Strike(blows);
            Assert.That(FlashOf(views, hero), Is.EqualTo((FlashKind?)FlashKind.Character), "the hero flashes");
            Assert.That(effects.ActiveCount, Is.GreaterThan(crowd.Count), "a star for each blow and more");
            Shoot("36-crowd");
        }

        /// <summary>
        /// The area skills of a swing, staged as <see cref="Hits"/>: the content's first skill around its user among a ring of
        /// enemies of every kind, then its first cone with a weapon for it, to the right. The swings are the simulation's own, so the numbers are
        /// rolled and may differ from run to run.
        /// </summary>
        [UnityTest]
        public IEnumerator Areas()
        {
            yield return StartInField();
            var hero = Selected();
            KeepGear(hero);
            Wear(hero, EquipmentType.OneHandedWeapon);
            yield return StageFight(hero);
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            var around = SkillWith(SkillTarget.EnemiesAround);
            var ring = SpawnSturdyEnemies(hero, RingOfEnemies(1.35f));
            yield return LandArea(hero, new Swing { SkillId = around, Target = ring[0] });
            Assert.That(IsDrawn(assets.AreaClip(around)), Is.True, "the ring");
            Shoot("56-blade-storm");

            yield return Step(ClearSeconds);
            foreach (var enemy in ring)
            {
                _game.World.EntityManager.DestroyEntity(enemy);
            }

            var cone = SkillWith(SkillTarget.EnemiesInCone);
            ArmFor(hero, cone);
            var crowd = SpawnSturdyEnemies(hero, RingOfEnemies(1.7f));
            yield return LandArea(hero, new Swing { SkillId = cone, Target = crowd[0], Direction = math.normalize(OnScreen(1f, 0f)) });
            Assert.That(IsDrawn(assets.ConeClip(cone, (SkillAsset.DrawnConeWays - 1) / 2)), Is.True, "the sweep to the right");
            Shoot("57-cleave");
        }

        /// <summary>
        /// The content's first taunt landed among enemies of every kind, staged as <see cref="Areas"/>: its wave, then the signs
        /// over the heads of those it holds, half of them wounded, so with a health bar. The one that resists it (a debuff is
        /// rolled) has none.
        /// </summary>
        [UnityTest]
        public IEnumerator TauntedPack()
        {
            yield return StartInField();
            var hero = Selected();
            yield return StageFight(hero);
            var taunt = TauntSkill();
            // Far enough that the sign of the one in front of the hero isn't over the hero.
            var pack = SpawnEnemies(hero, RingOfEnemies(3.6f));
            for (int i = 0; i < pack.Count; i += 2)
            {
                _game.World.EntityManager.SetComponentData(pack[i], new Health { Current = math.max(1, MaxHpOf(pack[i]) / 2) });
            }

            yield return LandArea(hero, new Swing { SkillId = taunt, Target = pack[0] });
            Assert.That(IsDrawn(_game.Container.Resolve<ContentAssetIndex>().AreaClip(taunt)), Is.True, "the wave");
            Shoot("65-taunt-wave");

            yield return Step(ClearSeconds);
            Assert.That(MarksOver(pack), Is.GreaterThan(pack.Count / 2), "signs over the pack");
            Shoot("66-taunted-pack");
        }

        /// <summary>
        /// The hero and an enemy of each kind a stun lands on, all stunned by the content's first stun, staged as <see cref="Areas"/>
        /// and as close as the camera goes: the stars over their heads, over a wounded enemy's health bar. Then the same with the
        /// canvas: the hero's slots are dimmed.
        /// </summary>
        [UnityTest]
        public IEnumerator StunnedUnits()
        {
            yield return StartInField();
            var hero = Selected();
            yield return StageFight(hero);
            ZoomIn();
            var entityManager = _game.World.EntityManager;
            var (stun, kinds) = StunAndItsKinds();
            var places = new (int Kind, float2 Offset)[kinds.Count];
            for (int i = 0; i < places.Length; i++)
            {
                // To the right and the left of the hero in turn.
                places[i] = (kinds[i], OnScreen(1.3f * (i / 2 + 1) * (i % 2 == 0 ? 1 : -1), 0f));
            }

            var units = new List<Entity>(SpawnEnemies(hero, places)) { hero };
            entityManager.SetComponentData(units[0], new Health { Current = math.max(1, MaxHpOf(units[0]) / 2) });
            yield return _game.NextTick();
            foreach (var unit in units)
            {
                entityManager.AddComponentData(entityManager.CreateEntity(), new ApplyEffectRequest { Target = unit, EffectId = stun, ChancePermille = 1000, Level = 1, PowerPercent = 100 });
            }

            yield return _game.NextTick();
            yield return Step(BlowSeconds);
            Assert.That(MarksOver(units), Is.EqualTo(units.Count), "stars over each");
            Shoot("93-stunned");

            _game.Container.Resolve<Canvas>().enabled = true;
            yield return Frames(3);
            var bar = Object.FindAnyObjectByType<BottomBarView>();
            Assert.That(bar.Slots, Has.Some.Matches<SlotView>(slot => slot.Dim.enabled), "the hero's slots are dimmed");
            Shoot("94-stunned-bar");

            // Longer than the stun, so the next stop's hero is free.
            yield return Step(2f * ClearSeconds);
            Assert.That(MarksOver(units), Is.Zero, "free again");
        }

        /// <summary>
        /// The hero halfway on the content's first charge, at an enemy to the right, staged as <see cref="Areas"/> and as close as
        /// the camera goes: streaks of light on the ground behind it.
        /// </summary>
        [UnityTest]
        public IEnumerator ChargeOnTheWay()
        {
            yield return StartInField();
            var hero = Selected();
            yield return StageFight(hero);
            ZoomIn();
            var entityManager = _game.World.EntityManager;
            var enemy = SpawnSturdyEnemies(hero, new[] { (0, OnScreen(3f, 0f)) })[0];
            yield return ChargeAcross(hero, enemy, FirstSkill(IsCharge, "a charge"));
            Shoot("95-charge");

            // To its end, so the next stop's hero has its usual body.
            for (int i = 0; i < MostChargeTicks && (entityManager.IsComponentEnabled<Charge>(hero) || entityManager.IsComponentEnabled<Swing>(hero)); i++)
            {
                yield return _game.NextTick();
            }

            Assert.That(entityManager.IsComponentEnabled<Charge>(hero), Is.False, "the charge is over");
        }

        /// <summary>
        /// The hero as a character of the content's first class that can learn a charge, on manual control, with an enemy nearer than
        /// the charge can start from: the slot aimed and the enemy clicked, the words of the refusal over the bar. Staged as
        /// <see cref="ChargeOnTheWay"/>, with the interface drawn; the hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator ChargeTooClose()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, LearnsCharge, "a class that can learn a charge");
            var charge = FirstSkill(IsCharge, "a charge");
            // The class may start without a weapon.
            ArmFor(hero, charge);
            yield return StageFight(hero);
            ZoomIn();
            var container = _game.Container;
            var entityManager = _game.World.EntityManager;
            TakeOrders(hero);
            SetMana(hero, 100);
            // An earlier stop may have used the skill.
            entityManager.GetBuffer<SkillCooldown>(hero).Clear();
            var enemy = SpawnSturdyEnemies(hero, new[] { (0, OnScreen(1.1f, 0f)) })[0];
            // The new one is drawn, and the physics knows it.
            yield return _game.NextTick();
            yield return _game.NextTick();
            container.Resolve<Canvas>().enabled = true;
            yield return Frames(3);
            var bar = Object.FindAnyObjectByType<BottomBarView>();
            Assert.That(bar.Rejection.activeInHierarchy, Is.False, "nothing is refused yet");

            yield return PointAtUnit(hero, charge, enemy);
            // The hero alone acts, by the player's click.
            _game.SetDecisions(true);
            _game.SetEnemyDecisions(false);
            Assert.That(container.Resolve<AimedStrike>().TryStrike(ScreenPointOf(enemy)), Is.True, "the click is the aiming's");
            yield return WaitUntil(() => bar.Rejection.activeInHierarchy, "the use is refused");
            Time.timeScale = 0f;
            yield return Frames(2);
            Assert.That(bar.Rejection.activeInHierarchy, Is.True, "still said");
            Assert.That(bar.RejectionText.text, Is.EqualTo(HandUseRefusal.TooClose));
            Assert.That(entityManager.IsComponentEnabled<Charge>(hero), Is.False, "nobody charges");
            Shoot("97-too-close");
        }

        /// <summary>
        /// The content's first skill that pushes everyone around away, just landed among enemies a push moves, staged as
        /// <see cref="ChargeOnTheWay"/>: dust on the ground behind each.
        /// </summary>
        [UnityTest]
        public IEnumerator PushedAway()
        {
            yield return StartInField();
            var hero = Selected();
            yield return StageFight(hero);
            ZoomIn();
            var (_, kinds) = StunAndItsKinds();
            var places = RingOfEnemies(1.35f);
            for (int i = 0; i < places.Length; i++)
            {
                places[i].Kind = kinds[i % kinds.Count];
            }

            var ring = SpawnSturdyEnemies(hero, places);
            yield return LandArea(hero, new Swing { SkillId = FirstSkill(PushesAround, "a skill that pushes everyone around away"), Target = ring[0] });
            // The first two steps of the push.
            yield return _game.NextTick();
            yield return _game.NextTick();
            yield return Step(BlowSeconds);
            Assert.That(IsDrawn(_game.Container.Resolve<PresentationConfig>().HitEffects.PushDust), Is.True, "the dust");
            Shoot("96-pushed-away");
        }

        /// <summary>
        /// The hero dead on the ground and raised, on its way up in the light: the request is the one a resurrection's impact
        /// makes. Staged as <see cref="Areas"/>; the hero stands again after.
        /// </summary>
        [UnityTest]
        public IEnumerator RisingMember()
        {
            yield return StartInField();
            var hero = Selected();
            yield return StageFight(hero);
            var entityManager = _game.World.EntityManager;
            var bodies = _game.Container.Resolve<Bodies>();
            entityManager.AddComponentData(entityManager.CreateEntity(), new DamageRequest { Target = hero, Source = hero, Amount = 1_000_000 * StatRules.Point });
            yield return _game.NextTick();
            // The blow's own effects are gone and the body lies.
            yield return Step(ClearSeconds);
            Assert.That(bodies.Count, Is.EqualTo(1), "the body lies");

            entityManager.AddComponentData(entityManager.CreateEntity(), new ReviveRequest { Character = hero, Percent = 100 });
            yield return _game.NextTick();
            yield return Step(RisingSeconds);
            Assert.That(bodies.RisingCount, Is.EqualTo(1), "it gets up");
            Assert.That(IsDrawn(_game.Container.Resolve<PresentationConfig>().HitEffects.Rise), Is.True, "in the light");
            Shoot("67-member-rising");

            yield return Step(ClearSeconds);
            Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(hero, out _), Is.True, "the hero stands");
            Assert.That(bodies.Count, Is.Zero, "where its body lay");
        }

        /// <summary>
        /// Two dead members side by side, the front one's frame over the other's figure, and the cursor on the one behind, then
        /// on the front one: each is outlined and named, since the hero, a healer on manual control, aims its resurrection,
        /// whose reach is a ring around it. Then the one
        /// behind again at the default zoom, an item beside it, with Alt held: its name among the loot's; and from as far as the
        /// camera goes. The front one lies mirrored. Staged as
        /// <see cref="Areas"/>, the camera as close as it goes before; the hero is put back after, the two and the item are
        /// taken away.
        /// </summary>
        [UnityTest]
        public IEnumerator BodyToRaise()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithAllyHeal, "a class that starts with a heal for an ally");
            ZoomIn();
            yield return StageFight(hero);
            var entityManager = _game.World.EntityManager;
            TakeOrders(hero);
            var front = LayDeadMember(hero, "In front", OnScreen(0.9f, -0.2f));
            var behind = LayDeadMember(hero, "Behind", OnScreen(1.1f, 0.4f));
            SetMana(hero, 100);
            // An earlier stop may have used the skill.
            entityManager.GetBuffer<SkillCooldown>(hero).Clear();
            yield return _game.NextTick();
            yield return Frames(2);
            Assert.That(_game.Container.Resolve<Bodies>().TryGetViewOf(front, out var frontView), Is.True, "its body is drawn");
            _game.Container.Resolve<UnitAnimator>().Lie(frontView!, Facing.Left, isFalling: false, Time.time);
            int slot = SlotOf(hero, HealerSkillsOf(hero).Resurrection);
            yield return BeginAim(hero, slot);

            yield return PointAtBody(hero, slot, behind);
            Shoot("76-body-raise-behind");
            yield return PointAtBody(hero, slot, front);
            Shoot("77-body-raise-front");

            var rig = _game.Container.Resolve<CameraRig>();
            var config = _game.Container.Resolve<PresentationConfig>();
            // ZoomIn's tear-down puts it back.
            rig.Zoom((config.DefaultZoom - rig.CurrentZoom) / config.ZoomStep);
            yield return Step(SettleSeconds);
            using var contentQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            // The game stands still from here on, so the hero doesn't take it.
            var item = Drop(hero, contentQuery.GetSingleton<ContentDatabase>().Blob.Value.Items[0].Id, 1, OnScreen(1.7f, 0.5f));
            _restore += () =>
            {
                if (entityManager.Exists(item))
                {
                    entityManager.DestroyEntity(item);
                }
            };
            yield return HoldAlt();
            yield return PointAtBody(hero, slot, behind);
            Assert.That(LootNames(), Is.GreaterThanOrEqualTo(2), "the item's name and the body's");
            Shoot("78-body-raise-loot-names");
            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState());
            yield return Frames(3);

            rig.Zoom((config.MaxZoom - rig.CurrentZoom) / config.ZoomStep);
            yield return Step(SettleSeconds);
            yield return PointAtBody(hero, slot, behind);
            Shoot("79-body-raise-far");
        }

        /// <summary>
        /// At the default zoom a small crowd to the hero's right, a healer on manual control, and a wounded member of its group to
        /// its left: the shot aimed and the cursor on the enemy in the middle of the crowd, then the heal aimed and the cursor on
        /// the member. Each is outlined, without a name, in the ring of the skill's reach. Then, with the interface drawn, the
        /// cursor is on the member's entry on the group panel, and its figure is outlined the same way. Staged as
        /// <see cref="Areas"/>; the hero is put back after, the member is taken away.
        /// </summary>
        [UnityTest]
        public IEnumerator UnitToAimAt()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithAllyHeal, "a class that starts with a heal for an ally");
            var rig = _game.Container.Resolve<CameraRig>();
            var config = _game.Container.Resolve<PresentationConfig>();
            // Its tear-down puts the zoom back.
            ZoomIn();
            rig.Zoom((config.DefaultZoom - rig.CurrentZoom) / config.ZoomStep);
            yield return StageFight(hero);
            var entityManager = _game.World.EntityManager;
            TakeOrders(hero);
            var member = LayDeadMember(hero, "Wounded", OnScreen(-1.3f, 0.2f));
            yield return Raise(member);
            yield return Step(ClearSeconds);
            Assert.That(_game.Container.Resolve<Bodies>().Count, Is.Zero, "the member stands");
            // The one in the middle first: two behind it, one before it to the side.
            var enemy = SpawnSturdyEnemies(hero, new[] { (0, OnScreen(1.8f, 0f)), (0, OnScreen(1.45f, 0.5f)), (0, OnScreen(2.25f, 0.5f)), (0, OnScreen(2.3f, -0.4f)) })[0];
            SetMana(hero, 100);
            // An earlier stop may have used the skills.
            entityManager.GetBuffer<SkillCooldown>(hero).Clear();
            // The new ones are drawn, and the physics knows them.
            yield return _game.NextTick();
            yield return _game.NextTick();
            yield return Frames(2);
            var (heal, shot, _) = HealerSkillsOf(hero);

            yield return PointAtUnit(hero, shot, enemy);
            Shoot("80-enemy-aimed-at");
            yield return PointAtUnit(hero, heal, member);
            Shoot("81-ally-aimed-at");

            _game.Container.Resolve<Canvas>().enabled = true;
            var entry = Array.Find(_game.Container.Resolve<GroupPanelView>().GetComponentsInChildren<MemberEntryView>(), shown => shown.Drawn.Character == member);
            Assert.That(entry, Is.Not.Null, "the member's entry on the group panel");
            yield return Hover(entry!);
            Assert.That(_game.Container.Resolve<AimedUnitHighlight>().Shown, Is.EqualTo(member), "the entry's member is outlined");
            Shoot("84-ally-aimed-at-by-entry");
            Leave(entry!);
        }

        /// <summary>
        /// The group panel with the hero, a living member and a dead one, all on manual control, both living ones just hit: the
        /// hand on each, left of the dead one's mark, and the bright "!" on the one that isn't selected. Staged as
        /// <see cref="Areas"/>, but with the interface drawn; the hero is put back after, the members are taken away.
        /// </summary>
        [UnityTest]
        public IEnumerator AttackedByHand()
        {
            yield return StartInField();
            var hero = Selected();
            yield return StageFight(hero);
            var entityManager = _game.World.EntityManager;
            TakeOrders(hero);
            var member = LayDeadMember(hero, "Attacked", OnScreen(-1.3f, 0.2f));
            var dead = LayDeadMember(hero, "Fallen", OnScreen(-1.3f, -0.6f));
            // They are made on autobattle.
            TakeOrders(member);
            TakeOrders(dead);
            yield return _game.NextTick();
            entityManager.AddComponentData(entityManager.CreateEntity(), new ReviveRequest { Character = member, Percent = 100 });
            yield return _game.NextTick();
            yield return Step(ClearSeconds);
            var enemy = SpawnSturdyEnemies(hero, new[] { (0, OnScreen(1.8f, 0f)) })[0];
            yield return _game.NextTick();
            foreach (var target in new[] { hero, member })
            {
                entityManager.AddComponentData(entityManager.CreateEntity(), new DamageRequest { Target = target, Source = enemy, Amount = StatRules.Point });
            }

            yield return _game.NextTick();
            _game.Container.Resolve<Canvas>().enabled = true;
            yield return Frames(3);

            var entries = _game.Container.Resolve<GroupPanelView>().GetComponentsInChildren<MemberEntryView>();
            var attacked = Array.Find(entries, shown => shown.Drawn.Character == member);
            Assert.That(attacked.Attacked.enabled, Is.True, "the member is attacked");
            Assert.That(Array.Find(entries, shown => shown.Drawn.Character == hero).Attacked.enabled, Is.False, "the selected one's owner sees it");
            Assert.That(Array.Find(entries, shown => shown.Drawn.Character == dead).ByHand.enabled, Is.True, "the hand of the dead one");
            // The blink goes on while the game stands still.
            Time.timeScale = 0f;
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (attacked.Attacked.sprite != attacked.AttackedBright && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(attacked.Attacked.sprite, Is.SameAs(attacked.AttackedBright), "the bright half");
            Shoot("163-attacked-by-hand");
        }

        /// <summary>
        /// A dead member selected by its entry on the group panel: the camera over its body and its empty bar, then its
        /// dimmed inventory. Then the hero selected with its own inventory: a consumable right-clicked in the bag and another clicked on
        /// the bar, both cooling down, their lines one over the other. Staged as <see cref="Areas"/>, but with the interface
        /// drawn; the hero is put back after, the member is taken away.
        /// </summary>
        [UnityTest]
        public IEnumerator DeadMemberSelected()
        {
            yield return StartInField();
            var hero = Selected();
            yield return StageFight(hero);
            var container = _game.Container;
            var windows = container.Resolve<WindowStack>();
            TakeOrders(hero);
            var dead = LayDeadMember(hero, "Fallen", OnScreen(-1.8f, -0.4f));
            PutInBag(dead, ConsumableTrigger.LowHealth);
            yield return _game.NextTick();
            yield return Step(ClearSeconds);
            container.Resolve<Canvas>().enabled = true;
            yield return Frames(3);

            yield return SelectByEntry(dead);
            // The camera glides over to the body.
            yield return Step(SettleSeconds * 3f);
            Assert.That(container.Resolve<Bodies>().TryGetViewOf(dead, out var body), Is.True, "its body is drawn");
            Assert.That(container.Resolve<UnitViews>().TryGetView(hero, out var standing), Is.True, "the hero is drawn");
            Assert.That(FromMiddle(body!.Position), Is.LessThan(FromMiddle(standing!.Position)), "the camera is over the body");
            Shoot("165-dead-member-selected");

            // It opens over the body.
            yield return OpenByKey(Key.I);
            yield return Frames(3);
            Assert.That(windows.IsOpen(WindowId.Inventory, dead), Is.True, "the dead one's inventory is open");
            Shoot("166-dead-member-inventory");

            CloseWindows();
            yield return SelectByEntry(hero);
            int inBag = PutInBag(hero, ConsumableTrigger.LowHealth);
            int onBar = PutInBag(hero, ConsumableTrigger.LowMana);
            CoolOnBar(hero, inBag, onBar);
            yield return OpenByKey(Key.I);
            yield return _game.NextTick();
            yield return Frames(3);
            Assert.That(windows.IsOpen(WindowId.Inventory, hero), Is.True, "the hero's inventory is open");
            var bar = container.Resolve<BottomBarView>();
            Press(windows.Layer.GetComponentInChildren<Pit.UI.Inventory.InventoryView>().Bag[inBag].Slot, PointerEventData.InputButton.Right);
            Press(bar.Slots[0], PointerEventData.InputButton.Left);
            yield return Frames(3);
            Assert.That((bar.Rejection.activeSelf, bar.CooldownLine.activeSelf), Is.EqualTo((true, true)), "both lines show");
            Assert.That(bar.RejectionText.text, Does.EndWith(" s"), "how long the bag's still cools down");
            Assert.That(bar.CooldownText.text, Does.EndWith(" s").And.Not.EqualTo(bar.RejectionText.text), "and the bar's");
            Shoot("167-cooldown-lines");
        }

        private IEnumerator SelectByEntry(Entity member)
        {
            var entry = Array.Find(_game.Container.Resolve<GroupPanelView>().GetComponentsInChildren<MemberEntryView>(), shown => shown.Drawn.Character == member);
            Assert.That(entry, Is.Not.Null, "the member's entry on the group panel");
            entry!.Control.onClick.Invoke();
            yield return Frames(2);
            Assert.That(Selected(), Is.EqualTo(member), "the one clicked is selected");
        }

        /// <summary>How far from the middle of the screen a place of the view is drawn, in shares of the screen.</summary>
        private float FromMiddle(Vector3 position)
        {
            var scene = _game.Container.Resolve<PresentationScene>();
            return Vector2.Distance(scene.Camera.WorldToViewportPoint(scene.ViewRoot.TransformPoint(position)), new Vector2(0.5f, 0.5f));
        }

        /// <summary>A setup shortcut: the consumables of two bag slots cool down, the second in the bar's first slot. The tear-down puts the bar and the cooldowns back.</summary>
        private void CoolOnBar(Entity hero, int inBag, int onBar)
        {
            const uint shorter = 80;
            const uint longer = 120;
            var entityManager = _game.World.EntityManager;
            using var clock = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            uint tick = clock.GetSingleton<SimClock>().Tick;
            var bag = entityManager.GetBuffer<InventorySlot>(hero, true);
            var bar = entityManager.GetBuffer<SkillBarSlot>(hero);
            var cooldowns = entityManager.GetBuffer<SkillCooldown>(hero);
            var previousSlot = bar[0];
            var previousCooldowns = cooldowns.ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            _restore += () =>
            {
                if (entityManager.Exists(hero))
                {
                    entityManager.GetBuffer<SkillBarSlot>(hero).ElementAt(0) = previousSlot;
                    entityManager.GetBuffer<SkillCooldown>(hero).CopyFrom(previousCooldowns);
                }
            };
            bar[0] = new SkillBarSlot { ItemId = bag[onBar].ItemId };
            var editor = new SkillCooldownEditor(cooldowns);
            editor.SetReadyTick(content.UsedSkill(default, bag[inBag].ItemId), tick + shorter);
            editor.SetReadyTick(content.UsedSkill(default, bag[onBar].ItemId), tick + longer);
        }

        private void Press(Component target, PointerEventData.InputButton button)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(EventSystem.current) { button = button }, ExecuteEvents.pointerClickHandler);
        }

        /// <summary>
        /// At the default zoom an enemy to the hero's right, past the reach of the healer's shot: the shot aimed and the cursor on
        /// it, outlined beyond the ring; then after a click, the hero where the shot reaches it, shooting. Staged as
        /// <see cref="Areas"/>, on manual control; the hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator EnemyPastTheRing()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithAllyHeal, "a class that starts with a heal for an ally");
            var container = _game.Container;
            var rig = container.Resolve<CameraRig>();
            var config = container.Resolve<PresentationConfig>();
            // Its tear-down puts the zoom back.
            ZoomIn();
            rig.Zoom((config.DefaultZoom - rig.CurrentZoom) / config.ZoomStep);
            yield return StageFight(hero);
            var entityManager = _game.World.EntityManager;
            TakeOrders(hero);
            SetMana(hero, 100);
            // An earlier stop may have used the skill.
            entityManager.GetBuffer<SkillCooldown>(hero).Clear();
            yield return _game.NextTick();
            yield return Frames(2);
            var (_, shot, _) = HealerSkillsOf(hero);
            yield return BeginAim(hero, SlotOf(hero, shot));
            Assert.That(container.Resolve<AimedPlaceReader>().TryRead(out var place), Is.True, "the ring's size");
            float ring = place.Range;
            var enemy = SpawnSturdyEnemies(hero, new[] { (0, PastTheRing(hero, ring)) })[0];
            // The new one is drawn, and the physics knows it.
            yield return _game.NextTick();
            yield return _game.NextTick();
            yield return Frames(2);
            float reach = ring + entityManager.GetComponentData<BodyRadius>(enemy).Value;
            Assert.That(DistanceBetween(hero, enemy), Is.GreaterThan(reach), "past the ring");

            yield return PointAtUnit(hero, shot, enemy);
            Shoot("82-far-enemy-aimed-at");

            // The hero alone acts, by the player's click.
            _game.SetDecisions(true);
            _game.SetEnemyDecisions(false);
            Assert.That(container.Resolve<AimedStrike>().TryStrike(ScreenPointOf(enemy)), Is.True, "the click is the aiming's");
            Assert.That(container.Resolve<Aiming>().IsOn, Is.False, "the click named the enemy");
            yield return WaitUntil(() => entityManager.IsComponentEnabled<Swing>(hero) && entityManager.GetComponentData<Swing>(hero).SkillId == shot, "the hero walked up and shoots");
            Time.timeScale = 0f;
            yield return Frames(2);
            // It may still have slid a little in the tick it stopped.
            Assert.That(DistanceBetween(hero, enemy), Is.LessThanOrEqualTo(reach + 0.1f), "where the shot reaches it");
            Shoot("83-walked-up-to-enemy");
        }

        /// <summary>
        /// The hero as a character of the content's first class that starts with a heal for an ally (the healer, Plan 06 M7
        /// Task 6), standing in its starting gear, the camera as close as it goes, its skills on the bar; staged as
        /// <see cref="Areas"/>, so no blow hides it, but with the interface drawn. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator HealerInField()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithAllyHeal, "a class that starts with a heal for an ally");
            ZoomIn();
            yield return StageFight(hero);
            _game.Container.Resolve<Canvas>().enabled = true;
            yield return Frames(3);
            AssertOpenWindows(0);
            Shoot("68-healer");
        }

        /// <summary>
        /// The Cleric of <see cref="HealerInField"/> between two wounded members of its group: a spell growing in front of it,
        /// its heal's light on one of them, then its group heal's, its blessing's, its mana's and that of its healing over time,
        /// each on whom the cast reached. Staged as <see cref="Areas"/>; the hero is put back after, the members are taken away.
        /// </summary>
        [UnityTest]
        public IEnumerator HealerCasts()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithAllyHeal, "a class that starts with a heal for an ally");
            ZoomIn();
            yield return StageFight(hero);
            var members = new[] { LayDeadMember(hero, "Wounded", OnScreen(1.5f, 0.1f)), LayDeadMember(hero, "Other", OnScreen(-1.5f, -0.2f)) };
            foreach (var member in members)
            {
                yield return Raise(member);
            }

            // Their own light has left.
            yield return Step(ClearSeconds);
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            var clips = _game.Container.Resolve<PresentationConfig>().HitEffects;
            var everyone = members.Append(hero).ToArray();

            var heal = FirstSkill(IsAllyHeal, "a heal for an ally");
            int castTicks = CastAt(hero, heal, members[0], follows: false);
            for (int i = 0; i < castTicks / 2; i++)
            {
                yield return _game.NextTick();
            }

            Assert.That(IsDrawn(assets.CastClip(heal)), Is.True, "the spell grows");
            Shoot("154-healer-cast");
            yield return ShootLanding(castTicks - castTicks / 2, clips.Heal, members.Take(1), "155-heal-lands");

            Wound(everyone);
            castTicks = CastAt(hero, FirstSkill(IsGroupHeal, "a heal for the group"), hero, follows: false);
            yield return ShootLanding(castTicks, clips.Heal, everyone, "156-group-heal-lands");

            var blessing = FirstSkill(IsGroupBuff, "a buff for the group whose landing shows");
            var blessed = EffectOf(blessing);
            // It outlasts the stop.
            _restore += () => Drop(hero, blessed);
            castTicks = CastAt(hero, blessing, hero, follows: false);
            yield return ShootLanding(castTicks, assets.LandingClip(blessed), everyone, "157-blessing-lands");

            SetMana(members[0], 0);
            castTicks = CastAt(hero, FirstSkill(IsManaForAlly, "mana for an ally"), members[0], follows: false);
            yield return ShootLanding(castTicks, clips.Mana, members.Take(1), "158-mana-given");

            var renewal = FirstSkill(IsAllyBuff, "a buff for an ally whose landing shows");
            castTicks = CastAt(hero, renewal, members[0], follows: false);
            yield return ShootLanding(castTicks, assets.LandingClip(EffectOf(renewal)), members.Take(1), "160-renewal-lands");
        }

        /// <summary>The Learn tab of the same Cleric that knows only what its class starts with. The hero is put back after.</summary>
        [UnityTest]
        public IEnumerator HealerLearnTab()
        {
            yield return ShootLearnTab(StartsWithAllyHeal, "a class that starts with a heal for an ally", "159-healer-learn");
        }

        /// <summary>The same of the first class that starts with a taunt, the Guardian, then the tab scrolled to its end. The hero is put back after.</summary>
        [UnityTest]
        public IEnumerator GuardianLearnTab()
        {
            yield return ShootLearnTab(StartsWithTaunt, "a class that starts with a taunt", "176-guardian-learn");
            _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SkillsView>().LearnScroll.verticalNormalizedPosition = 0f;
            yield return Frames(2);
            Shoot("176-guardian-learn-end");
        }

        /// <summary>The stats window of the hero as that Guardian, its shield in hand: the rows of its chance to block and of what a block adds.</summary>
        [UnityTest]
        public IEnumerator GuardianStats()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithTaunt, "a class that starts with a taunt");
            // The gear counts in one tick, the roster reads it in the next.
            yield return _game.NextTick();
            yield return _game.NextTick();
            yield return OpenByKey(Key.T);
            yield return Frames(3);
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(WindowId.Stats, hero), Is.True, "the stats window is open");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Stats.StatsView>();
            var stats = _game.World.EntityManager.GetComponentData<FinalStats>(hero).Value;
            foreach (var stat in new[] { StatType.BlockChance, StatType.BlockDefense })
            {
                Assert.That(stats.Get(stat), Is.GreaterThan(0), $"its shield gives {stat}");
                Assert.That(view.Rows, Has.Some.Matches<Pit.UI.Stats.StatRowView>(row => row.Stat == stat && row.gameObject.activeInHierarchy), $"a row for {stat}");
            }

            Shoot("177-stats-block");
        }

        /// <summary>
        /// The same Guardian with its toggle on, staged as <see cref="Hits"/> and as close as the camera goes: with the canvas, for
        /// the effect's icon at the group panel, then without it as its shield takes a part of a blow from the side it faces: the
        /// word, the sparks and the lifted shield, and a moment later; then of a crit; then of two blows of three, while it
        /// strikes one of the three, so a plain number stands beside the blocked ones. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator GuardianBlocks()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithTaunt, "a class that starts with a taunt");
            ZoomIn();
            // Up the road from there: a twig on the ground would look like a part of the shield.
            yield return StageFight(hero, grid => WidestOpenGround(grid) + OnScreen(0f, 3.2f));
            var (skill, effect) = ToggleOf(hero);
            yield return SwitchOn(hero, skill);
            SetMana(hero, 100);
            yield return _game.NextTick();
            _game.Container.Resolve<Canvas>().enabled = true;
            yield return Frames(3);
            var picture = _game.Container.Resolve<ContentAssetIndex>().EffectIcon(effect);
            Assert.That(
                _game.Container.Resolve<GroupPanelView>().GetComponentsInChildren<EffectIconView>(),
                Has.Some.Matches<EffectIconView>(icon => icon.Icon.sprite == picture),
                "the toggle's icon at the group panel");
            Shoot("178-guardian-toggle");

            _game.Container.Resolve<Canvas>().enabled = false;
            Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(hero, out var view), Is.True, "the hero is drawn");
            float front = view!.Facing == Facing.Right ? 1f : -1f;
            int kind = KindWithTrail();
            var enemy = SpawnSturdyEnemies(hero, new[] { (kind, OnScreen(0.8f * front, 0f)) })[0];
            yield return Strike(new[] { (enemy, hero, 7, false) }, blocked: 1);
            AssertBlocks(view, "Block 7");
            ShootClose("179-block", _closeTall, CloseTallRise);
            yield return Step(0.1f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Block), "its shield is still up");
            ShootClose("179-block-later", _closeTall, CloseTallRise);

            yield return Step(ClearSeconds);
            yield return Strike(new[] { (enemy, hero, 14, true) }, blocked: 1);
            AssertBlocks(view, "Block 14");
            ShootClose("179-block-crit", _closeTall, CloseTallRise);

            yield return Step(ClearSeconds);
            var others = SpawnSturdyEnemies(hero, new[] { (kind, OnScreen(0.4f * front, 1.2f)), (kind, OnScreen(0.4f * front, -1.2f)) });
            yield return Strike(new[] { (enemy, hero, 7, false), (others[0], hero, 9, false), (others[1], hero, 12, false), (hero, enemy, 8, false) }, blocked: 2);
            Assert.That(NumbersShown(), Is.SupersetOf(new[] { "Block 7", "Block 9", "12", "8" }), "every blow's number");
            ShootClose("179-block-crowd", _closeTall, CloseTallRise);
            yield return Step(0.1f);
            ShootClose("179-block-crowd-later", _closeTall, CloseTallRise);
        }

        /// <summary>A blocked hit as it should be seen: the shield's move, the sparks, a character's red flash and the word with the number.</summary>
        private void AssertBlocks(UnitView view, string number)
        {
            Assert.That((view.Clip, view.Flash), Is.EqualTo((UnitClip.Block, (FlashKind?)FlashKind.Character)), "its shield moves, and it flashes red");
            Assert.That(IsDrawn(_game.Container.Resolve<PresentationConfig>().HitEffects.BlockSparks.Frames), Is.True, "the sparks");
            Assert.That(NumbersShown(), Has.Member(number), "the word and the number");
        }

        private List<string> NumbersShown()
        {
            return _game.Container.Resolve<PresentationScene>().ViewRoot.GetComponentsInChildren<TextMeshPro>().Select(text => text.text).ToList();
        }

        /// <summary>
        /// A character of the first class that learns to parry, the warrior, with a sword in each hand, staged as
        /// <see cref="GuardianBlocks"/>: to the right and to the left it turns a blow aside where it stands (the crossed swords, the
        /// sparks, the word alone; then the fling), then another as it walks, its swords at its sides. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator WarriorParries()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, LearnsParry, "a class that learns to parry");
            ArmPair(hero);
            ZoomIn();
            yield return StageFight(hero, grid => WidestOpenGround(grid) + OnScreen(0f, 3.2f));
            var entityManager = _game.World.EntityManager;
            Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(hero, out var view), Is.True, "the hero is drawn");
            var middle = entityManager.GetComponentData<LocalTransform>(hero).Position.xy;
            int kind = KindWithTrail();
            foreach (var (way, side, facing) in new[] { (1f, "right", Facing.Right), (-1f, "left", Facing.Left) })
            {
                var step = OnScreen(way * LineStep, 0f);
                _game.Stand(hero, middle - LineSteps * step);
                yield return WalkALine(new List<Entity> { hero }, step);
                // Drawn a tick behind.
                yield return _game.NextTick();
                yield return _game.NextTick();
                yield return Step(ClearSeconds);
                var enemy = SpawnSturdyEnemies(hero, new[] { (kind, OnScreen(0.8f * way, 0f)) })[0];
                yield return Strike(new[] { (enemy, hero, 0, false) }, areParried: true);
                AssertParries(view!, UnitClip.Block, facing);
                ShootClose($"190-parry-{side}", _closeTall, CloseTallRise);
                yield return Step(FlingSeconds);
                Assert.That(view!.Clip, Is.EqualTo(UnitClip.Block), "its swords still move");
                ShootClose($"190-parry-{side}-later", _closeTall, CloseTallRise);

                yield return Step(ClearSeconds);
                _game.Stand(hero, middle - LineSteps * step);
                _game.Stand(enemy, middle - LineSteps * step + OnScreen(0.8f * way, 0f));
                yield return _game.NextTick();
                yield return Step(ClearSeconds);
                yield return WalkALine(new List<Entity> { hero, enemy }, step);
                entityManager.AddComponentData(entityManager.CreateEntity(), new DamageRequest { Target = hero, Source = enemy, IsParried = true });
                foreach (var unit in new[] { hero, enemy })
                {
                    _game.Stand(unit, entityManager.GetComponentData<LocalTransform>(unit).Position.xy + step);
                }

                yield return _game.NextTick();
                yield return Step(BlowSeconds);
                AssertParries(view!, UnitClip.Walk, facing);
                ShootClose($"191-parry-walking-{side}", _closeTall, CloseTallRise);
                yield return Step(ClearSeconds);
                entityManager.DestroyEntity(enemy);
            }
        }

        /// <summary>
        /// The same warrior's blows with a weapon for each, staged as <see cref="Areas"/>: the one with a wound of its own on a
        /// humanoid and on the smallest beast, then the one that cracks the ground under whom it strikes: the cracks, the clods and
        /// the dust over them, and the cracks alone.
        /// </summary>
        [UnityTest]
        public IEnumerator WarriorBlows()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, LearnsParry, "a class that learns to parry");
            ZoomIn();
            yield return StageFight(hero, grid => WidestOpenGround(grid) + OnScreen(0f, 3.2f));
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            var wounding = LearnableWith(hero, skill => assets.HitClip(skill) != null, "a skill with a wound of its own");
            ArmFor(hero, wounding);
            foreach (var (kind, name) in new[] { (KindWithTrail(), "192-wound-on-a-humanoid"), (KindOf("rat"), "192-wound-on-a-rat") })
            {
                var struck = SpawnSturdyEnemies(hero, new[] { (kind, OnScreen(0.65f, 0f)) })[0];
                yield return LandBlow(hero, wounding, struck, () => IsDrawn(assets.HitClip(wounding)));
                ShootClose(name, _closeTall, CloseTallRise);
                yield return Step(ClearSeconds);
                _game.World.EntityManager.DestroyEntity(struck);
            }

            var crushing = LearnableWith(hero, skill => assets.StruckClip(skill) != null, "a skill that cracks the ground");
            ArmFor(hero, crushing);
            var enemy = SpawnSturdyEnemies(hero, new[] { (KindWithTrail(), OnScreen(0.65f, 0f)) })[0];
            yield return LandBlow(hero, crushing, enemy, () => IsDrawn(assets.StruckClip(crushing)));
            ShootClose("193-cracked-ground", _closeTall, CloseTallRise);
            yield return Step(ClodsSeconds);
            ShootClose("193-cracked-ground-later", _closeTall, CloseTallRise);
            yield return Step(CracksSeconds);
            Assert.That(IsDrawn(assets.StruckClip(crushing)), Is.True, "the cracks are still there");
            ShootClose("193-cracked-ground-end", _closeTall, CloseTallRise);
        }

        /// <summary>
        /// The skills window of the same warrior: the Learn tab scrolled to that wounding blow and to the parry, then, all learned and a
        /// sword in each hand, the passive skills, where the icon of the pair is near the parry's, and the tooltips of both; last
        /// its blows with an axe in hand, those of the other weapons dimmed. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator WarriorLearnTab()
        {
            yield return ShootLearnTab(LearnsParry, "a class that learns to parry", "194-warrior-learn");
            var hero = Selected();
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            var wounding = LearnableWith(hero, skill => assets.HitClip(skill) != null, "a skill with a wound of its own");
            var parry = FirstSkill(Parries, "a passive that parries");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SkillsView>();
            foreach (var (skill, name) in new[] { (wounding, "194-warrior-learn-wound"), (parry, "194-warrior-learn-parry") })
            {
                int place = view.Rows.ToList().FindIndex(row => row.gameObject.activeSelf && row.Drawn.Skill == skill);
                Assert.That(place, Is.GreaterThanOrEqualTo(0), $"{name}: listed");
                ScrollToRow(view, place);
                yield return Frames(2);
                yield return Hover(view.Rows[place]);
                Shoot(name);
                Leave(view.Rows[place]);
            }

            var known = _game.World.EntityManager.GetBuffer<KnownSkill>(hero);
            var pair = FirstSkill((ref SkillBlob skill) => skill.PairedWeapons != WeaponType.None, "a passive that allows a pair");
            known.Add(new KnownSkill { SkillId = pair, Level = 1 });
            known.Add(new KnownSkill { SkillId = parry, Level = 1 });
            ArmPair(hero);
            yield return _game.NextTick();
            Click(view.Tabs[(int)SkillTab.Passive]);
            yield return _game.NextTick();
            yield return Frames(3);
            AssertDimmed(SlotOf(view.PassiveGrid, pair), false, "the pair");
            AssertDimmed(SlotOf(view.PassiveGrid, parry), false, "the parry with two swords");
            Shoot("195-pair-and-parry-icons");
            yield return Hover(SlotOf(view.PassiveGrid, parry));
            Shoot("195-parry-tip");
            Leave(SlotOf(view.PassiveGrid, parry));
            yield return Hover(SlotOf(view.PassiveGrid, pair));
            Shoot("195-dual-wield-tip");
            Leave(SlotOf(view.PassiveGrid, pair));

            var blows = TeachBlows(hero, WeaponType.OneHandedAxe);
            ArmWith(hero, WeaponType.OneHandedAxe);
            yield return _game.NextTick();
            // A blow it can't pay for is dimmed too.
            SetMana(hero, 100);
            Click(view.Tabs[(int)SkillTab.Active]);
            yield return _game.NextTick();
            yield return Frames(3);
            var crushing = LearnableWith(hero, skill => assets.StruckClip(skill) != null, "a skill that cracks the ground");
            Assert.That(blows, Has.Member((wounding, true)).And.Member((crushing, false)), "blows of an axe and of another weapon");
            foreach (var (skill, isOfTheAxe) in blows)
            {
                AssertDimmed(SlotOf(view.ActiveGrid, skill), !isOfTheAxe, isOfTheAxe ? "a blow an axe can strike" : "a blow of another weapon");
            }

            Shoot("196-blows-with-an-axe");
        }

        /// <summary>
        /// A setup shortcut: the hero, who knows only what its class starts with (<see cref="ForgetLearned"/>), learns every active
        /// skill of its class that needs a weapon. Those skills and the class's first ones like them, and whether this type is
        /// enough for each.
        /// </summary>
        private List<(ContentId Skill, bool IsOfTheType)> TeachBlows(Entity hero, WeaponType type)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            ref var learnable = ref content.Classes[content.FindClass(entityManager.GetComponentData<Character>(hero).ClassId)].Learnable;
            var known = entityManager.GetBuffer<KnownSkill>(hero);
            for (int i = 0; i < learnable.Length; i++)
            {
                if (IsBlow(ref content.Skills[content.FindSkill(learnable[i].SkillId)]))
                {
                    known.Add(new KnownSkill { SkillId = learnable[i].SkillId, Level = 1 });
                }
            }

            var blows = new List<(ContentId Skill, bool IsOfTheType)>();
            for (int i = 0; i < known.Length; i++)
            {
                ref var skill = ref content.Skills[content.FindSkill(known[i].SkillId)];
                if (IsBlow(ref skill))
                {
                    blows.Add((skill.Id, (skill.Weapons & type) != 0));
                }
            }

            return blows;
        }

        private bool IsBlow(ref SkillBlob skill) => !skill.IsPassive && skill.Weapons != WeaponType.None;

        /// <summary>A parried hit as it should be seen: the sparks and the word, no number; the swords move only on one that stands.</summary>
        private void AssertParries(UnitView view, UnitClip clip, Facing facing)
        {
            Assert.That((view.Clip, view.Facing), Is.EqualTo((clip, facing)));
            Assert.That(IsDrawn(_game.Container.Resolve<PresentationConfig>().HitEffects.ParrySparks), Is.True, "the sparks");
            Assert.That(NumbersShown(), Is.EqualTo(new[] { "Parry" }), "the word alone");
        }

        /// <summary>The user's swing of a skill at one enemy lands by the simulation's rules, and the blow's own clip is drawn, stopped where that shows best.</summary>
        private IEnumerator LandBlow(Entity user, ContentId skill, Entity target, Func<bool> isClipDrawn)
        {
            yield return Land(user, new Swing { SkillId = skill, Target = target }, isClipDrawn);
            yield return Step(OwnClipSeconds);
            Assert.That(isClipDrawn(), Is.True, "the blow's own clip");
        }

        private bool LearnsParry(ref ContentBlob content, ref ClassBlob characterClass)
        {
            return CanLearn(ref characterClass, FirstSkill(Parries, "a passive that parries"));
        }

        private bool Parries(ref SkillBlob skill) => skill.ParryChancePermille > 0;

        /// <summary>The first skill the hero's class can learn that is such a one.</summary>
        private ContentId LearnableWith(Entity hero, Func<ContentId, bool> isWanted, string wanted)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            ref var characterClass = ref content.Classes[content.FindClass(entityManager.GetComponentData<Character>(hero).ClassId)];
            for (int i = 0; i < characterClass.Learnable.Length; i++)
            {
                if (isWanted(characterClass.Learnable[i].SkillId))
                {
                    return characterClass.Learnable[i].SkillId;
                }
            }

            Assert.Fail(wanted);
            return default;
        }

        /// <summary>A setup shortcut, as <see cref="ArmWith"/>: the first one-handed sword by rank in each hand.</summary>
        private void ArmPair(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            var sword = WeaponsOf(WeaponType.OneHandedSword)[0];
            Arm(entityManager.GetBuffer<EquipmentSlot>(hero), sword, sword);
            entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
        }

        /// <summary>
        /// A character with each spear of the content up from the hero, a shield beside every second one, the camera as close as
        /// it goes; all is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator Spears()
        {
            yield return StartInField();
            var hero = Selected();
            Time.timeScale = 0f;
            ZoomIn();
            var spears = WeaponsOf(WeaponType.Spear);
            var shields = WeaponsOf(WeaponType.Shield);
            Assert.That(spears, Has.Count.GreaterThan(1), "spears, one alone and one beside a shield");
            var hands = spears.Select((spear, i) => (spear, i % 2 == 1 ? shields[i / 2 % shields.Count] : default)).ToList();
            var holders = LineUp(hero, hands);
            yield return Frames(3);
            AssertOpenWindows(0);
            for (int i = 0; i < holders.Count; i++)
            {
                Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(holders[i], out var view), Is.True, "the one with the spear is drawn");
                Assert.That(
                    (view!.Renderers[(int)UnitLayer.MainHand].enabled, view.Renderers[(int)UnitLayer.OffHand].enabled),
                    Is.EqualTo((true, !hands[i].Item2.IsNone)),
                    $"its hands, {hands[i]}");
            }

            AssertOnScreen(holders);

            Shoot("180-field-spears");
        }

        /// <summary>
        /// The skills window of the hero as that Guardian with a spear alone in its hands: the tooltip of its toggle, then, among the
        /// passive skills, that of the one that lets a shield stand beside the spear, and near it, dimmed, the one that needs a
        /// shield. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator GuardianSkillTips()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithTaunt, "a class that starts with a taunt");
            ArmWith(hero, WeaponType.Spear);
            yield return _game.NextTick();
            yield return OpenSkills(hero);
            yield return ShootSkillTip(ShownSkills(), ToggleOf(hero).Skill, "Drains ", "181-guardian-toggle-tip");

            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SkillsView>();
            Click(view.Tabs[(int)SkillTab.Passive]);
            yield return Frames(2);
            var beside = FirstSkill(LetsAShieldBeside, "a passive that lets a shield stand beside a weapon");
            var mastery = SlotOf(view.PassiveGrid, FirstSkill(IsShieldPassive, "a passive that needs a shield"));
            AssertDimmed(SlotOf(view.PassiveGrid, beside), false, "the passive that needs nothing");
            AssertDimmed(mastery, true, "the passive that needs a shield, without one");
            yield return Hover(SlotOf(view.PassiveGrid, beside));
            var tip = OnCanvas((RectTransform)_game.Container.Resolve<Tooltip>().transform);
            Assert.That(tip.Overlaps(OnCanvas((RectTransform)mastery.transform)), Is.False, "the tooltip doesn't cover the dimmed one");
            yield return ShootSkillTip(view.PassiveGrid, beside, "A shield fits the off hand beside", "182-guardian-passive-tip");
        }

        /// <summary>
        /// The bar and the group panel of the hero as that Guardian: its toggle on and its buff that needs a shield on it, their
        /// effects' icons side by side at the group panel; then, its mana spent, the toggle asleep on the bar. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator GuardianEffects()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithTaunt, "a class that starts with a taunt");
            yield return _game.NextTick();
            var (skill, effect) = ToggleOf(hero);
            yield return SwitchOn(hero, skill);
            SetMana(hero, 60);
            var wall = EffectOf(FirstSkill(IsShieldBuff, "a buff for its user that needs a shield"));
            _restore += () => Drop(hero, wall);
            var entityManager = _game.World.EntityManager;
            entityManager.AddComponentData(entityManager.CreateEntity(), new ApplyEffectRequest { Target = hero, Source = hero, EffectId = wall, ChancePermille = 1000, Level = 1, PowerPercent = 100 });
            // It lands in one tick, the roster reads it in the next.
            yield return _game.NextTick();
            yield return _game.NextTick();
            yield return Frames(3);
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            var icons = Array.ConvertAll(_game.Container.Resolve<GroupPanelView>().GetComponentsInChildren<EffectIconView>(), icon => icon.Icon.sprite);
            int toggleAt = Array.IndexOf(icons, assets.EffectIcon(effect));
            int wallAt = Array.IndexOf(icons, assets.EffectIcon(wall));
            Assert.That(Mathf.Min(toggleAt, wallAt), Is.GreaterThanOrEqualTo(0), "both effects' icons at the group panel");
            Assert.That(Mathf.Abs(toggleAt - wallAt), Is.EqualTo(1), "side by side");
            Shoot("183-guardian-effects");

            SetMana(hero, 0);
            yield return WaitUntil(() => IsAsleep(hero, skill), "the toggle without mana sleeps");
            SetMana(hero, 15);
            yield return _game.NextTick();
            yield return Frames(3);
            var bar = Object.FindAnyObjectByType<BottomBarView>();
            var slot = bar.Slots[SlotOf(hero, skill)];
            Assert.That((slot.Light.enabled, slot.Light.sprite), Is.EqualTo((true, bar.ToggleAsleep)), "the ring of a sleeping toggle");
            Shoot("184-guardian-toggle-asleep");
        }

        /// <summary>
        /// The inventory of the hero as that Guardian: with a spear alone, the off hand free for a shield; with a shield beside the
        /// spear; then the cards of the two. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator GuardianHands()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithTaunt, "a class that starts with a taunt");
            ArmWith(hero, WeaponType.Spear);
            yield return OpenHands(hero);
            var (mainHand, offHand) = ShownHands();
            Assert.That((mainHand.Item.IsNone, offHand.Item.IsNone, offHand.Slot.Dim.enabled), Is.EqualTo((false, true, false)), "a spear, and room for a shield");
            Shoot("185-inventory-guardian-spear");

            Arm(_game.World.EntityManager.GetBuffer<EquipmentSlot>(hero), WeaponsOf(WeaponType.Spear)[0], WeaponsOf(WeaponType.Shield)[0]);
            _game.World.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            yield return _game.NextTick();
            yield return _game.NextTick();
            // As in ItemCards: stopped time holds the hero still, not the camera.
            Time.timeScale = 0f;
            yield return Frames(3);
            Assert.That((mainHand.Item.IsNone, offHand.Item.IsNone), Is.EqualTo((false, false)), "a spear and a shield");
            Shoot("186-inventory-spear-and-shield");

            var card = _game.Container.Resolve<ItemCard>();
            Click(mainHand.Slot);
            yield return Frames(2);
            Assert.That(card.IsOpen, Is.True, "the spear's card is open");
            card.Box.Description.ForceMeshUpdate();
            Assert.That(card.Box.Description.GetParsedText(), Does.StartWith("Spear").And.Contain("\nRange "), "the kind line names the weapon's type, and how far it reaches");
            Shoot("187-item-card-spear");

            Click(offHand.Slot);
            yield return Frames(2);
            Assert.That(card.IsOpen, Is.True, "the shield's card is open");
            card.Box.Description.ForceMeshUpdate();
            Assert.That(card.Box.Description.GetParsedText(), Does.Contain("\nBlock chance ").And.Contain("\nBlock defense "), "what it blocks with");
            Shoot("188-item-card-shield");
        }

        /// <summary>The inventory of the hero as it is, of a class that holds no shield beside a spear: the spear, darker, in the off hand too. Its hands are put back after.</summary>
        [UnityTest]
        public IEnumerator SpearInBothHands()
        {
            yield return StartInField();
            var hero = Selected();
            Hold(hero, WeaponsOf(WeaponType.Spear)[0]);
            yield return OpenHands(hero);
            var (mainHand, offHand) = ShownHands();
            Assert.That((mainHand.Item.IsNone, offHand.Item.IsNone, offHand.Slot.Dim.enabled), Is.EqualTo((false, true, true)), "the spear takes the off hand too");
            Shoot("189-inventory-spear-in-both-hands");
        }

        /// <summary>Opens the hero's inventory and waits until it shows the gear just put on.</summary>
        private IEnumerator OpenHands(Entity hero)
        {
            yield return OpenByKey(Key.I);
            // The gear counts in one tick, the window reads it in the next.
            yield return _game.NextTick();
            yield return _game.NextTick();
            yield return Frames(3);
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(WindowId.Inventory, hero), Is.True, "the inventory is open");
        }

        /// <summary>The slots of the two hands in the open inventory.</summary>
        private (ItemSlotView MainHand, ItemSlotView OffHand) ShownHands()
        {
            var slots = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Inventory.InventoryView>().Equipment;
            var layout = default(EquipmentLayout);
            return (slots[layout.SlotOf(EquipmentSlotKind.MainHand)], slots[layout.SlotOf(EquipmentSlotKind.OffHand)]);
        }

        /// <summary>
        /// The hero of <see cref="HealerInField"/>: in the skills window the tooltips of its heal, its shot and its resurrection.
        /// The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator HealerSkillTips()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithAllyHeal, "a class that starts with a heal for an ally");
            var (heal, shot, resurrection) = HealerSkillsOf(hero);
            yield return OpenSkills(hero);
            var grid = ShownSkills();
            yield return ShootSkillTip(grid, heal, "of magic attack as health", "69-heal-tip");
            yield return ShootSkillTip(grid, shot, "Magic damage ", "70-holy-bolt-tip");
            yield return ShootSkillTip(grid, resurrection, "Raises a dead member of the group with ", "71-resurrection-tip");
        }

        /// <summary>
        /// The tooltip of the content's first taunt in the skills window of the hero as a character of the first class that starts
        /// with it. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator TauntSkillTip()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithTaunt, "a class that starts with a taunt");
            yield return OpenSkills(hero);
            yield return ShootSkillTip(ShownSkills(), TauntSkill(), "Attacks only the taunter", "72-taunt-tip");
        }

        /// <summary>
        /// The hero of <see cref="HealerInField"/> in its inventory: the card of its weapon, the staff, then those of the content's
        /// first item that raises a dead member and its first one that gives a buff, put into its bag. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator HealerItemCards()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithAllyHeal, "a class that starts with a heal for an ally");
            int scroll = PutInBag(hero, ConsumableTrigger.FallenMember);
            int potion = PutInBag(hero, ConsumableTrigger.EffectMissing);
            yield return OpenByKey(Key.I);
            // The window reads the gear when it opens; a tick and frames let it draw.
            yield return _game.NextTick();
            // As in ItemCards: stopped time holds the hero still, not the camera.
            Time.timeScale = 0f;
            yield return Frames(3);
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(WindowId.Inventory, hero), Is.True, "the inventory is open");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Inventory.InventoryView>();
            var card = _game.Container.Resolve<ItemCard>();

            Click(view.Equipment[default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand)].Slot);
            yield return Frames(2);
            Assert.That(card.IsOpen, Is.True, "the staff's card is open");
            card.Box.Description.ForceMeshUpdate();
            Assert.That(card.Box.Description.GetParsedText(), Does.StartWith("One-handed staff"), "the kind line names the weapon's type");
            Shoot("73-item-card-staff");

            Click(view.Bag[scroll].Slot);
            yield return Frames(2);
            Assert.That(card.IsOpen, Is.True, "the scroll's card is open");
            card.Box.Description.ForceMeshUpdate();
            Assert.That(card.Box.Description.GetParsedText(), Does.Contain("Raises a dead member of the group with "), "what it does");
            Shoot("74-item-card-scroll");

            Click(view.Bag[potion].Slot);
            yield return Frames(2);
            Assert.That(card.IsOpen, Is.True, "the potion's card is open");
            card.Box.Description.ForceMeshUpdate();
            Assert.That(card.Box.Description.GetParsedText(), Does.Contain("\nDuration "), "how long its buff lasts");
            Shoot("118-item-card-potion");
        }

        /// <summary>
        /// The hero as an archer (<see cref="BecomeArcher"/>) in the tick before its shot at an enemy to the right, the bow drawn
        /// full, staged as <see cref="Areas"/> and as close as the camera goes. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator ArcherInFullDraw()
        {
            yield return StartInField();
            var hero = Selected();
            BecomeArcher(hero);
            ArmWith(hero, WeaponType.MagicBow);
            yield return StageFight(hero);
            yield return SwingUpToImpact(hero, ShotsOf(hero).Usable);
            AssertPlays(hero, SwingMotion.Strike);
            Shoot("98-archer-full-draw");
        }

        /// <summary>The hero as the mage of <see cref="MageFireball"/>, its staff raised in the tick before the shot leaves; staged as <see cref="ArcherInFullDraw"/>.</summary>
        [UnityTest]
        public IEnumerator MageInCast()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            yield return StageFight(hero);
            yield return SwingUpToImpact(hero, BurstOf(hero));
            AssertPlays(hero, SwingMotion.Cast);
            Shoot("99-mage-casts");
        }

        /// <summary>The same mage half way through its cast, the spell grown in front of it.</summary>
        [UnityTest]
        public IEnumerator MageInMidCast()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            yield return StageFight(hero);
            yield return SwingUpToImpact(hero, BurstOf(hero), SwingTicks / 2);
            Assert.That(IsDrawn(_game.Container.Resolve<ContentAssetIndex>().CastClip(BurstOf(hero))), Is.True, "the spell");
            Shoot("119-mage-mid-cast");
        }

        /// <summary>
        /// The hero as a character of the class of <see cref="BurstingArrow"/>: its shot that chills on its way to an enemy, staged as
        /// <see cref="ArcherInFullDraw"/>. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator FrostArrow()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, LearnsBurst, "a class that can learn a shot that bursts");
            var frost = TintingShot();
            yield return StageFight(hero);
            yield return SwingUpToImpact(hero, frost);
            for (int i = 0; i < SwingTicks && !IsInTheAir(hero, frost); i++)
            {
                yield return _game.NextTick();
            }

            // On from the hands, where a shot is first drawn.
            yield return Step(BlowSeconds);
            Assert.That(_game.Container.Resolve<ProjectileViews>().Count, Is.EqualTo(1), "the arrow is drawn");
            Assert.That(IsDrawn(_game.Container.Resolve<ContentAssetIndex>().ProjectileClip(frost)), Is.True, "as its own");
            Shoot("120-frost-arrow");
        }

        /// <summary>The skills window of the archer of <see cref="FrostArrow"/>. The hero is put back after.</summary>
        [UnityTest]
        public IEnumerator ArcaneArcherSkills()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, LearnsBurst, "a class that can learn a shot that bursts");
            yield return OpenSkills(hero);
            AssertDimmed(SlotOf(ShownSkills(), TintingShot()), false, "the shot its bow allows");
            Shoot("121-arcane-archer-skills");
        }

        /// <summary>
        /// Beside the hero one enemy that bleeds (<see cref="Bleeding"/>), the drops of one hit falling, and
        /// one with the first effect that tints its holder; staged as <see cref="ArcherInFullDraw"/>.
        /// </summary>
        [UnityTest]
        public IEnumerator BleedingAndFrozen()
        {
            const int MostTicks = 30;
            yield return StartInField();
            var hero = Selected();
            yield return StageFight(hero);
            ZoomIn();
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            var bleeding = Bleeding();
            var frost = FirstEffect(id => assets.HolderTint(id) != Color.white, "an effect that tints its holder");
            int kind = KindWithTrail();
            var enemies = SpawnSturdyEnemies(hero, new[] { (kind, OnScreen(1.3f, 0f)), (kind, OnScreen(-1.3f, 0f)) });
            yield return _game.NextTick();
            var entityManager = _game.World.EntityManager;
            foreach (var (target, effect) in new[] { (enemies[0], bleeding), (enemies[1], frost) })
            {
                entityManager.AddComponentData(entityManager.CreateEntity(), new ApplyEffectRequest { Target = target, Source = hero, EffectId = effect, ChancePermille = 1000, Level = 1, PowerPercent = 100, Attack = 100, MagicAttack = 100 });
            }

            yield return _game.NextTick();
            var drops = assets.TickClip(bleeding);
            for (int i = 0; i < MostTicks && !IsDrawn(drops); i++)
            {
                yield return _game.NextTick();
            }

            yield return Step(DripSeconds);
            Assert.That(IsDrawn(drops), Is.True, "the blood");
            Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(enemies[1], out var view), Is.True, "the frozen one is drawn");
            Assert.That(view!.HolderTint, Is.EqualTo(assets.HolderTint(frost)), "the frost's color");
            Shoot("100-bleeding-and-frozen");
        }

        /// <summary>The shot that an upgrade of the content makes burst, just landed on an enemy with others around it; staged as <see cref="Areas"/>.</summary>
        [UnityTest]
        public IEnumerator Burst()
        {
            yield return StartInField();
            var hero = Selected();
            HoldBow(hero);
            yield return StageFight(hero);
            var (shot, radius) = BurstingShot();
            yield return LandBurst(hero, new Swing { SkillId = shot, ExtraAreaRadius = radius });
            Shoot("58-burst");
        }

        /// <summary>
        /// The hero as a character of the content's first class that starts with a shot of an area of its own (the elemental
        /// mage's Fireball, Plan 06 M6 Task 8), the shot just landed; staged as <see cref="Burst"/>. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator MageFireball()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            yield return StageFight(hero);
            yield return LandBurst(hero, new Swing { SkillId = BurstOf(hero) });
            Shoot("59-mage-fireball");
        }

        /// <summary>
        /// The hero of <see cref="ArcherInFullDraw"/>: the content's first area for a physical bow that no projectile brings (Rain of
        /// arrows, Plan 07 M1), its hits just landed; whether the drawn arrows land with them is for the eye. Staged as
        /// <see cref="Burst"/>. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator RainOfArrows()
        {
            yield return StartInField();
            var hero = Selected();
            BecomeArcher(hero);
            yield return StageFight(hero);
            yield return LandBurst(hero, new Swing { SkillId = FirstSkill(IsBowRain, "an area for a physical bow without a projectile") });
            Shoot("101-rain-of-arrows");
        }

        /// <summary>
        /// The mage of <see cref="MageFireball"/>: its skill for whoever comes near (Ring of frost, Plan 07 M2) just landed among
        /// enemies on all sides, which are tinted by its frost. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator RingOfFrost()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            yield return StageFight(hero);
            ZoomIn();
            var skill = FirstSkill((ref SkillBlob candidate) => candidate.StrikesWhoComesNear, "a skill for whoever comes near");
            var ring = SpawnSturdyEnemies(hero, RingOfEnemies(1.35f));
            yield return LandArea(hero, new Swing { SkillId = skill, Target = ring[0] });
            yield return Step(SpikesSeconds);
            Assert.That(IsDrawn(_game.Container.Resolve<ContentAssetIndex>().AreaClip(skill)), Is.True, "the ring");
            Shoot("122-ring-of-frost");
        }

        /// <summary>
        /// The mage of <see cref="MageFireball"/>, with a two-handed staff, casting the content's first area that a spell brings down
        /// from above (Meteor, Plan 07 M2) at an enemy with others around it: half way through the cast with the circle on the
        /// ground, in the last tick before the impact with the rock over it, and the burst among them. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator Meteor()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            var skill = FirstSkill(IsSpellRain, "a spell's area without a projectile");
            ArmWith(hero, WeaponType.TwoHandedStaff);
            yield return StageFight(hero);
            var pack = SpawnPack(hero);
            // The new ones are drawn, and the physics knows them.
            yield return _game.NextTick();
            yield return _game.NextTick();
            int castTicks = CastAt(hero, skill, pack[0]);
            var spells = _game.Container.Resolve<FallingSpells>();
            for (int i = 0; i < castTicks / 2; i++)
            {
                yield return _game.NextTick();
            }

            Assert.That(spells.TryGetView(hero, out var view) && view.Circle.enabled && !view.Fall.enabled, Is.True, "the circle alone");
            Shoot("124-meteor-cast");

            for (int i = castTicks / 2; i < castTicks; i++)
            {
                yield return _game.NextTick();
            }

            Assert.That(spells.TryGetView(hero, out view) && view.Circle.enabled && view.Fall.enabled, Is.True, "the rock over the circle");
            Shoot("125-meteor-falls");

            yield return _game.NextTick();
            Assert.That(spells.Count, Is.Zero, "both gone at the impact");
            yield return Step(MeteorSeconds);
            Assert.That(IsDrawn(_game.Container.Resolve<ContentAssetIndex>().AreaClip(skill)), Is.True, "the burst");
            Assert.That(pack.All(_game.World.EntityManager.Exists), Is.True, "nobody died");
            Shoot("126-meteor-burst");
        }

        /// <summary>
        /// The mage of <see cref="MageFireball"/> with the content's first buff that launches by itself (Ice spikes, Plan 07 M2): its
        /// shots waiting over the head of the hurt mage, one on its way to an enemy that fights it, and its hit. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator IceSpikes()
        {
            const int MostTicks = 20;
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            var (_, buff, shot) = LaunchingBuff();
            yield return StageFight(hero);
            ZoomIn();
            var entityManager = _game.World.EntityManager;
            entityManager.AddComponentData(entityManager.CreateEntity(), new ApplyEffectRequest { Target = hero, Source = hero, EffectId = buff, ChancePermille = 1000, Level = 1, PowerPercent = 100 });
            // It outlasts the stop.
            _restore += () => Drop(hero, buff);
            // Hurt, so that its health bar is there with them.
            _restore += () => entityManager.SetComponentData(hero, new Health { Current = MaxHpOf(hero) });
            entityManager.SetComponentData(hero, new Health { Current = MaxHpOf(hero) / 2 });
            yield return _game.NextTick();
            yield return Step(ClearSeconds);
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            var waiting = assets.WaitingShots(buff)!;
            Assert.That(waiting.Select(one => IsDrawn(one.Clip)), Is.All.True, "each waits over the head");
            Shoot("127-ice-spikes-wait");

            var enemy = SpawnSturdyEnemies(hero, new[] { (KindWithTrail(), OnScreen(2.6f, 0f)) })[0];
            yield return _game.NextTick();
            entityManager.SetComponentData(enemy, new EnemyTarget { Value = hero });
            for (int i = 0; i < MostTicks && !IsInTheAir(hero, shot); i++)
            {
                yield return _game.NextTick();
            }

            // On from over the head, where it is first drawn.
            yield return Step(BlowSeconds);
            Assert.That(IsDrawn(assets.ProjectileClip(shot)), Is.True, "one flies");
            Shoot("128-ice-spike-flies");

            for (int i = 0; i < MostTicks && !IsDrawn(assets.HitClip(shot)); i++)
            {
                yield return _game.NextTick();
            }

            Assert.That(IsDrawn(assets.HitClip(shot)), Is.True, "the hit");
            Shoot("129-ice-spike-hits");
        }

        /// <summary>
        /// The skills window of the same mage: the tooltip of that buff, then that of its shot that bursts, which has room neither above
        /// nor below its icon and stands beside it. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator IceSpikesTip()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            var (skill, _, _) = LaunchingBuff();
            yield return OpenSkills(hero);
            var grid = ShownSkills();
            yield return ShootSkillTip(grid, skill, "at enemies within", "130-ice-spikes-tip");

            // On a low canvas, its icon half way up, the tallest text fits on neither side of it.
            _screen!.Show(LowCanvasScale);
            var slot = SlotOf(grid, BurstOf(hero));
            var window = (RectTransform)_game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<WindowView>().transform;
            var place = window.anchoredPosition;
            _restore += () => window.anchoredPosition = place;
            yield return Frames(2);
            window.anchoredPosition -= new Vector2(0f, OnCanvas((RectTransform)slot.transform).center.y);
            yield return Hover(slot);
            var tip = OnCanvas((RectTransform)_game.Container.Resolve<Tooltip>().transform);
            var icon = OnCanvas((RectTransform)slot.transform);
            Assert.That(tip.xMin, Is.GreaterThan(icon.xMax), $"the tooltip {tip} beside its icon {icon}");
            Shoot("131-tip-beside-its-icon");
            Leave(slot);
        }

        /// <summary>
        /// Beside the hero an enemy that burns, the flames of one hit on it: the effect an upgrade adds to its skill (Ignite, Plan 07
        /// M2); staged as <see cref="BleedingAndFrozen"/>.
        /// </summary>
        [UnityTest]
        public IEnumerator Burning()
        {
            const int MostTicks = 30;
            yield return StartInField();
            var hero = Selected();
            yield return StageFight(hero);
            ZoomIn();
            var burning = ExtraEffect();
            var enemy = SpawnSturdyEnemies(hero, new[] { (KindWithTrail(), OnScreen(1.3f, 0f)) })[0];
            yield return _game.NextTick();
            var entityManager = _game.World.EntityManager;
            entityManager.AddComponentData(entityManager.CreateEntity(), new ApplyEffectRequest { Target = enemy, Source = hero, EffectId = burning, ChancePermille = 1000, Level = 1, PowerPercent = 100, Attack = 100, MagicAttack = 100 });
            yield return _game.NextTick();
            var flames = _game.Container.Resolve<ContentAssetIndex>().TickClip(burning);
            for (int i = 0; i < MostTicks && !IsDrawn(flames); i++)
            {
                yield return _game.NextTick();
            }

            yield return Step(DripSeconds);
            Assert.That(IsDrawn(flames), Is.True, "the flames");
            Shoot("123-burning");
        }

        /// <summary>
        /// The hero as a character of the content's first class that can learn a shot of an area of its own (the arcane archer's
        /// Bursting arrow, Plan 07 M1), the shot just landed; staged as <see cref="Burst"/>. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator BurstingArrow()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, LearnsBurst, "a class that can learn a shot that bursts");
            yield return StageFight(hero);
            yield return LandBurst(hero, new Swing { SkillId = BurstOf(hero) });
            Shoot("102-bursting-arrow");
        }

        /// <summary>
        /// The hero of <see cref="ArcherInFullDraw"/>: in the skills window the tooltip of its shot that leaves damage over time
        /// (Serrated arrow, Plan 07 M1). The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator SerratedArrowTip()
        {
            yield return StartInField();
            var hero = Selected();
            BecomeArcher(hero);
            var shot = OverTimeShotOf(hero);
            yield return OpenSkills(hero);
            yield return ShootSkillTip(ShownSkills(), shot, "% per second", "103-serrated-arrow-tip");
        }

        /// <summary>
        /// The hero as a character of the content's first class with a cone, aiming it to the right with enemies around; nothing
        /// is used. Staged as <see cref="Areas"/>.
        /// </summary>
        [UnityTest]
        public IEnumerator AimCone()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, HasCone, "a class with a cone");
            var cone = SkillWith(SkillTarget.EnemiesInCone);
            // The class may start without a weapon.
            ArmFor(hero, cone);
            yield return StageFight(hero);
            yield return Aim(hero, cone, OnScreen(1.2f, 0.4f), RingOfEnemies(1.7f), isBlocked: false);
            Shoot("60-aim-cone");
        }

        /// <summary>The hero of <see cref="MageFireball"/> aiming that shot at a place among enemies; nothing is used.</summary>
        [UnityTest]
        public IEnumerator AimCircle()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            yield return StageFight(hero);
            yield return Aim(hero, BurstOf(hero), OnScreen(1.6f, 0f), RingOfEnemies(1.7f), isBlocked: false);
            Shoot("61-aim-circle");
        }

        /// <summary>That hero aiming the shot at an enemy past its ring, in the open: the circle is at the cursor. Nothing is used.</summary>
        [UnityTest]
        public IEnumerator AimPastRange()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            var shot = BurstOf(hero);
            // The first whole step to the right on the screen that is past the range.
            int steps = (int)(RangeOf(shot) / math.length(OnScreen(1f, 0f))) + 1;
            yield return StageFight(hero, grid => BeforeOpenGround(grid, steps));
            var far = OnScreen(steps, 0f);
            yield return Aim(hero, shot, far, new[] { (0, far) }, isBlocked: false);
            Assert.That(_game.Container.Resolve<AimedPlaceReader>().TryRead(out var place), Is.True);
            Assert.That(math.distance(place.User, place.Center), Is.GreaterThan(place.Range), "past the ring");
            Shoot("85-aim-past-range");
        }

        /// <summary>That hero aiming the shot at an enemy with a wall, a tree or a rock before it, so the shape is red; nothing is used.</summary>
        [UnityTest]
        public IEnumerator AimBlocked()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            yield return StageFight(hero, BeforeAWall);
            // Three cells to the right on the screen, the blocked one between.
            var behind = OnScreen(3f, 0f);
            yield return Aim(hero, BurstOf(hero), behind, new[] { (0, behind) }, isBlocked: true);
            Shoot("62-aim-blocked");
        }

        /// <summary>
        /// The hero as an archer (<see cref="BecomeArcher"/>), who knows the upgrade that makes a shot burst: the shot's tooltip in
        /// the skills window counts it. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator UpgradedSkill()
        {
            yield return StartInField();
            var hero = Selected();
            BecomeArcher(hero);
            var (shot, _) = BurstingShot();
            yield return OpenSkills(hero);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SkillsView>();
            yield return Hover(SlotOf(view.ActiveGrid, shot));
            Assert.That(_game.Container.Resolve<Tooltip>().Description.GetParsedText(), Does.Contain("Hits every enemy within "), "the upgrade is counted in");
            Shoot("63-upgraded-skill-tip");
        }

        /// <summary>The shot of <see cref="MageFireball"/> in the skills window: its tooltip says how long it is cast. The hero is put back after.</summary>
        [UnityTest]
        public IEnumerator FireballTip()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            yield return OpenSkills(hero);
            yield return ShootSkillTip(ShownSkills(), BurstOf(hero), "\nCast ", "138-fireball-tip");
        }

        /// <summary>The hero of <see cref="MageFireball"/> in its group's page of the groups window: its level and class in the row. The hero is put back after.</summary>
        [UnityTest]
        public IEnumerator GroupsClass()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            yield return OpenByKey(Key.G);
            yield return _game.NextTick();
            yield return Frames(3);
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(WindowId.Groups, Entity.Null), Is.True, "the groups window is open");
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Groups.GroupsWindowView>();
            Pit.UI.Groups.GroupTileView? tile = null;
            foreach (var made in view.Tiles)
            {
                tile = made.gameObject.activeSelf && made.Group == _group ? made : tile;
            }

            Assert.That(tile, Is.Not.Null, "its group has a tile");
            tile!.Control.onClick.Invoke();
            yield return Frames(3);
            string className = _game.Container.Resolve<ContentAssetIndex>().ClassName(_game.World.EntityManager.GetComponentData<Character>(hero).ClassId);
            Assert.That(
                view.Settings.Members.Rows,
                Has.Some.Matches<Pit.UI.Groups.CharacterRowView>(row => row.gameObject.activeInHierarchy && row.Drawn.Character == hero && row.Class.text.EndsWith(className, StringComparison.Ordinal)),
                "the hero's row says its class");
            Shoot("64-groups-class");
        }

        /// <summary>A character with each weapon of the content that shoots (the bows) up from the hero, the camera as close as it goes; all is put back after.</summary>
        [UnityTest]
        public IEnumerator Bows()
        {
            yield return StartInField();
            var hero = Selected();
            Time.timeScale = 0f;
            ZoomIn();
            var archers = LineUpArchers(hero);
            yield return Frames(3);
            AssertOpenWindows(0);
            foreach (var archer in archers)
            {
                Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(archer, out var view), Is.True, "the archer is drawn");
                Assert.That(view!.Renderers[(int)UnitLayer.MainHand].enabled, Is.True, "with its bow");
            }

            AssertOnScreen(archers);

            Shoot("38-field-bows");
        }

        /// <summary>
        /// The hero's own shot just loosed, and arrows on their way from the characters with bows to one of every enemy, the
        /// camera as close as it goes: whether an arrow leaves the hands, points along its way and reads against the ground.
        /// All is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator Arrows()
        {
            yield return StartInField();
            var hero = Selected();
            HoldBow(hero);
            ZoomIn();
            var arrows = _game.Container.Resolve<ProjectileViews>();
            yield return WaitUntil(() => arrows.Count > 0, "an arrow is in the air");
            Time.timeScale = 0f;
            int own = arrows.Count;
            var targets = LineUpEnemies(hero);
            var archers = LineUpArchers(hero);
            LooseArrows(archers, targets);
            yield return Frames(3);
            AssertOnScreen(archers);
            AssertOpenWindows(0);
            Assert.That(arrows.Count, Is.GreaterThanOrEqualTo(own + targets.Count), "every arrow is drawn");
            Shoot("39-field-arrows");
        }

        /// <summary>
        /// The hero as an archer (<see cref="BecomeArcher"/>), a magic bow in its hands: in the skills window the shot any bow
        /// allows is lit, with the range the character has, and one tied to a physical bow is dimmed, with the bow it needs in
        /// the warning color. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator ArcherSkills()
        {
            yield return StartInField();
            var hero = Selected();
            BecomeArcher(hero);
            ArmWith(hero, WeaponType.MagicBow);
            var (usable, unusable) = ShotsOf(hero);
            yield return OpenSkills(hero);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SkillsView>();
            var lit = SlotOf(view.ActiveGrid, usable);
            var dimmed = SlotOf(view.ActiveGrid, unusable);
            AssertDimmed(lit, false, "the shot its bow allows");
            AssertDimmed(dimmed, true, "the shot tied to another bow");

            yield return Hover(lit);
            Assert.That(_game.Container.Resolve<Tooltip>().Description.GetParsedText(), Does.Contain("\nRange "));
            Shoot("40-archer-shot");
            Leave(lit);

            yield return Hover(dimmed);
            string unmetNeed = default(ColorTag).Of(_game.Container.Resolve<UiConfig>().WarningColor) + "Weapon: ";
            Assert.That(_game.Container.Resolve<Tooltip>().Description.text, Does.Contain(unmetNeed));
            Shoot("41-archer-shot-unusable");
        }

        /// <summary>
        /// The same hero in a fight, the camera as close as it goes: by hand it shoots the toughest of one of every enemy, first
        /// with the shot its magic bow allows, then, with the bow the other shot needs in its hands, with that one. By hand
        /// and at enemies of its own, which stand still, so the field's stay for the later stops: a shooter never walks on to
        /// new ones. All is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator ArcherInField()
        {
            yield return StartInField();
            var hero = Selected();
            BecomeArcher(hero);
            ArmWith(hero, WeaponType.MagicBow);
            ZoomIn();
            var (usable, unusable) = ShotsOf(hero);
            var target = Toughest(LineUpEnemies(hero));
            var sender = _game.Container.Resolve<ISimCommandSender>();
            var characterOrders = _game.Container.Resolve<ICharacterCommandSender>();
            sender.SetControlMode(hero, ControlMode.Manual);
            characterOrders.SetAutoAttack(hero, false);
            _game.SetEnemyDecisions(false);
            _restore += () =>
            {
                characterOrders.SetAutoAttack(hero, true);
                sender.SetControlMode(hero, ControlMode.Auto);
                _game.SetEnemyDecisions(true);
            };
            yield return _game.NextTick();
            // It outlives both shots and the plain ones between: a shot whose target dies is broken off. After its first tick,
            // which cuts its health to its maximum.
            _game.World.EntityManager.SetComponentData(target, new Health { Current = 1_000_000 * StatRules.Point });
            sender.OrderAttack(hero, target);
            // A tick before the shot, as a player's two clicks: an order of the same tick counts as the later one, and the shot would
            // be refused with a tree in its line instead of walking round it (UseWalk.Forbidden).
            yield return _game.NextTick();
            yield return ShootOnItsWay(hero, usable, target, "42-field-archer");

            ArmFor(hero, unusable);
            yield return _game.NextTick();
            yield return ShootOnItsWay(hero, unusable, target, "43-field-archer-other-bow");
        }

        /// <summary>
        /// The hero before the nearest enemy that shoots, where it lives, among those that live around it (the bandits' camp,
        /// Plan 06 M5 Task 7), the camera as close as it goes: the enemy with its bow drawn, then its arrow on its way. Only the
        /// enemies decide. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator EnemyArcher()
        {
            yield return StartInField();
            var hero = Selected();
            var (shooter, shot) = NearestShooter(hero);
            _game.SetDecisions(false);
            StandBefore(hero, shooter);
            ZoomIn();
            yield return Play(SettleSeconds * 3f);

            var look = _game.Container.Resolve<UnitLooks>().ForEnemy(_game.World.EntityManager.GetComponentData<EnemyUnit>(shooter).DefinitionId, shooter.Index);
            var strike = look.SwingOf(SwingMotion.Strike)!;
            var drawn = strike.Clip.Frames[strike.HitFrames[0] - 1];
            var views = _game.Container.Resolve<UnitViews>();
            _game.SetEnemyDecisions(true);
            yield return WaitUntil(() => views.TryGetView(shooter, out var view) && view.Renderers[(int)UnitLayer.Body].sprite == drawn, "the bow is drawn");
            Time.timeScale = 0f;
            yield return Frames(2);
            AssertOpenWindows(0);
            Shoot("45-field-enemy-archer-draws");

            yield return WaitUntil(() => IsInTheAir(shooter, shot), "the shot is in the air");
            Time.timeScale = 0f;
            yield return _game.NextTick();
            yield return Frames(2);
            Assert.That(_game.Container.Resolve<ProjectileViews>().Count, Is.GreaterThan(0), "the arrow is drawn");
            Shoot("46-field-enemy-archer-arrow");
        }

        /// <summary>
        /// The field's edges (visual pass M3), without the canvas: the bottom corner with the road that leaves the map, at the
        /// default zoom; the left, the right and the top corner, whose arcs only MaxZoom shows whole; and the straight stretch of
        /// the far left side, a quarter of the way along it, at the default zoom again. The places come from the map's size and
        /// outline, and one entry of the field does for all.
        /// </summary>
        [UnityTest]
        public IEnumerator FieldEdges()
        {
            yield return StartInField();
            HideCanvas();
            // Nobody dies far off the pictures.
            FreezeDecisions();
            var config = _game.Container.Resolve<PresentationConfig>();
            float2 size = _game.Container.Resolve<WatchedLocation>().Size;
            var outline = _game.Outline();
            yield return ShootEdge("47-field-near-corner", config.DefaultZoom, outline.Clamp(float2.zero), RoadCells());
            yield return ShootEdge("48-field-left-corner", config.MaxZoom, outline.Clamp(new float2(0f, size.y)));
            yield return ShootEdge("49-field-right-corner", config.MaxZoom, outline.Clamp(new float2(size.x, 0f)));
            yield return ShootEdge("50-field-far-corner", config.MaxZoom, outline.Clamp(size));
            // Ten cells into the map, so the forest's line on it is on the screen too.
            yield return ShootEdge("51-field-far-left-side", config.DefaultZoom, new float2(size.x / 4f, size.y - 10f));
        }

        /// <summary>
        /// The hero and an enemy beside it deep behind the trees of the field's low side, where most props stand over them, the
        /// forest past the map's among them: only the real renderer shows whether the trees are drawn over the units, and
        /// see-through. The hero is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator FieldBehindTrees()
        {
            yield return StartInField();
            HideCanvas();
            FreezeDecisions();
            var hero = Selected();
            var entityManager = _game.World.EntityManager;
            var before = entityManager.GetComponentData<LocalTransform>(hero).Position.xy;
            _restore += () =>
            {
                if (entityManager.HasComponent<LocalTransform>(hero))
                {
                    _game.Stand(hero, before);
                }
            };
            var beside = OnScreen(0.8f, 0f);
            var place = MostCoveredByLowSide(hero, beside);
            _game.Stand(hero, _game.Container.Resolve<WatchedLocation>().Origin + place);
            var enemy = SpawnEnemies(hero, new[] { (KindWithTrail(), beside) })[0];
            yield return _game.NextTick();
            yield return LookAt(_game.Container.Resolve<PresentationConfig>().DefaultZoom, place);

            AssertOpenWindows(0);
            AssertBehindTrees(hero, "the hero");
            AssertBehindTrees(enemy, "the enemy");
            Shoot("52-field-behind-trees");
        }

        /// <summary>The village's edges (visual pass M3), without the canvas: its gate, where the road leaves into the dark, and its left corner.</summary>
        [UnityTest]
        public IEnumerator VillageEdges()
        {
            yield return StartInVillage();
            HideCanvas();
            float zoom = _game.Container.Resolve<PresentationConfig>().DefaultZoom;
            float2 size = _game.Container.Resolve<WatchedLocation>().Size;
            var road = RoadCells();
            yield return ShootEdge("53-village-gate", zoom, road[0], road);
            yield return ShootEdge("54-village-left-corner", zoom, _game.Outline().Clamp(new float2(0f, size.y)));
        }

        /// <summary>
        /// The whole of the first location that ends in walls (the cellar), without the canvas, with the enemies that live in
        /// it, who stand still. The group goes there through the hub; the tear-down recalls it, so the next stop finds it in the
        /// hub and enters the field again.
        /// </summary>
        [UnityTest]
        public IEnumerator WalledLocation()
        {
            yield return StartInField();
            HideCanvas();
            FreezeDecisions();
            var watched = _game.Container.Resolve<WatchedLocation>();
            var walled = FirstWalled();
            yield return EnterLocation(walled);
            yield return WaitUntil(() => HasEnemies(watched.Index), "its enemies stand in it");
            yield return _game.NextTick();
            float2 size = watched.Size;
            yield return LookAt(_game.Container.Resolve<PresentationConfig>().DefaultZoom, size / 2f);

            AssertOpenWindows(0);
            var view = View();
            foreach (var corner in new[] { float2.zero, new float2(size.x, 0f), new float2(0f, size.y), size })
            {
                // The corner pieces stand on the cell past it.
                var past = math.select(new float2(-1f), size + 1f, corner > 0f);
                Assert.That(view.Shows(past), Is.True, $"the walls' corner at {past} is on the screen");
            }

            var entityManager = _game.World.EntityManager;
            var units = _game.Living(watched.Index);
            Assert.That(_game.Container.Resolve<ContentAssetIndex>().TryGetLocation(walled, out var asset), Is.True);
            foreach (var zone in asset!.SpawnZones)
            {
                var kind = new ContentId(zone.Enemy!.name);
                Assert.That(Array.Exists(units, unit => entityManager.HasComponent<EnemyUnit>(unit) && entityManager.GetComponentData<EnemyUnit>(unit).DefinitionId == kind), Is.True, $"{zone.Enemy.name} lives in it");
            }

            foreach (var unit in units)
            {
                Assert.That(view.Shows(entityManager.GetComponentData<LocalTransform>(unit).Position.xy - watched.Origin), Is.True, "every unit in it is on the screen");
                Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(unit, out _), Is.True, "and drawn");
            }

            Shoot("55-walled-location");
        }

        /// <summary>The main menu, reached by leaving the game, then its page of slots: the game's own, others beside it and the last one free. The tear-down goes back to slot 1.</summary>
        [UnityTest]
        public IEnumerator MainMenu()
        {
            yield return StartInField();
            FillSlots();
            yield return LeaveToMenu();
            var menu = Object.FindAnyObjectByType<MenuView>();
            Assert.That((menu.Main.gameObject.activeSelf, menu.Continue.interactable), Is.EqualTo((true, true)), "the first page, with a game to continue");
            ShootMenu("132-menu");

            menu.NewGame.onClick.Invoke();
            yield return Frames(3);
            Assert.That(menu.Slots.gameObject.activeSelf, Is.True, "the page of slots");
            for (int i = 0; i < menu.Rows.Count; i++)
            {
                Assert.That(menu.Rows[i].Continue.gameObject.activeSelf, Is.EqualTo(i < menu.Rows.Count - 1), $"slot {i + 1}: all are taken but the last");
            }

            ShootMenu("133-menu-slots");
        }

        /// <summary>The creation screen of a new game, begun from the menu in its last slot. The tear-down leaves it before anybody is made, so nothing is saved.</summary>
        [UnityTest]
        public IEnumerator NewGame()
        {
            yield return StartInField();
            yield return LeaveToMenu();
            // It goes with the menu.
            _screen!.Dispose();
            _screen = null;
            var menu = Object.FindAnyObjectByType<MenuView>();
            menu.NewGame.onClick.Invoke();
            var slot = menu.Rows[menu.Rows.Count - 1];
            Assert.That(slot.Continue.gameObject.activeSelf, Is.False, "the last slot is free");
            slot.NewGame.onClick.Invoke();
            yield return _scenes.UntilInGame();
            var screen = _game.Container.Resolve<NewGameScreen>();
            yield return WaitUntil(() => screen.IsOpen, "the creation screen is open");
            ShowOnCamera();
            yield return Frames(5);
            Assert.That(screen.View!.Cards, Is.Not.Empty, "classes to choose from");
            Shoot("134-new-game");
        }

        /// <summary>Where the training begins, zoomed out: the whole camp of who gives it, without the canvas, everybody at a post in it drawn.</summary>
        [UnityTest]
        public IEnumerator Camp()
        {
            const float CampRadius = 12f;
            yield return StartInField();
            HideCanvas();
            FreezeDecisions();
            var (_, giver, location) = FirstTraining();
            yield return EnterLocation(location);
            var people = new List<VisibleNpc>();
            foreach (var npc in _game.Container.Resolve<NpcViews>().Visible)
            {
                if (math.distance(npc.LocalPosition, NpcOf(giver).LocalPosition) < CampRadius)
                {
                    people.Add(npc);
                }
            }

            Assert.That(people, Has.Count.GreaterThan(1), "it doesn't stand alone");
            Assert.That(people, Has.Count.EqualTo(NpcsAround(giver, CampRadius)), "nobody of the camp is left out");
            var middle = float2.zero;
            people.ForEach(npc => middle += npc.LocalPosition / people.Count);
            yield return LookAt(_game.Container.Resolve<PresentationConfig>().MaxZoom, middle);

            AssertOpenWindows(0);
            var view = View();
            Assert.That(people, Has.All.Matches<VisibleNpc>(npc => view.Shows(npc.LocalPosition) && npc.View.Root.activeInHierarchy), "its people are on the screen");
            Shoot("135-camp");
        }

        /// <summary>
        /// The conversation with who gives the training, while its first quest is the one taken: the quest plate stands beside the
        /// window. The quest log and the hero's orders are put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator Conversation()
        {
            yield return StartInField();
            var (quest, giver, location) = FirstTraining();
            yield return EnterLocation(location);
            TakeAlone(quest);
            yield return TalkTo(giver);
            // A hidden one is inactive, so not found.
            Assert.That(Object.FindAnyObjectByType<QuestPlateView>(), Is.Not.Null, "the quest plate is shown");
            yield return ShootWindow(WindowId.Npc, Entity.Null, "136-conversation");
        }

        /// <summary>
        /// Marta's window over her farmyard, the training behind the player: the first quest she offers, with Take. The quest
        /// log and the hero's orders are put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator MartaOffers()
        {
            var marta = new ContentId("marta");
            yield return StartInField();
            yield return EnterLocation(new ContentId("fields"));
            LeaveTrainingBehind();
            yield return TalkTo(marta);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Npc.NpcView>();
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            Assert.That(view.Frame.Title.text, Is.EqualTo(assets.NpcName(marta)), "her window");
            Assert.That(view.QuestName.text, Is.EqualTo(assets.QuestName(new ContentId("nobodys_dogs"))), "her first quest");
            Assert.That(view.Take.gameObject.activeInHierarchy, Is.True, "it can be taken");
            Assert.That(view.Scroll.content.GetComponentsInChildren<TMPro.TMP_Text>().Count(text => text.name == "Objective"), Is.EqualTo(1), "what it asks");
            Assert.That(View().Shows(NpcOf(marta).LocalPosition), Is.True, "she is on the screen");
            yield return ShootWindow(WindowId.Npc, Entity.Null, "151-marta-offers");
        }

        /// <summary>The hero, under manual control, is put before the NPC and sent to it, until its window is open. The tear-down gives the hero back to itself.</summary>
        private IEnumerator TalkTo(ContentId giver)
        {
            var entityManager = _game.World.EntityManager;
            var sender = _game.Container.Resolve<ISimCommandSender>();
            var hero = entityManager.GetBuffer<GroupMemberEntry>(_group, true)[0].Character;
            sender.SetControlMode(hero, ControlMode.Manual);
            _restore += () => sender.SetControlMode(hero, ControlMode.Auto);
            var npc = NpcOf(giver);
            _game.Stand(hero, _game.Container.Resolve<WatchedLocation>().Origin + npc.LocalPosition + (1.5f * entityManager.GetComponentData<Npc>(npc.Entity).Faces));
            yield return _game.NextTick();
            yield return Play(SettleSeconds);

            sender.OrderApproach(hero, npc.Entity);
            var windows = _game.Container.Resolve<WindowStack>();
            yield return WaitUntil(() => windows.IsOpen(WindowId.Npc), "the conversation is open");
        }

        /// <summary>The way down into the first location that ends in walls, from where the training begins: the ruins with the mark over their door, without the canvas.</summary>
        [UnityTest]
        public IEnumerator Ruins()
        {
            yield return StartInField();
            HideCanvas();
            FreezeDecisions();
            yield return EnterLocation(FirstTraining().Location);
            var walled = FirstWalled();
            VisiblePassage? door = null;
            foreach (var passage in _game.Container.Resolve<PassageMarks>().Visible)
            {
                door = passage.Target == walled ? passage : door;
            }

            Assert.That(door, Is.Not.Null, "a way into the walled location");
            yield return LookAt(_game.Container.Resolve<PresentationConfig>().DefaultZoom, door!.Value.LocalPosition);

            AssertOpenWindows(0);
            Assert.That(View().Shows(door.Value.LocalPosition), Is.True, "the door is on the screen");
            Assert.That(door.Value.View.Root.activeInHierarchy, Is.True, "and its mark is drawn");
            Shoot("137-ruins-door");
        }

        /// <summary>
        /// The fields as they are, nobody deciding, without the canvas: the entry with the young boars nearest to it, the dog pack
        /// nearest to its empty farm, and Marta in her farmyard.
        /// </summary>
        [UnityTest]
        public IEnumerator Fields()
        {
            yield return StartInFields();
            HideCanvas();
            float zoom = _game.Container.Resolve<PresentationConfig>().DefaultZoom;
            yield return WaitUntil(() => PlacesOf(YoungBoar).Count > 0 && PlacesOf(WildDog).Count > 0, "the beasts stand in the fields");
            var view = View();

            var hero = _game.World.EntityManager.GetComponentData<LocalTransform>(Selected()).Position.xy - _game.Container.Resolve<WatchedLocation>().Origin;
            var nearest = PlacesOf(YoungBoar).OrderBy(place => math.distancesq(place, hero)).First();
            yield return LookAtBuilt(zoom, (hero + nearest) / 2f);
            Assert.That(view.Shows(hero) && view.Shows(nearest), Is.True, "the group at the entry and a young boar are on the screen");
            Shoot("139-fields-entry");

            var farms = CellsOfWalls("empty_");
            var (dog, farm) = Closest(PlacesOf(WildDog), farms);
            yield return LookAtBuilt(zoom, (dog + farm) / 2f);
            Assert.That(PlacesOf(WildDog).Count(place => view.Shows(place)), Is.GreaterThan(1), "a pack is on the screen");
            Assert.That(view.Shows(farm), Is.True, "at the empty farm");
            Shoot("142-fields-dogs");

            var marta = NpcOf(new ContentId("marta"));
            yield return LookAtBuilt(zoom, marta.LocalPosition);
            Assert.That(view.Shows(marta.LocalPosition) && marta.View.Root.activeInHierarchy, Is.True, "Marta is on the screen");
            AssertOpenWindows(0);
            Shoot("143-fields-marta");
        }

        /// <summary>
        /// The old forest as it is, nobody deciding, without the canvas: the entry with its first wolves, a looters' camp at its fire,
        /// a spider by its web, a bear, Hask on his clearing among the stumps and the den's rocks with the mark over their mouth,
        /// then with the canvas and the pointer on that mouth, whose tooltip counts the group's keys.
        /// </summary>
        [UnityTest]
        public IEnumerator OldForest()
        {
            yield return StartInField();
            FreezeDecisions();
            yield return EnterLocation(new ContentId("old_forest"));
            HideCanvas();
            float zoom = _game.Container.Resolve<PresentationConfig>().DefaultZoom;
            yield return WaitUntil(() => new[] { Wolf, Spider, Looter, Bear }.All(enemy => PlacesOf(enemy).Count > 0), "the enemies stand in the forest");
            var view = View();

            var hero = _game.World.EntityManager.GetComponentData<LocalTransform>(Selected()).Position.xy - _game.Container.Resolve<WatchedLocation>().Origin;
            var wolf = PlacesOf(Wolf).OrderBy(place => math.distancesq(place, hero)).First();
            yield return LookAtBuilt(zoom, (hero + wolf) / 2f);
            Assert.That(view.Shows(hero) && view.Shows(wolf), Is.True, "the group at the entry and a wolf are on the screen");
            Shoot("190-forest-entry");

            var fire = CellsOfWalls("campfire_").First();
            yield return LookAtBuilt(zoom, fire);
            Assert.That(PlacesOf(Looter).Count(place => view.Shows(place)), Is.GreaterThan(1), "looters are on the screen");
            Assert.That(view.Shows(fire), Is.True, "at their fire");
            Shoot("191-forest-looters");

            var (spider, tree) = Closest(PlacesOf(Spider), CellsOfWalls("beech_"));
            yield return LookAtBuilt(zoom, (spider + tree) / 2f);
            Assert.That(view.Shows(spider), Is.True, "a spider is on the screen");
            Shoot("192-forest-spiders");

            var bear = PlacesOf(Bear).OrderBy(place => math.distancesq(place, hero)).First();
            yield return LookAtBuilt(zoom, bear);
            Assert.That(view.Shows(bear), Is.True, "a bear is on the screen");
            Shoot("193-forest-bear");

            var hask = NpcOf(new ContentId("hask"));
            yield return LookAtBuilt(zoom, hask.LocalPosition);
            Assert.That(view.Shows(hask.LocalPosition) && hask.View.Root.activeInHierarchy, Is.True, "Hask is on the screen");
            Assert.That(CellsOfWalls("oak_stump_").Count(cell => view.Shows(cell)), Is.GreaterThan(3), "among the stumps");
            Shoot("194-forest-hask");

            var den = _game.Container.Resolve<PassageMarks>().Visible.Single();
            yield return LookAtBuilt(zoom, den.LocalPosition);
            Assert.That(view.Shows(den.LocalPosition) && den.View.Root.activeInHierarchy, Is.True, "the den's mouth and its mark are on the screen");
            AssertOpenWindows(0);
            Shoot("195-forest-den");

            PutInStash(KeyOf(den.Target), 1);
            yield return PointAtPassage(den);
            Shoot("201-forest-den-tip");
        }

        /// <summary>
        /// The pointer on a marked passage that needs a key, with the canvas, for the hero on manual control, as a right click there
        /// wants it: its tooltip shows. As in <see cref="PointAtBody"/> the picture is taken before the next frame draws, in which
        /// the mouse, wherever it is, moves the pointer.
        /// </summary>
        private IEnumerator PointAtPassage(VisiblePassage passage)
        {
            TakeOrders(Selected());
            var container = _game.Container;
            var scene = container.Resolve<PresentationScene>();
            Vector2 point = scene.Camera.WorldToScreenPoint(scene.ViewRoot.TransformPoint(container.Resolve<IsoProjection>().ToView(passage.LocalPosition)));
            // Before the canvas is back: nothing of it is under the mouse yet, which would take the pointer.
            container.Resolve<PlayerOrders>().Hover(point);
            Assert.That(container.Resolve<HoveredPassage>().Target, Is.EqualTo(passage.Target), "the pointer is on the passage");
            container.Resolve<Canvas>().enabled = true;
            yield return null;
            var location = container.Resolve<SendableLocations>().All.Single(sendable => sendable.Id == passage.Target);
            var tooltip = container.Resolve<Tooltip>();
            Assert.That(tooltip.gameObject.activeSelf, Is.True, "the tooltip shows");
            Assert.That(tooltip.Name.GetParsedText(), Is.EqualTo(location.DisplayName));
            Assert.That(tooltip.Description.GetParsedText(), Does.StartWith($"{location.KeyName}: "), "the key and how many the group has");
        }

        /// <summary>
        /// The pack leader's den as a group finds it, nobody deciding, without the canvas: the group at the entry and the leader, then the
        /// leader as close as the camera goes, its middle enlarged too.
        /// </summary>
        [UnityTest]
        public IEnumerator PackLeadersDen()
        {
            var den = new ContentId("pack_leader_den");
            yield return StartInField();
            FreezeDecisions();
            PutInStash(KeyOf(den), 1);
            yield return EnterLocation(den);
            HideCanvas();
            yield return WaitUntil(() => PlacesOf(PackLeader).Count > 0, "the leader stands in its den");
            var config = _game.Container.Resolve<PresentationConfig>();
            var hero = _game.World.EntityManager.GetComponentData<LocalTransform>(Selected()).Position.xy - _game.Container.Resolve<WatchedLocation>().Origin;
            var leader = PlacesOf(PackLeader).Single();

            yield return LookAtBuilt(config.DefaultZoom, (hero + leader) / 2f);
            Assert.That(View().Shows(hero) && View().Shows(leader), Is.True, "the group at the entry and the leader are on the screen");
            Shoot("196-den");

            yield return LookAtBuilt(config.MinZoom, leader);
            Assert.That(View().Shows(leader), Is.True, "the leader is on the screen");
            AssertOpenWindows(0);
            ShootClose("197-den-leader", new Vector2Int(300, 300));
        }

        /// <summary>Where the group can be sent, down to a boss's den: without its key, the tooltip over its row, and with a key in the stash.</summary>
        [UnityTest]
        public IEnumerator LocationsWithAKey()
        {
            yield return StartRecalled();
            yield return OpenByKey(Key.G);
            yield return _game.NextTick();
            yield return Frames(3);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<Pit.UI.Groups.GroupsWindowView>();
            view.Tiles.Single(tile => tile.gameObject.activeSelf && tile.Group == _group).Control.onClick.Invoke();
            yield return Frames(3);
            view.Settings.SendButton.onClick.Invoke();
            yield return Frames(3);
            view.Locations.Scroll.verticalNormalizedPosition = 0f;
            yield return Frames(3);
            var den = view.Locations.Rows.First(row => row.gameObject.activeInHierarchy && row.Location.NeedsKey);
            Assert.That(den.Control.interactable, Is.False, "nobody can go without a key");
            Shoot("198-locations-without-key");

            yield return Hover(den.Tip);
            Shoot("199-locations-without-key-tip");
            Leave(den.Tip);

            PutInStash(KeyOf(den.Location.Id), 1);
            yield return _game.NextTick();
            yield return Frames(3);
            Assert.That(den.Control.interactable, Is.True, "a key opens it");
            AssertOpenWindows(1);
            Shoot("200-locations-with-key");
        }

        private (float2 From, float2 To) Closest(List<float2> from, List<float2> to)
        {
            return from.SelectMany(place => to, (place, other) => (place, other)).OrderBy(pair => math.distancesq(pair.place, pair.other)).First();
        }

        /// <summary>
        /// The hero in the middle of the fields' wheat fights boars that came at it from all sides, as close as the camera goes: the
        /// stalks they trod down and the soil between them. Staged as <see cref="Areas"/>, but both sides decide for themselves, so
        /// the picture differs from run to run.
        /// </summary>
        [UnityTest]
        public IEnumerator FieldsWheat()
        {
            const float TrampleSeconds = 3f;
            yield return StartInFields();
            var hero = Selected();
            var wheat = MiddleOfClumps(tile => tile.IsSown);
            yield return StageFight(hero, grid => grid.ToWorld((int2)wheat));
            yield return LookAtBuilt(_game.Container.Resolve<PresentationConfig>().MinZoom, wheat);
            Time.timeScale = 0f;

            _restore += _game.MakeEnemiesAggressive();
            _restore += _game.MakeGroupSturdy(_group);
            int boar = KindOf(Boar);
            SpawnSturdyEnemies(hero, new[] { (boar, OnScreen(3f, 0f)), (boar, OnScreen(-3f, 0.5f)), (boar, OnScreen(0.5f, 2.5f)), (boar, OnScreen(-0.5f, -2.5f)) });
            // The new ones are drawn, the physics knows them, and the hero's stats are counted again.
            yield return _game.NextTick();
            yield return _game.NextTick();
            _game.RestoreHealth(_group);
            _game.SetDecisions(true);
            yield return Step(TrampleSeconds);
            Assert.That(_game.HasEnemyWithATarget(_game.Container.Resolve<WatchedLocation>().Index), Is.True, "the boars fight");
            Assert.That(View().Shows(wheat), Is.True, "in the wheat");
            AssertOpenWindows(0);
            Shoot("140-fields-wheat");
        }

        /// <summary>A boar halfway on its charge at the hero, from the right, over ground no tall plant hides, staged as <see cref="ChargeOnTheWay"/>.</summary>
        [UnityTest]
        public IEnumerator FieldsCharge()
        {
            yield return StartInFields();
            var hero = Selected();
            var ground = _game.PaintedMap().Decor;
            yield return StageFight(hero, grid => BeforeOpenGround(grid, 4, cell => ground.GetTile(new Vector3Int(cell.x, cell.y, 0)) is not MapTile { Clumps: { Length: > 0 } }));
            ZoomIn();
            yield return _game.SettleMeadows();
            var boar = SpawnSturdyEnemies(hero, new[] { (KindOf(Boar), OnScreen(3.3f, 0f)) })[0];
            yield return ChargeAcross(boar, hero, new ContentId("boar_charge"));
            AssertOpenWindows(0);
            Shoot("141-fields-charge");
        }

        /// <summary>
        /// The hero at the entry of the fields, as close as the camera goes, the fang's weapon of its own weapon's type in its hand; its
        /// middle enlarged too. The hero's gear is put back after.
        /// </summary>
        [UnityTest]
        public IEnumerator FieldsFangWeapon()
        {
            yield return StartInFields();
            HideCanvas();
            var hero = Selected();
            var weapon = HoldFangWeapon(hero);
            yield return _game.NextTick();
            var place = _game.World.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy - _game.Container.Resolve<WatchedLocation>().Origin;
            yield return LookAtBuilt(_game.Container.Resolve<PresentationConfig>().MinZoom, place);

            Assert.That(View().Shows(place), Is.True, "the hero is on the screen");
            Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(hero, out var view), Is.True, "the hero is drawn");
            Assert.That(_game.Container.Resolve<ContentAssetIndex>().TryGetItem(weapon, out var asset), Is.True);
            var frames = asset!.Look.Worn.Sets.SelectMany(gear => gear.Clips.Idle.Frames.Concat(gear.Clips.Ready.Frames)).ToList();
            var drawn = view!.Renderers[(int)UnitLayer.MainHand];
            Assert.That((drawn.enabled, frames.Contains(drawn.sprite)), Is.EqualTo((true, true)), "the fang's weapon in its hand");
            AssertOpenWindows(0);
            ShootClose("153-fields-fang-weapon", new Vector2Int(300, 300));
        }

        /// <summary>
        /// The quest plate through Odo's two steps, the group in the village: the way to the first weapon, the companion, and a
        /// finished step.
        /// </summary>
        [UnityTest]
        public IEnumerator PlateInVillage()
        {
            yield return StartRecalled();
            TakeAlone(new ContentId("something_to_hold"));
            yield return ShootPlate("something_to_hold", default, 4, "144-plate-craft");
            yield return ShootPlate("two_is_a_company", default, 4, "145-plate-company");
            yield return ShootPlate("something_to_hold", new int4(1, 0, 0, 0), 1, "146-plate-claim");
        }

        /// <summary>The quest plate in the training's last step, the hero alone in the fields and the companion in the village: the hero has to be recalled.</summary>
        [UnityTest]
        public IEnumerator PlateWithCompanionAtHome()
        {
            yield return StartInFields();
            HireCompanion(_game.World.EntityManager.GetBuffer<GroupMemberEntry>(_group, true)[0].Character);
            TakeAlone(new ContentId("two_is_a_company"));
            yield return ShootPlate("two_is_a_company", new int4(2, 0, 0, 0), 4, "149-plate-companion-at-home");
            Assert.That(Object.FindAnyObjectByType<QuestPlateView>().Controls[0].Words.text, Is.EqualTo("Groups: Recall to village"));
        }

        /// <summary>
        /// The stash and, beside it, the hero's bag, then the skills in the bag's place, during the training: all clear of the quest
        /// plate, the skills over a part of the stash.
        /// </summary>
        [UnityTest]
        public IEnumerator StashAndHeroWindowsUnderThePlate()
        {
            yield return StartRecalled();
            TakeAlone(new ContentId("something_to_hold"));
            yield return _game.NextTick();
            var hero = _game.World.EntityManager.GetBuffer<GroupMemberEntry>(_group, true)[0].Character;
            Assert.That(_game.Container.Resolve<Selection>().TrySelect(hero), Is.True, "the hero is selected in the village");
            _game.Container.Resolve<BuildingOpeners>().Open(BuildingKind.Storehouse);
            yield return Frames(3);
            yield return OpenByKey(Key.I);
            yield return Frames(3);

            var windows = _game.Container.Resolve<WindowStack>();
            Assert.That((windows.IsOpen(WindowId.Stash), windows.IsOpen(WindowId.Inventory, hero)), Is.EqualTo((true, true)), "both are open");
            AssertWindowsClearOfPlate();
            Shoot("147-stash-and-bag-in-training");

            windows.Close(WindowId.Inventory, hero);
            yield return OpenSkills(hero);
            AssertWindowsClearOfPlate();
            Shoot("148-stash-and-skills-in-training");
        }

        /// <summary>The stash and one window beside it.</summary>
        private void AssertWindowsClearOfPlate()
        {
            AssertOpenWindows(2);
            var plate = Object.FindAnyObjectByType<QuestPlateView>();
            Assert.That(plate, Is.Not.Null, "the quest plate is shown");
            foreach (var window in _game.Container.Resolve<WindowStack>().Layer.GetComponentsInChildren<WindowView>())
            {
                Assert.That(OnCanvas(window.Rect).Overlaps(OnCanvas(plate.Rect)), Is.False, $"{window.Title.text} is clear of the plate");
            }
        }

        /// <summary>
        /// The field's lowest tall grass around the hero; then its highest, with small and large enemies around the hero, one of
        /// them just killed, and an item among them; both at the default zoom, without the canvas. Staged as <see cref="Areas"/>.
        /// </summary>
        [UnityTest]
        public IEnumerator TallGrass()
        {
            yield return StartInField();
            var hero = Selected();
            float zoom = _game.Container.Resolve<PresentationConfig>().DefaultZoom;
            var low = MiddleOfGrass(isHighest: false);
            yield return StageFight(hero, grid => grid.ToWorld((int2)low));
            yield return LookAt(zoom, low);
            Shoot("86-tall-grass");

            var high = MiddleOfGrass(isHighest: true);
            _game.Stand(hero, _game.Container.Resolve<WatchedLocation>().Origin + high);
            var enemies = SpawnEnemies(hero, RingOfEnemies(1.7f));
            using var content = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            var item = Drop(hero, content.GetSingleton<ContentDatabase>().Blob.Value.Items[0].Id, 1, OnScreen(0.6f, -1.2f));
            _restore += () =>
            {
                if (_game.World.EntityManager.Exists(item))
                {
                    _game.World.EntityManager.DestroyEntity(item);
                }
            };
            yield return _game.NextTick();
            _game.World.EntityManager.SetComponentData(enemies[0], new Health { Current = StatRules.Point });
            _game.World.EntityManager.AddComponentData(_game.World.EntityManager.CreateEntity(), new DamageRequest { Target = enemies[0], Source = hero, Amount = 10 * StatRules.Point });
            yield return _game.NextTick();
            yield return LookAt(zoom, high);
            // Its corpse lies until the picture, and the grass has given way.
            Time.timeScale = 0f;
            Assert.That(_game.Container.Resolve<UnitViews>().CorpseCount, Is.EqualTo(1), "a body lies");
            Shoot("87-highest-grass");
        }

        /// <summary>The village's sown field, without the canvas.</summary>
        [UnityTest]
        public IEnumerator SownField()
        {
            yield return StartInVillage();
            HideCanvas();
            yield return LookAt(_game.Container.Resolve<PresentationConfig>().DefaultZoom, MiddleOfClumps(tile => tile.IsSown));
            Shoot("88-sown-field");
        }

        /// <summary>
        /// Villagers and characters tread the village's wheat and its highest tall grass on their way: one stands in each, at a walk
        /// spot there, without the canvas.
        /// </summary>
        [UnityTest]
        public IEnumerator WalkersInTallGrass()
        {
            yield return StartInVillage();
            HideCanvas();
            float zoom = _game.Container.Resolve<PresentationConfig>().DefaultZoom;
            var walkers = _game.Container.Resolve<HubWalkers>().Walkers;
            Assert.That(walkers, Has.Count.GreaterThanOrEqualTo(2), "walkers in the village");
            int inWheat = SpotIn(tile => tile.IsSown);
            yield return PutAt(walkers[0], inWheat);
            yield return LookAt(zoom, walkers[0].Position);
            AssertStandsAt(walkers[0], inWheat);
            Shoot("91-walker-in-wheat");

            int inGrass = SpotIn(tile => !tile.IsSown);
            yield return PutAt(walkers[1], inGrass);
            yield return LookAt(zoom, walkers[1].Position);
            AssertStandsAt(walkers[1], inGrass);
            Shoot("92-walker-in-tall-grass");
        }

        /// <summary>
        /// The field's waters, without the canvas: the hero on the bridge, then in a ford with enemies around it, an enemy on a pond's far
        /// shore behind reeds, and the pond by the road. Staged as <see cref="Areas"/>.
        /// </summary>
        [UnityTest]
        public IEnumerator Waters()
        {
            yield return StartInField();
            var hero = Selected();
            float zoom = _game.Container.Resolve<PresentationConfig>().DefaultZoom;
            var (bridge, ford) = BridgeAndFord();
            yield return StageFight(hero, grid => grid.ToWorld((int2)bridge));
            yield return LookAt(zoom, bridge);
            var steps = _game.Container.Resolve<WaterSteps>();
            Assert.That(steps.WadingCount, Is.Zero, "nobody wades on the bridge");
            Shoot("104-bridge");

            var origin = _game.Container.Resolve<WatchedLocation>().Origin;
            _game.Stand(hero, origin + ford);
            SpawnEnemies(hero, new[] { (KindOf("rat"), OnScreen(1f, 0f)), (KindOf("rat"), OnScreen(-1f, 0.2f)) });
            yield return _game.NextTick();
            yield return LookAt(zoom, ford);
            Assert.That(steps.WadingCount, Is.EqualTo(3), "the hero and both enemies wade");
            Shoot("105-ford");

            var pond = CellsOf(tile => tile.Water == WaterDepth.Deep && tile.WaterLook!.name == "marsh");
            var behind = BehindReeds(pond);
            _game.Stand(hero, origin + behind);
            SpawnEnemies(hero, new[] { (KindOf("rat"), OnScreen(0.6f, 0f)) });
            yield return _game.NextTick();
            yield return LookAt(zoom, behind);
            Shoot("106-behind-reeds");

            // Of the two the one by the road.
            yield return LookAt(zoom, MiddleOf(pond.Where(cell => cell.x > cell.y).ToList()));
            Shoot("107-pond");
        }

        /// <summary>A walker of the village at the end of the jetty, without the canvas.</summary>
        [UnityTest]
        public IEnumerator Jetty()
        {
            yield return StartInVillage();
            HideCanvas();
            var planks = CellsOf(tile => tile.Water == WaterDepth.Covered);
            var hub = _game.Container.Resolve<HubWalkers>();
            int spot = Enumerable.Range(0, hub.Spots.Count).First(index => planks.Contains(hub.Spots.CellOf(index)));
            yield return PutAt(hub.Walkers[0], spot);
            yield return LookAt(_game.Container.Resolve<PresentationConfig>().DefaultZoom, hub.Walkers[0].Position);
            AssertStandsAt(hub.Walkers[0], spot);
            Assert.That(_game.Container.Resolve<WaterSteps>().WadingCount, Is.Zero, "nobody wades on the jetty");
            Shoot("108-jetty");
        }

        /// <summary>
        /// Aiming in the field's highest tall grass: the shot that bursts of <see cref="AimCircle"/>, then the way the hero walks
        /// with the ring at its goal. The lines are whole and the grass stands beside them. Staged as <see cref="Areas"/>.
        /// </summary>
        [UnityTest]
        public IEnumerator MarksInTallGrass()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithBurst, "a class that starts with a shot that bursts");
            var middle = MiddleOfGrass(isHighest: true);
            yield return StageFight(hero, grid => grid.ToWorld((int2)middle));
            yield return Aim(hero, BurstOf(hero), OnScreen(1.4f, 0.2f), RingOfEnemies(1.7f), isBlocked: false);
            Shoot("89-aim-in-tall-grass");

            _game.Container.Resolve<Aiming>().TryCancel();
            _game.SetDecisions(true);
            _game.SetEnemyDecisions(false);
            _game.Container.Resolve<ISimCommandSender>().OrderMove(hero, _game.Container.Resolve<WatchedLocation>().Origin + middle + OnScreen(-2.6f, 0.4f));
            var lines = _game.Container.Resolve<PathLines>();
            yield return WaitUntil(() => lines.TryGet(hero, out _), "the hero's way is drawn");
            Time.timeScale = 0f;
            Shoot("90-path-in-tall-grass");
        }

        /// <summary>The light wind, which no still shows, as default-NN and max-NN in screenshots/wind/ (<see cref="RecordWinds"/>).</summary>
        [UnityTest]
        public IEnumerator FieldWind()
        {
            yield return StartInField();
            yield return RecordWinds("");
        }

        /// <summary>The strong wind, as strong-default-NN and strong-max-NN beside <see cref="FieldWind"/>'s frames.</summary>
        [UnityTest]
        public IEnumerator FieldStrongWind()
        {
            yield return StartInField();
            _game.SetWind(WindChoice.Strong);
            float strength = _game.Container.Resolve<PresentationConfig>().StrongWindStrength;
            var plants = _game.Container.Resolve<Wind>().PlantMaterial;
            yield return WaitUntil(() => plants.GetFloat("_WindStrength") == strength, "the strong wind blows");
            yield return RecordWinds("strong-");
        }

        /// <summary>The hero walking through the field's tall grass, which gives way and rises behind it, as walk-NN beside <see cref="FieldWind"/>'s frames.</summary>
        [UnityTest]
        public IEnumerator TallGrassWalk()
        {
            yield return StartInField();
            var hero = Selected();
            var middle = MiddleOfGrass(isHighest: true);
            var start = middle + OnScreen(-3f, 0f);
            yield return StageFight(hero, grid => grid.ToWorld((int2)start));
            TakeOrders(hero);
            // Real time again, by which the grass rises.
            Time.captureDeltaTime = 0f;
            _game.SetDecisions(true);
            _game.SetEnemyDecisions(false);
            _game.Container.Resolve<ISimCommandSender>().OrderMove(hero, _game.Container.Resolve<WatchedLocation>().Origin + middle + OnScreen(5f, 0f));
            Time.timeScale = 1f;
            yield return Record("walk");
        }

        /// <summary>
        /// What wades, side by side in the field's ford: the hero, an enemy with a blade, a rat, a wolf and the rat king, in the middle
        /// of a step to the right and to the left, and standing after each; then the hero and a rat on two of the ford's outer cells.
        /// Each picture has its middle enlarged beside it (<see cref="ShootClose"/>).
        /// </summary>
        [UnityTest]
        public IEnumerator FordLineUp()
        {
            yield return StartInField();
            var hero = Selected();
            var (_, ford) = BridgeAndFord();
            yield return StageFight(hero, grid => grid.ToWorld((int2)ford));
            float zoom = _game.Container.Resolve<PresentationConfig>().DefaultZoom;
            var origin = _game.Container.Resolve<WatchedLocation>().Origin;
            // They walk as far to the right of the ford's middle as they start to the left of it.
            _game.Stand(hero, origin + ford + OnScreen(-0.5f * LineStep * LineSteps, 0f));
            var beside = new[] { (KindOf("wolf"), OnScreen(-1.9f, 0f)), (KindWithTrail(), OnScreen(-0.8f, 0f)), (KindOf("rat"), OnScreen(0.8f, 0f)), (KindOf("rat_king"), OnScreen(2f, 0f)) };
            // A list of its own: the tear-down destroys every unit on the one it gets.
            var units = SpawnEnemies(hero, beside).Append(hero).ToList();
            yield return _game.NextTick();
            yield return LookAt(zoom, ford);
            yield return WalkALine(units, OnScreen(LineStep, 0f));
            PrintWading("109-ford-step-right");
            ShootClose("109-ford-step-right", _closeWide);
            yield return Stop();
            ShootClose("110-ford-stand-right", _closeWide);
            yield return WalkALine(units, OnScreen(-LineStep, 0f));
            PrintWading("111-ford-step-left");
            ShootClose("111-ford-step-left", _closeWide);
            yield return Stop();
            ShootClose("112-ford-stand-left", _closeWide);

            var shallow = CellsOf(tile => tile.Water == WaterDepth.Shallow).Where(cell => math.distance(cell, ford) < 8f).ToList();
            var entityManager = _game.World.EntityManager;
            foreach (var (name, end) in new[] { ("113-ford-near-corner", shallow.OrderBy(cell => cell.x + cell.y).First()), ("114-ford-far-corner", shallow.OrderBy(cell => cell.x + cell.y).Last()) })
            {
                foreach (var other in units.Take(units.Count - 1).Where(entityManager.Exists))
                {
                    entityManager.DestroyEntity(other);
                }

                _game.Stand(hero, origin + end + 0.5f);
                units = SpawnEnemies(hero, new[] { (KindOf("rat"), OnScreen(1f, 0f)) }).Append(hero).ToList();
                yield return _game.NextTick();
                yield return LookAt(zoom, end + new float2(0.5f));
                yield return Stop();
                PrintWading(name);
                ShootClose(name, _closeSmall);
            }

            IEnumerator Stop()
            {
                // Drawn a tick behind, and the splashes of the way here are over.
                yield return _game.NextTick();
                yield return _game.NextTick();
                yield return Step(ClearSeconds);
            }
        }

        /// <summary>Ten in the ford at once: the hero, a ring of every kind of enemy and one more hit each other, two of them lie dead, a dead member's body and loot lie between them.</summary>
        [UnityTest]
        public IEnumerator FordBrawl()
        {
            yield return StartInField();
            var hero = Selected();
            Wear(hero, EquipmentType.OneHandedWeapon);
            var (_, ford) = BridgeAndFord();
            yield return StageFight(hero, grid => grid.ToWorld((int2)ford));
            yield return LookAt(_game.Container.Resolve<PresentationConfig>().DefaultZoom, ford);
            Time.timeScale = 0f;
            var ring = SpawnEnemies(hero, RingOfEnemies(1.5f));
            LayDeadMember(hero, "Drowned", OnScreen(-0.9f, -0.6f));
            var loot = FirstLoot();
            var dropped = new List<Entity> { Drop(hero, loot, 1, OnScreen(0.5f, -0.7f)), Drop(hero, loot, 1, OnScreen(-0.3f, -0.8f)) };
            var entityManager = _game.World.EntityManager;
            _restore += () =>
            {
                foreach (var item in dropped.Where(entityManager.Exists))
                {
                    entityManager.DestroyEntity(item);
                }
            };
            // Two fall by the first blow, by their own kind, so nobody earns anything; the rest go on.
            yield return Strike(new[] { (ring[1], ring[0], 1_000_000, false), (ring[5], ring[4], 1_000_000, false) });
            var blows = new List<(Entity, Entity, int, bool)> { (hero, ring[2], 9, true) };
            foreach (int one in new[] { 1, 2, 3, 5, 6, 7 })
            {
                blows.Add((ring[one], hero, 1, false));
            }

            yield return Strike(blows);
            PrintWading("115-ford-brawl");
            ShootClose("115-ford-brawl", _closeWide);
        }

        /// <summary>In the ford the healer's shot is aimed at a human enemy, then at a wolf: how the outline meets the water at the feet.</summary>
        [UnityTest]
        public IEnumerator FordAim()
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, StartsWithAllyHeal, "a class that starts with a heal for an ally");
            var (_, ford) = BridgeAndFord();
            yield return StageFight(hero, grid => grid.ToWorld((int2)ford));
            var entityManager = _game.World.EntityManager;
            TakeOrders(hero);
            var enemies = SpawnSturdyEnemies(hero, new[] { (KindWithTrail(), OnScreen(1.2f, 0f)), (KindOf("wolf"), OnScreen(-1.4f, 0f)) });
            SetMana(hero, 100);
            // An earlier stop may have used the skill.
            entityManager.GetBuffer<SkillCooldown>(hero).Clear();
            yield return LookAt(_game.Container.Resolve<PresentationConfig>().DefaultZoom, ford);
            Time.timeScale = 0f;
            yield return _game.NextTick();
            yield return _game.NextTick();
            yield return Frames(2);
            var (_, shot, _) = HealerSkillsOf(hero);
            yield return PointAtUnit(hero, shot, enemies[0]);
            ShootClose("116-ford-aimed-human", _closeWide);
            _game.Container.Resolve<Aiming>().Point(ScreenPointOf(enemies[1]), isOverUi: false);
            yield return null;
            ShootClose("117-ford-aimed-wolf", _closeWide);
        }

        /// <summary>The hero walking through the field's ford from one bank to the other with a wolf after it, as ford-NN, then along the far bank, as ford-bank-NN, beside <see cref="FieldWind"/>'s frames.</summary>
        [UnityTest]
        public IEnumerator FordWalk()
        {
            yield return StartInField();
            var hero = Selected();
            var (bridge, ford) = BridgeAndFord();
            // The bridge and the fords lie along the stream, so the way over it goes across that line.
            var along = math.normalize(ford - bridge);
            var across = new float2(-along.y, along.x) * 4f;
            yield return StageFight(hero, grid => grid.ToWorld((int2)(ford + across)));
            yield return LookAt(_game.Container.Resolve<PresentationConfig>().DefaultZoom, ford);
            TakeOrders(hero);
            SpawnSturdyEnemies(hero, new[] { (KindOf("wolf"), across * 0.4f) });
            // The wolf decides for itself: it runs after the hero.
            _game.SetDecisions(true);
            _game.Container.Resolve<ISimCommandSender>().OrderMove(hero, _game.Container.Resolve<WatchedLocation>().Origin + ford - across);
            // Real time again, by which the pictures are taken.
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            yield return Record("ford");

            // The ford's cells right under the far bank, from one end to the other.
            var water = CellsOf(tile => tile.Water != WaterDepth.None);
            var under = CellsOf(tile => tile.Water == WaterDepth.Shallow).Where(cell => math.distance(cell, ford) < 8f && !water.Contains(cell + 1)).OrderBy(cell => math.dot(cell, along)).ToList();
            var origin = _game.Container.Resolve<WatchedLocation>().Origin;
            _game.Stand(hero, origin + under[0] + 0.5f);
            yield return _game.NextTick();
            _game.Container.Resolve<ISimCommandSender>().OrderMove(hero, origin + under[under.Count - 1] + 0.5f);
            yield return Record("ford-bank");
        }

        /// <summary>
        /// Numbered frames of the field's far left side, where trees, bushes, grass and flowers stand together, at the default
        /// zoom and at MaxZoom. The game is paused, so nothing but the wind moves.
        /// </summary>
        private IEnumerator RecordWinds(string prefix)
        {
            HideCanvas();
            FreezeDecisions();
            var config = _game.Container.Resolve<PresentationConfig>();
            float2 size = _game.Container.Resolve<WatchedLocation>().Size;
            // As the picture 51-field-far-left-side.
            var place = new float2(size.x / 4f, size.y - 10f);
            yield return RecordWind(prefix + "default", config.DefaultZoom, place);
            yield return RecordWind(prefix + "max", config.MaxZoom, place);
        }

        /// <summary>The game at the tour's size: Quick start's group in the field, watched, and no window open.</summary>
        private IEnumerator StartInField()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Screenshots, which keeps the real save untouched.");
            }

            yield return _game.Load();
            // The hero is the last stop's, with the wounds it left there: it would die during this one.
            HealWatchedGroup();
            yield return _game.StartFresh();
            _windBefore = _game.SetWind(WindChoice.Light);
            HealWatchedGroup();
            _group = _game.Container.Resolve<WatchedLocation>().Group;
            // An earlier stop's.
            CloseWindows();
            ShowOnCamera();
            yield return Play(SettleSeconds);
        }

        /// <summary>The group at the entry of the fields, watched, where nobody decides anything until the tear-down, which recalls it.</summary>
        private IEnumerator StartInFields()
        {
            yield return StartInField();
            FreezeDecisions();
            yield return EnterLocation(new ContentId("fields"));
        }

        /// <summary>A setup shortcut: full health for every living member of the watched group; nothing while none is watched in a location.</summary>
        private void HealWatchedGroup()
        {
            var watched = _game.Container.Resolve<WatchedLocation>();
            if (!watched.IsLocation)
            {
                return;
            }

            var entityManager = _game.World.EntityManager;
            foreach (var member in entityManager.GetBuffer<GroupMemberEntry>(watched.Group, true).ToNativeArray(Unity.Collections.Allocator.Temp).ToArray())
            {
                if (watched.IsLivingMember(member.Character))
                {
                    entityManager.SetComponentData(member.Character, new Health { Current = MaxHpOf(member.Character) });
                }
            }
        }

        /// <summary>The hub view, by the group panel's button, while the group stays in the field.</summary>
        private IEnumerator StartInVillage()
        {
            yield return StartInField();
            var watched = _game.Container.Resolve<WatchedLocation>();
            _game.Container.Resolve<GroupPanelView>().HubButton.onClick.Invoke();
            yield return WaitUntil(() => watched.IsHub, "the hub view is watched");
            yield return _game.FadeEnd();
            yield return Play(SettleSeconds);
        }

        /// <summary>The group itself in the village, watched there; the next stop sends it to the field again.</summary>
        private IEnumerator StartRecalled()
        {
            yield return StartInField();
            var watched = _game.Container.Resolve<WatchedLocation>();
            _isGroupAway = true;
            _game.Container.Resolve<ISimCommandSender>().RecallGroup(_group);
            yield return WaitUntil(() => watched.IsHub, "the group is recalled");
            yield return _game.FadeEnd();
            yield return Play(SettleSeconds);
        }

        /// <summary>The quest plate over the watched place, with no window open, in this step of the training. After <see cref="TakeAlone"/>.</summary>
        private IEnumerator ShootPlate(string quest, int4 progress, int controls, string name)
        {
            var id = new ContentId(quest);
            WriteLog(id, progress);
            yield return _game.NextTick();
            yield return Frames(3);
            AssertOpenWindows(0);
            // A hidden one is inactive, so not found.
            var plate = Object.FindAnyObjectByType<QuestPlateView>();
            Assert.That(plate, Is.Not.Null, "the quest plate is shown");
            Assert.That(plate.Title.text, Is.EqualTo(_game.Container.Resolve<ContentAssetIndex>().QuestName(id)));
            Assert.That(plate.Controls.Count(row => row.gameObject.activeSelf), Is.EqualTo(controls), "the controls it says");
            Shoot(name);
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

        /// <summary>The first toggle the hero's class can learn that needs no gear, and its effect.</summary>
        private (ContentId Skill, ContentId Effect) ToggleOf(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            ref var learnable = ref content.Classes[content.FindClass(entityManager.GetComponentData<Character>(hero).ClassId)].Learnable;
            for (int i = 0; i < learnable.Length; i++)
            {
                ref var skill = ref content.Skills[content.FindSkill(learnable[i].SkillId)];
                if (skill.IsToggle && skill.Weapons == WeaponType.None && skill.Armors == ArmorType.None)
                {
                    return (skill.Id, skill.EffectId);
                }
            }

            Assert.Fail("the hero's class can learn a toggle that needs no gear");
            return default;
        }

        /// <summary>
        /// A setup shortcut: the hero learns its class's first toggle skill and has it on the bar's first free slot. Returns
        /// it, its effect and its place on the bar; the tear-down puts the hero's skills, bar and mana back.
        /// </summary>
        private (ContentId Skill, ContentId Effect, int Place) TeachToggle(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            var (toggle, effect) = ToggleOf(hero);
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
            };
            return (toggle, effect, free);
        }

        /// <summary>The hero's toggle is switched on, as a click does; the tear-down switches it off and checks that it is.</summary>
        private IEnumerator SwitchOn(Entity hero, ContentId skill)
        {
            var entityManager = _game.World.EntityManager;
            var sender = _game.Container.Resolve<ICharacterCommandSender>();
            _switchOff = () => sender.SwitchToggle(hero, skill, false);
            _restore += () =>
            {
                if (entityManager.Exists(hero))
                {
                    Assert.That(entityManager.GetBuffer<ActiveToggle>(hero, true).IsEmpty, Is.True, "the toggle is off for the next stops");
                }
            };
            sender.SwitchToggle(hero, skill, true);
            yield return _game.NextTick();
            Assert.That(entityManager.GetBuffer<ActiveToggle>(hero, true).IsEmpty, Is.False, "the toggle is on");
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
        /// A setup shortcut, as <see cref="GameScenes.Dress"/>: the hero's set slots are emptied and the first two pieces of different slots of
        /// the content's set with the most pieces go on, and the main hand gets the first enhanceable one-handed weapon as
        /// an instance at +3 (the off hand emptied). Returns the second piece's and the weapon's equipment slots; the
        /// tear-down puts the gear back and destroys the instance.
        /// </summary>
        private (int Piece, int Weapon) DressForCards(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            Assert.That(content.Sets.Length, Is.GreaterThan(0), "a set");
            int set = 0;
            for (int i = 1; i < content.Sets.Length; i++)
            {
                set = content.Sets[i].ItemIds.Length > content.Sets[set].ItemIds.Length ? i : set;
            }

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
            int worn = 0;
            for (int i = 0; i < pieces.Length && worn < 2; i++)
            {
                int slot = layout.SlotOf(KindOf(content.Items[content.FindItem(pieces[i])].Equipment));
                if (slot != pieceSlot)
                {
                    pieceSlot = slot;
                    equipment[slot] = new EquipmentSlot { Kind = layout.KindAt(slot), ItemId = pieces[i] };
                    worn++;
                }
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

        /// <summary>
        /// A scroll whose content fits hides its bar, and shows it once the content is a step taller than its place. Only
        /// play can tell: outside it uGUI counts every content as too tall. The content's height is put back after.
        /// </summary>
        private IEnumerator AssertBarOnlyWhileTaller(PixelScroll scroll)
        {
            var bar = scroll.verticalScrollbar.gameObject;
            var fitting = scroll.content.sizeDelta;
            float place = scroll.viewport.rect.height;
            Assert.That(scroll.content.rect.height, Is.LessThanOrEqualTo(place), "precondition: the content fits");
            Assert.That(bar.activeInHierarchy, Is.False, "no bar while it fits");
            _restore += () =>
            {
                if (scroll != null)
                {
                    scroll.content.sizeDelta = fitting;
                }
            };
            scroll.content.sizeDelta = new Vector2(fitting.x, place + scroll.Step);
            yield return Frames(2);
            Assert.That(bar.activeInHierarchy, Is.True, "the bar while it is taller");
        }

        /// <summary>A setup shortcut, as <see cref="GameScenes.Dress"/>: the content's first item of the type that has a look, on the hero; the tear-down puts its own back.</summary>
        private void Wear(Entity hero, EquipmentType type)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            ContentId drawn = default;
            for (int i = 0; i < content.Items.Length && drawn.IsNone; i++)
            {
                ref var item = ref content.Items[i];
                if (item.Equipment == type && assets.TryGetItem(item.Id, out var asset) && !asset!.Look.Worn.IsEmpty)
                {
                    drawn = item.Id;
                }
            }

            Assert.That(drawn.IsNone, Is.False, $"an item of type {type} with a look");
            var kind = KindOf(type);
            int slot = default(EquipmentLayout).SlotOf(kind);
            var equipment = entityManager.GetBuffer<EquipmentSlot>(hero);
            var previous = equipment[slot];
            equipment[slot] = new EquipmentSlot { Kind = kind, ItemId = drawn };
            entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            _restore += () =>
            {
                if (entityManager.Exists(hero))
                {
                    var worn = entityManager.GetBuffer<EquipmentSlot>(hero);
                    worn[slot] = previous;
                    entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
                }
            };
        }

        /// <summary>The content's bows, by rank.</summary>
        private List<ContentId> BowsOf(ref ContentBlob content)
        {
            var bows = new List<(int Rank, ContentId Id)>();
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                if ((item.Weapon & (WeaponType.PhysicalBow | WeaponType.MagicBow)) != 0)
                {
                    bows.Add((item.Rank, item.Id));
                }
            }

            Assert.That(bows, Is.Not.Empty, "a bow");
            bows.Sort((a, b) => a.Rank.CompareTo(b.Rank));
            return bows.ConvertAll(bow => bow.Id);
        }

        /// <summary>A setup shortcut, as <see cref="GameScenes.Dress"/>: the content's highest-rank bow in the hero's two hands; the tear-down puts its own weapons back.</summary>
        private void HoldBow(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            Hold(hero, BowsOf(ref query.GetSingleton<ContentDatabase>().Blob.Value)[^1]);
        }

        /// <summary>A setup shortcut: the weapon alone in the hero's hands; the tear-down puts its own weapons back.</summary>
        private void Hold(Entity hero, ContentId weapon)
        {
            var entityManager = _game.World.EntityManager;
            KeepGear(hero);
            Arm(entityManager.GetBuffer<EquipmentSlot>(hero), weapon);
            entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
        }

        /// <summary>The tear-down puts all the hero wears now back on.</summary>
        private void KeepGear(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            var previous = entityManager.GetBuffer<EquipmentSlot>(hero).ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            _restore += () =>
            {
                if (entityManager.Exists(hero))
                {
                    entityManager.GetBuffer<EquipmentSlot>(hero).CopyFrom(previous);
                    entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
                }
            };
        }

        /// <summary>A setup shortcut, as <see cref="HoldBow"/>: the hero's own weapon in the other hand too.</summary>
        private void HoldPair(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            Assert.That(entityManager.GetComponentData<HeldWeapons>(hero).MainHand.IsWeapon, "the hero starts with a weapon");
            KeepGear(hero);
            var equipment = entityManager.GetBuffer<EquipmentSlot>(hero);
            var layout = default(EquipmentLayout);
            var weapon = equipment[layout.SlotOf(EquipmentSlotKind.MainHand)].ItemId;
            equipment[layout.SlotOf(EquipmentSlotKind.OffHand)] = new EquipmentSlot { Kind = EquipmentSlotKind.OffHand, ItemId = weapon };
            entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
        }

        /// <summary>The recipes that take what the training asks to craft with, the rat king's fang, and what each makes.</summary>
        private List<(ContentId Id, ContentId Result)> FangRecipes()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            ContentId fang = default;
            for (int q = 0; q < content.Quests.Length; q++)
            {
                ref var objectives = ref content.Quests[q].Objectives;
                for (int o = 0; o < objectives.Length && content.Quests[q].IsTraining; o++)
                {
                    fang = objectives[o].Kind == QuestObjectiveKind.Craft ? objectives[o].ItemId : fang;
                }
            }

            var recipes = new List<(ContentId Id, ContentId Result)>();
            for (int r = 0; r < content.Recipes.Length; r++)
            {
                ref var recipe = ref content.Recipes[r];
                for (int i = 0; i < recipe.Ingredients.Length; i++)
                {
                    if (recipe.Ingredients[i].ItemId == fang)
                    {
                        recipes.Add((recipe.Id, recipe.ResultItemId));
                    }
                }
            }

            Assert.That(recipes, Is.Not.Empty, "a recipe that takes the fang");
            return recipes;
        }

        /// <summary>A setup shortcut: what one run of the recipe takes, on top of what the stash has; the tear-down puts the stash back.</summary>
        private void StoreIngredients(ContentId recipe)
        {
            var entityManager = _game.World.EntityManager;
            using var contentQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref contentQuery.GetSingleton<ContentDatabase>().Blob.Value;
            ref var ingredients = ref content.Recipes[content.FindRecipe(recipe)].Ingredients;
            for (int i = 0; i < ingredients.Length; i++)
            {
                PutInStash(ingredients[i].ItemId, ingredients[i].Count);
            }
        }

        /// <summary>A setup shortcut: a stack more in the stash; the tear-down puts the stash back.</summary>
        private void PutInStash(ContentId item, int count)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SharedStash>());
            var stash = query.GetSingletonEntity();
            var slots = entityManager.GetBuffer<InventorySlot>(stash);
            var previous = slots.AsNativeArray().ToArray();
            Action undo = () => entityManager.GetBuffer<InventorySlot>(stash).CopyFrom(previous);
            _restore = undo + _restore;
            slots.Add(new InventorySlot { ItemId = item, Count = count });
        }

        /// <summary>The item a group spends to enter the location.</summary>
        private ContentId KeyOf(ContentId location)
        {
            Assert.That(_game.Container.Resolve<ContentAssetIndex>().TryGetLocation(location, out var asset), Is.True);
            return new ContentId(asset!.KeyItem!.name);
        }

        /// <summary>A setup shortcut: the player knows the recipe, its item not used up; the tear-down takes it back.</summary>
        private void LearnForThePicture(ContentId recipe)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadWrite<LearnedRecipe>());
            var known = query.GetSingletonEntity();
            var previous = entityManager.GetBuffer<LearnedRecipe>(known).AsNativeArray().ToArray();
            Action undo = () => entityManager.GetBuffer<LearnedRecipe>(known).CopyFrom(previous);
            _restore = undo + _restore;
            entityManager.GetBuffer<LearnedRecipe>(known).Add(new LearnedRecipe { RecipeId = recipe });
        }

        /// <summary>A setup shortcut, as <see cref="HoldBow"/>: the fang's weapon of the type the hero holds, in its place.</summary>
        private ContentId HoldFangWeapon(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            int hand = default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand);
            var equipment = entityManager.GetBuffer<EquipmentSlot>(hero);
            var previous = equipment[hand];
            Assert.That(previous.ItemId.IsNone, Is.False, "the hero holds a weapon");
            var held = content.Items[content.FindItem(previous.ItemId)].Weapon;
            ContentId weapon = default;
            foreach (var (_, result) in FangRecipes())
            {
                weapon = content.Items[content.FindItem(result)].Weapon == held ? result : weapon;
            }

            Assert.That(weapon.IsNone, Is.False, $"a fang weapon of the type {held}");
            _restore += () =>
            {
                if (entityManager.Exists(hero))
                {
                    var worn = entityManager.GetBuffer<EquipmentSlot>(hero);
                    worn[hand] = previous;
                    entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
                }
            };
            equipment[hand] = new EquipmentSlot { Kind = EquipmentSlotKind.MainHand, ItemId = weapon };
            entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            return weapon;
        }

        private void Arm(DynamicBuffer<EquipmentSlot> equipment, ContentId weapon, ContentId offHand = default)
        {
            var layout = default(EquipmentLayout);
            equipment[layout.SlotOf(EquipmentSlotKind.MainHand)] = new EquipmentSlot { Kind = EquipmentSlotKind.MainHand, ItemId = weapon };
            equipment[layout.SlotOf(EquipmentSlotKind.OffHand)] = new EquipmentSlot { Kind = EquipmentSlotKind.OffHand, ItemId = offHand };
        }

        /// <summary>
        /// A setup shortcut: for every bow of the content a figure that holds it (<see cref="LineUp"/>).
        /// </summary>
        private List<Entity> LineUpArchers(Entity hero)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            return LineUp(hero, BowsOf(ref query.GetSingleton<ContentDatabase>().Blob.Value).ConvertAll(bow => (bow, default(ContentId))));
        }

        /// <summary>
        /// A setup shortcut: for every pair of items a figure with the hero's look and gear that holds them, side by
        /// side up the screen from the hero, where nothing tall hides them. A figure has only what a view draws, so no rule knows it; the tear-down takes them away.
        /// </summary>
        /// <param name="hands">What is in the main hand and in the other one, which may be none.</param>
        private List<Entity> LineUp(Entity hero, IReadOnlyList<(ContentId MainHand, ContentId OffHand)> hands)
        {
            var entityManager = _game.World.EntityManager;
            var figures = new List<Entity>();
            _restore += () =>
            {
                foreach (var figure in figures)
                {
                    if (entityManager.Exists(figure))
                    {
                        entityManager.DestroyEntity(figure);
                    }
                }
            };
            var gear = entityManager.GetBuffer<EquipmentSlot>(hero, true).ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            var place = entityManager.GetComponentData<LocalTransform>(hero);
            var stats = entityManager.GetComponentData<FinalStats>(hero);
            var offsets = ClearRow(hero, hands.Count);
            for (int i = 0; i < hands.Count; i++)
            {
                var figure = entityManager.CreateEntity();
                figures.Add(figure);
                entityManager.AddComponentData(figure, place.Translate(new float3(offsets[i], 0f)));
                entityManager.AddComponentData(figure, entityManager.GetComponentData<Team>(hero));
                entityManager.AddComponentData(figure, new Health { Current = stats.Value.MaxHp });
                entityManager.AddComponentData(figure, stats);
                entityManager.AddComponentData(figure, entityManager.GetComponentData<Character>(hero));
                entityManager.AddComponentData(figure, entityManager.GetComponentData<Appearance>(hero));
                entityManager.AddSharedComponent(figure, entityManager.GetSharedComponent<LocationId>(hero));
                var equipment = entityManager.AddBuffer<EquipmentSlot>(figure);
                equipment.CopyFrom(gear);
                Arm(equipment, hands[i].MainHand, hands[i].OffHand);
            }

            return figures;
        }

        /// <summary>So many places in a row up the screen from the unit, the nearest to it first, each on open ground that no tree below it covers.</summary>
        private List<float2> ClearRow(Entity hero, int count)
        {
            const float Up = 2.4f;
            const float Spacing = 0.75f;
            // Past it a figure is under the group panel or off the picture.
            const float Farthest = 3.7f;
            // How far up the screen from its foot a tree reaches.
            const float TreeHeight = 4f;
            const float Step = 0.1f;
            var entityManager = _game.World.EntityManager;
            var grid = _game.NavGrid(_game.FindLocation(entityManager.GetSharedComponent<LocationId>(hero).Index));
            var feet = entityManager.GetComponentData<LocalTransform>(hero).Position.xy;
            var places = new List<float>();
            for (float side = 0f; side <= Farthest && places.Count < count; side += Step)
            {
                foreach (float right in new[] { side, -side })
                {
                    if (places.Count < count && places.TrueForAll(taken => math.abs(taken - right) >= Spacing) && IsClear(right))
                    {
                        places.Add(right);
                    }
                }
            }

            Assert.That(places, Has.Count.EqualTo(count), "clear ground for every figure");
            return places.ConvertAll(right => OnScreen(right, Up));

            bool IsClear(float right)
            {
                for (float below = 0f; below <= TreeHeight; below += 0.5f)
                {
                    for (float aside = -0.5f; aside <= 0.5f; aside += 0.5f)
                    {
                        if (!grid.IsWalkable(grid.ToCell(feet + OnScreen(right + aside, Up - below))))
                        {
                            return false;
                        }
                    }
                }

                return true;
            }
        }

        /// <summary>Each stands on the picture with a figure's room around it.</summary>
        private void AssertOnScreen(IReadOnlyList<Entity> units)
        {
            const float Room = 0.05f;
            var camera = _game.Container.Resolve<PresentationScene>().Camera;
            foreach (var unit in units)
            {
                var place = ScreenPointOf(unit) / new Vector2(camera.pixelWidth, camera.pixelHeight);
                Assert.That(Mathf.Min(place.x, place.y, 1f - place.x, 1f - place.y), Is.GreaterThan(Room), $"on the screen, {place}");
            }
        }

        /// <summary>The content's items of a weapon's type, by rank.</summary>
        private List<ContentId> WeaponsOf(WeaponType type)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            var found = new List<(int Rank, ContentId Id)>();
            for (int i = 0; i < content.Items.Length; i++)
            {
                if (content.Items[i].Weapon == type)
                {
                    found.Add((content.Items[i].Rank, content.Items[i].Id));
                }
            }

            Assert.That(found, Is.Not.Empty, $"an item of type {type}");
            return found.OrderBy(item => item.Rank).Select(item => item.Id).ToList();
        }

        /// <summary>
        /// A setup shortcut: an arrow on its way to every target from an archer (<see cref="GameScenes.LaunchArrow"/>), each a
        /// little farther along than the one before. The game stands still, so none arrives; the tear-down takes them away.
        /// </summary>
        private void LooseArrows(List<Entity> archers, List<Entity> targets)
        {
            var entityManager = _game.World.EntityManager;
            var arrows = new List<Entity>();
            _restore += () =>
            {
                foreach (var arrow in arrows)
                {
                    if (entityManager.Exists(arrow))
                    {
                        entityManager.DestroyEntity(arrow);
                    }
                }
            };
            for (int i = 0; i < targets.Count; i++)
            {
                var archer = archers[i % archers.Count];
                var from = entityManager.GetComponentData<LocalTransform>(archer).Position;
                var way = entityManager.GetComponentData<LocalTransform>(targets[i]).Position - from;
                arrows.Add(_game.LaunchArrow(archer, targets[i], from + way * ((i + 1f) / (targets.Count + 1f))));
            }
        }

        /// <summary>
        /// The hero as a character of the first class that starts with a shot for a physical bow alone (<see cref="Become"/>), one
        /// from an old save: it also knows a plain shot for any bow, which its class doesn't teach.
        /// </summary>
        private void BecomeArcher(Entity hero)
        {
            Become(hero, StartsWithPhysicalShot, "a class that starts with a shot for a physical bow alone");
            var entityManager = _game.World.EntityManager;
            var shot = FirstSkill(IsPlainShotOfAnyBow, "a plain shot for any bow");
            entityManager.GetBuffer<KnownSkill>(hero).Add(new KnownSkill { SkillId = shot, Level = 1 });
            var bar = entityManager.GetBuffer<SkillBarSlot>(hero);
            int place = 0;
            while (!bar[place].SkillId.IsNone)
            {
                place++;
            }

            bar[place] = new SkillBarSlot { SkillId = shot, IsLooped = true };
        }

        private bool IsPlainShotOfAnyBow(ref SkillBlob skill)
        {
            return skill.IsShot && skill.Weapons == (WeaponType.PhysicalBow | WeaponType.MagicBow) && skill.AreaRadius == 0f && skill.EffectId.IsNone;
        }

        /// <summary>Alt goes down and stays so: the field's details are shown.</summary>
        private IEnumerator HoldAlt()
        {
            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState(Key.LeftAlt));
            yield return Frames(2);
            Assert.That(_game.Container.Resolve<FieldDetails>().IsShown, Is.True, "Alt shows the details");
        }

        /// <summary>The hero is on manual control and stands without an order; the tear-down gives it back what it had.</summary>
        private void TakeOrders(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            var previous = entityManager.GetComponentData<Control>(hero);
            var autoAttack = entityManager.GetComponentData<AutoAttack>(hero);
            _restore += () =>
            {
                if (entityManager.Exists(hero))
                {
                    entityManager.SetComponentData(hero, previous);
                    entityManager.SetComponentData(hero, autoAttack);
                }
            };
            entityManager.SetComponentData(hero, new Control { Mode = ControlMode.Manual });
            entityManager.SetComponentData(hero, new AutoAttack { IsOn = false });
        }

        /// <summary>The bar's slot that holds the skill.</summary>
        private int SlotOf(Entity hero, ContentId skill)
        {
            var bar = _game.World.EntityManager.GetBuffer<SkillBarSlot>(hero, true).ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            int slot = Array.FindIndex(bar, filled => filled.SkillId == skill);
            Assert.That(slot, Is.GreaterThanOrEqualTo(0), "the skill is on the bar");
            return slot;
        }

        /// <summary>
        /// The hero aims a slot's skill at a unit as the press of the slot does, and its ring shows. The skill must be ready
        /// and paid for.
        /// </summary>
        private IEnumerator BeginAim(Entity hero, int slot)
        {
            var aiming = _game.Container.Resolve<Aiming>();
            var filled = _game.World.EntityManager.GetBuffer<SkillBarSlot>(hero, true)[slot];
            Assert.That(aiming.IsAimed(filled), Is.True, "it is pressed first, then the unit is picked");
            aiming.Begin(hero, slot, filled);
            yield return Frames(2);
            Assert.That(aiming.IsAt(hero, slot), Is.True, "still aimed: the skill can be used");
            Assert.That(_game.Container.Resolve<AimShape>().IsShown, Is.True, "the ring");
        }

        /// <summary>The hero aims a skill and the cursor is on the unit's drawn body, which is outlined; as <see cref="PointAtBody"/>.</summary>
        private IEnumerator PointAtUnit(Entity hero, ContentId skill, Entity unit)
        {
            yield return BeginAim(hero, SlotOf(hero, skill));
            var container = _game.Container;
            container.Resolve<Aiming>().Point(ScreenPointOf(unit), isOverUi: false);
            yield return null;
            Assert.That(container.Resolve<AimedUnitHighlight>().Shown, Is.EqualTo(unit), "the one under the cursor is outlined");
        }

        /// <summary>The middle of a unit's drawn body, where a click hits it, in screen pixels; it must be on the screen.</summary>
        private Vector2 ScreenPointOf(Entity unit)
        {
            var drawn = UnitsOnScreen().Find(visible => visible.Entity == unit);
            Assert.That(drawn.Entity, Is.EqualTo(unit), "it is on the screen");
            var scene = _game.Container.Resolve<PresentationScene>();
            return scene.Camera.WorldToScreenPoint(scene.ViewRoot.TransformPoint(drawn.PickBounds.center));
        }

        /// <summary>Between the centers of two units, in tiles.</summary>
        private float DistanceBetween(Entity one, Entity other)
        {
            var entityManager = _game.World.EntityManager;
            return math.distance(entityManager.GetComponentData<LocalTransform>(one).Position.xy, entityManager.GetComponentData<LocalTransform>(other).Position.xy);
        }

        /// <summary>
        /// The offset from the hero to open ground one to two and a half tiles past its ring that the hero can walk to, as nearly
        /// straight to its right on the screen as there is.
        /// </summary>
        private float2 PastTheRing(Entity hero, float ring)
        {
            var entityManager = _game.World.EntityManager;
            var grid = _game.NavGrid(_game.FindLocation(entityManager.GetSharedComponent<LocationId>(hero).Index));
            var from = entityManager.GetComponentData<LocalTransform>(hero).Position.xy;
            var right = math.normalize(OnScreen(1f, 0f));
            var best = float2.zero;
            float straightest = -1f;
            for (int y = 0; y < grid.Size.y; y++)
            {
                for (int x = 0; x < grid.Size.x; x++)
                {
                    var cell = new int2(x, y);
                    var offset = grid.ToWorld(cell) - from;
                    float past = math.length(offset) - ring;
                    float straightness = math.dot(math.normalizesafe(offset), right);
                    if (past >= 1f && past <= 2.5f && straightness > straightest && IsOpenAround(grid, cell, 1) && grid.AreConnected(grid.ToCell(from), cell))
                    {
                        straightest = straightness;
                        best = offset;
                    }
                }
            }

            Assert.That(straightest, Is.GreaterThan(0f), "open ground past the ring, to the hero's right");
            return best;
        }

        /// <summary>
        /// The cursor on a dead member's drawn body, which is outlined. As in <see cref="Aim"/> the picture is taken before the next
        /// frame draws, in which the mouse, wherever it is, moves the cursor.
        /// </summary>
        /// <param name="slot">The aimed slot that raises (<see cref="BeginAim"/>).</param>
        private IEnumerator PointAtBody(Entity hero, int slot, Entity member)
        {
            var container = _game.Container;
            Assert.That(container.Resolve<Aiming>().IsAt(hero, slot), Is.True, "still aimed");
            Assert.That(container.Resolve<Bodies>().TryGetViewOf(member, out var view), Is.True, "its body is drawn");
            var scene = container.Resolve<PresentationScene>();
            // The middle of the lying figure: 20 pixels up of its frame's 116.
            var middle = view!.Position + new Vector3(0f, 20f / 128f, 0f);
            container.Resolve<Aiming>().Point(scene.Camera.WorldToScreenPoint(scene.ViewRoot.TransformPoint(middle)), isOverUi: false);
            yield return null;
            Assert.That(container.Resolve<AimedUnitHighlight>().Shown, Is.EqualTo(member), "the one under the cursor is outlined");
        }

        /// <summary>
        /// A setup shortcut: a new character of the hero's class, dead, in the hero's group, its body at this offset from the hero:
        /// all that a member that died there leaves. The tear-down takes it away.
        /// </summary>
        private Entity LayDeadMember(Entity hero, string name, float2 offset)
        {
            var entityManager = _game.World.EntityManager;
            using var clock = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            var place = entityManager.GetComponentData<LocalTransform>(hero).Position.xy + offset;
            int location = entityManager.GetSharedComponent<LocationId>(hero).Index;
            var group = entityManager.GetComponentData<GroupMember>(hero).Group;

            using var commands = new EntityCommandBuffer(Unity.Collections.Allocator.Temp);
            var member = CreateLike(hero, name, commands);
            commands.SetComponent(member, new GroupMember { Group = group });
            commands.AppendToBuffer(group, new GroupMemberEntry { Character = member });
            // Fall reads nothing, so it gets no lookup.
            new FallenMembers(commands, default).Fall(member, clock.GetSingleton<SimClock>().Tick, location, place);
            commands.Playback(entityManager);
            _restore += () =>
            {
                if (!entityManager.Exists(member))
                {
                    return;
                }

                if (entityManager.Exists(group))
                {
                    var members = entityManager.GetBuffer<GroupMemberEntry>(group);
                    for (int i = members.Length - 1; i >= 0; i--)
                    {
                        if (members[i].Character == member)
                        {
                            members.RemoveAt(i);
                        }
                    }
                }

                var body = entityManager.GetComponentData<Fallen>(member).Body;
                if (entityManager.Exists(body))
                {
                    entityManager.DestroyEntity(body);
                }

                entityManager.DestroyEntity(member);
            };
            return member;
        }

        /// <summary>A dead member gets up at half its health: all that a new member of the group needs is what a raised one has.</summary>
        private IEnumerator Raise(Entity member)
        {
            var entityManager = _game.World.EntityManager;
            yield return _game.NextTick();
            entityManager.AddComponentData(entityManager.CreateEntity(), new ReviveRequest { Character = member, Percent = 50 });
            yield return _game.NextTick();
        }

        /// <summary>A setup shortcut: these units have half their health.</summary>
        private void Wound(IEnumerable<Entity> units)
        {
            foreach (var unit in units)
            {
                _game.World.EntityManager.SetComponentData(unit, new Health { Current = MaxHpOf(unit) / 2 });
            }
        }

        /// <summary>A setup shortcut: the hero knows only what its class starts with. The tear-down of <see cref="Become"/> puts it back.</summary>
        private void ForgetLearned(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            ref var characterClass = ref content.Classes[content.FindClass(entityManager.GetComponentData<Character>(hero).ClassId)];
            var known = entityManager.GetBuffer<KnownSkill>(hero);
            for (int i = known.Length - 1; i >= 0; i--)
            {
                if (characterClass.FindLearnable(known[i].SkillId) >= 0)
                {
                    known.RemoveAt(i);
                }
            }

            var bar = entityManager.GetBuffer<SkillBarSlot>(hero);
            for (int i = 0; i < bar.Length; i++)
            {
                bar[i] = characterClass.FindLearnable(bar[i].SkillId) >= 0 ? default : bar[i];
            }
        }

        /// <summary>A setup shortcut: a new character of the hero's class in the village, in no group. The tear-down takes it away.</summary>
        private Entity HireCompanion(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var commands = new EntityCommandBuffer(Unity.Collections.Allocator.Temp);
            var companion = CreateLike(hero, "Companion", commands);
            commands.Playback(entityManager);
            Assert.That(entityManager.Exists(companion), Is.True, "the companion is there");
            _restore += () =>
            {
                if (entityManager.Exists(companion))
                {
                    entityManager.DestroyEntity(companion);
                }
            };
            return companion;
        }

        /// <summary>The content's pieces of armor of a kind in the lowest rank that has any, one a step, the cheapest first.</summary>
        private List<ContentId> PiecesOf(EquipmentType equipment, ArmorType type)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            var found = new List<(int Rank, int Price, ContentId Id)>();
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                if (item.Equipment == equipment && item.Armor == type)
                {
                    found.Add((item.Rank, item.Price, item.Id));
                }
            }

            Assert.That(found, Is.Not.Empty, $"{type} {equipment}");
            int lowest = found.Min(piece => piece.Rank);
            return found.Where(piece => piece.Rank == lowest).OrderBy(piece => piece.Price).Select(piece => piece.Id).ToList();
        }

        /// <summary>The recipe that makes the item.</summary>
        private ContentId RecipeOf(ContentId item)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            for (int i = 0; i < content.Recipes.Length; i++)
            {
                if (content.Recipes[i].ResultItemId == item)
                {
                    return content.Recipes[i].Id;
                }
            }

            Assert.Fail($"a recipe of {item}");
            return default;
        }

        /// <summary>A setup shortcut: the character wears these pieces and nothing else.</summary>
        private void WearOnly(Entity character, IReadOnlyList<ContentId> pieces)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            var layout = default(EquipmentLayout);
            var equipment = entityManager.GetBuffer<EquipmentSlot>(character);
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                equipment[slot] = new EquipmentSlot { Kind = equipment[slot].Kind };
            }

            foreach (var piece in pieces)
            {
                int slot = layout.SlotOf(KindOf(content.Items[content.FindItem(piece)].Equipment));
                equipment[slot] = new EquipmentSlot { Kind = layout.KindAt(slot), ItemId = piece };
            }

            entityManager.SetComponentEnabled<PermanentStatsChanged>(character, true);
        }

        /// <summary>A setup shortcut: the character has the body with the content's first hairstyle and skin tone, no beard, instead of its rolled look.</summary>
        private void FixLook(Entity character, BodyType body)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var options = ref query.GetSingleton<ContentDatabase>().Blob.Value.Appearance;
            var look = options.Default;
            look.Body = body;
            look.Hair = options.FirstHairstyle(body);
            entityManager.SetComponentData(character, look);
        }

        /// <summary>A point of the village by a walk spot, the first round which all these places are on open ground that nothing tall below them covers.</summary>
        private float2 OpenSpotFor(List<float2> places)
        {
            // How far up the screen from its foot a tree reaches.
            const float TreeHeight = 4f;
            // To each side of its foot, with half a figure.
            const float TreeReach = 1f;
            // In tiles, each way from a walk spot.
            const int Reach = 2;
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var hub = ref query.GetSingleton<ContentDatabase>().Blob.Value.Locations[_game.Container.Resolve<WatchedLocation>().ContentIndex];
            var spots = _game.Container.Resolve<HubWalkers>().Spots;
            float2 best = default;
            int most = -1;
            for (int spot = 0; spot < spots.Count; spot++)
            {
                for (int x = -Reach; x <= Reach; x++)
                {
                    for (int y = -Reach; y <= Reach; y++)
                    {
                        var middle = spots.CenterOf(spot) + new float2(x, y);
                        int open = 0;
                        foreach (var place in places)
                        {
                            bool isOpen = true;
                            for (float below = 0f; below <= TreeHeight; below += 0.5f)
                            {
                                for (float aside = -TreeReach; aside <= TreeReach; aside += 0.5f)
                                {
                                    var cell = (int2)math.floor(middle + place + OnScreen(aside, -below));
                                    isOpen &= math.all(cell >= 0) && math.all(cell < hub.Size) && hub.Walkable[(cell.y * hub.Size.x) + cell.x];
                                }
                            }

                            open += isOpen ? 1 : 0;
                        }

                        if (open > most)
                        {
                            best = middle;
                            most = open;
                        }
                    }
                }
            }

            Assert.That(most, Is.EqualTo(places.Count), $"the best point by the village's {spots.Count} walk spots has {most} of the places open");
            return best;
        }

        /// <summary>These walkers of the village aren't drawn until the tear-down.</summary>
        private void HideWalkers(List<Walker> walkers)
        {
            var hub = _game.Container.Resolve<HubWalkers>();
            walkers.ForEach(walker => walker.View.Root.SetActive(false));
            _restore += () => walkers.ForEach(walker => walker.View.Root.SetActive(hub.IsShown));
        }

        /// <summary>Records a new character of the hero's class and base stats, in no group.</summary>
        private Entity CreateLike(Entity hero, string name, EntityCommandBuffer commands)
        {
            var entityManager = _game.World.EntityManager;
            using var rules = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            using var statRules = entityManager.CreateEntityQuery(ComponentType.ReadOnly<StatRules>());
            using var decisions = entityManager.CreateEntityQuery(ComponentType.ReadOnly<DecisionRules>());
            using var contentQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            using var ids = entityManager.CreateEntityQuery(ComponentType.ReadWrite<PersistentIdAllocator>());
            var content = contentQuery.GetSingleton<ContentDatabase>().Blob;
            ref var characterClass = ref content.Value.Classes[content.Value.FindClass(entityManager.GetComponentData<Character>(hero).ClassId)];
            var config = rules.GetSingleton<SimConfig>();
            ulong id = ids.GetSingletonRW<PersistentIdAllocator>().ValueRW.Allocate();
            var look = content.Value.Appearance.RollFor(id, config.RandomSeed);
            var stats = entityManager.GetComponentData<BaseStats>(hero).Value;
            return new CharacterFactory(commands, content, statRules.GetSingleton<StatRules>()).CreateNew(id, name, ref characterClass, stats, look, config, decisions.GetSingleton<DecisionRules>());
        }

        /// <summary>
        /// A setup shortcut: the hero turns into a character of the content's first class that the choice takes, at its own
        /// level, in the class's starting gear, knowing every skill the class can learn, each active one looped on the bar.
        /// The tear-down turns it back.
        /// </summary>
        private void Become(Entity hero, ClassChoice takes, string wanted)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            using var levelingQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<LevelingRules>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            int index = 0;
            while (index < content.Classes.Length && !takes(ref content, ref content.Classes[index]))
            {
                index++;
            }

            Assert.That(index, Is.LessThan(content.Classes.Length), wanted);
            ref var chosen = ref content.Classes[index];
            var character = entityManager.GetComponentData<Character>(hero);
            var baseStats = entityManager.GetComponentData<BaseStats>(hero);
            var characterStats = entityManager.GetComponentData<CharacterStats>(hero);
            var mana = entityManager.GetComponentData<Mana>(hero);
            var known = entityManager.GetBuffer<KnownSkill>(hero);
            var bar = entityManager.GetBuffer<SkillBarSlot>(hero);
            var equipment = entityManager.GetBuffer<EquipmentSlot>(hero);
            var previousKnown = known.ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            var previousBar = bar.ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            var previousGear = equipment.ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            _restore += () =>
            {
                if (!entityManager.Exists(hero))
                {
                    return;
                }

                entityManager.SetComponentData(hero, character);
                entityManager.SetComponentData(hero, baseStats);
                entityManager.SetComponentData(hero, characterStats);
                entityManager.GetBuffer<KnownSkill>(hero).CopyFrom(previousKnown);
                entityManager.GetBuffer<SkillBarSlot>(hero).CopyFrom(previousBar);
                entityManager.GetBuffer<EquipmentSlot>(hero).CopyFrom(previousGear);
                entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
                if (entityManager.HasComponent<Mana>(hero))
                {
                    entityManager.SetComponentData(hero, mana);
                }
            };

            var stats = levelingQuery.GetSingleton<LevelingRules>().CalculateBaseStats(chosen.BaseStats, chosen.GrowthPerLevel, character.Level);
            entityManager.SetComponentData(hero, new Character { ClassId = chosen.Id, Level = character.Level, Xp = character.Xp });
            entityManager.SetComponentData(hero, new BaseStats { Value = stats });
            entityManager.SetComponentData(hero, new CharacterStats { Value = chosen.CharacterStats });
            var skills = new List<ContentId>();
            for (int i = 0; i < chosen.SkillIds.Length; i++)
            {
                if (chosen.SkillIds[i] != chosen.BasicAttackSkillId)
                {
                    skills.Add(chosen.SkillIds[i]);
                }
            }

            for (int i = 0; i < chosen.Learnable.Length; i++)
            {
                skills.Add(chosen.Learnable[i].SkillId);
            }

            known.Clear();
            for (int i = 0; i < bar.Length; i++)
            {
                bar[i] = default;
            }

            int place = 0;
            foreach (var skill in skills)
            {
                known.Add(new KnownSkill { SkillId = skill, Level = 1 });
                if (!content.Skills[content.FindSkill(skill)].IsPassive)
                {
                    bar[place++] = new SkillBarSlot { SkillId = skill, IsLooped = true };
                }
            }

            for (int i = 0; i < equipment.Length; i++)
            {
                equipment[i] = new EquipmentSlot { Kind = equipment[i].Kind };
            }

            for (int i = 0; i < chosen.StartingGear.Length; i++)
            {
                var gear = chosen.StartingGear[i];
                equipment[gear.Slot] = new EquipmentSlot { Kind = equipment[gear.Slot].Kind, ItemId = gear.ItemId };
            }

            entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
        }

        private bool StartsWithPhysicalShot(ref ContentBlob content, ref ClassBlob characterClass)
        {
            for (int i = 0; i < characterClass.SkillIds.Length; i++)
            {
                ref var skill = ref content.Skills[content.FindSkill(characterClass.SkillIds[i])];
                if (skill.IsShot && skill.Weapons == WeaponType.PhysicalBow)
                {
                    return true;
                }
            }

            return false;
        }

        private bool StartsWithBurst(ref ContentBlob content, ref ClassBlob characterClass)
        {
            for (int i = 0; i < characterClass.SkillIds.Length; i++)
            {
                if (IsBurst(ref content, characterClass.SkillIds[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private bool LearnsBurst(ref ContentBlob content, ref ClassBlob characterClass)
        {
            for (int i = 0; i < characterClass.Learnable.Length; i++)
            {
                if (IsBurst(ref content, characterClass.Learnable[i].SkillId))
                {
                    return true;
                }
            }

            return false;
        }

        private bool StartsWithAllyHeal(ref ContentBlob content, ref ClassBlob characterClass)
        {
            for (int i = 0; i < characterClass.SkillIds.Length; i++)
            {
                ref var skill = ref content.Skills[content.FindSkill(characterClass.SkillIds[i])];
                if (skill.Target == SkillTarget.Ally && skill.Heals)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>It knows the content's first taunt from the hire.</summary>
        private bool StartsWithTaunt(ref ContentBlob content, ref ClassBlob characterClass)
        {
            var taunt = TauntSkill();
            for (int i = 0; i < characterClass.SkillIds.Length; i++)
            {
                if (characterClass.SkillIds[i] == taunt)
                {
                    return true;
                }
            }

            return false;
        }

        private bool LearnsCharge(ref ContentBlob content, ref ClassBlob characterClass)
        {
            return CanLearn(ref characterClass, FirstSkill(IsCharge, "a charge"));
        }

        private bool CanLearn(ref ClassBlob characterClass, ContentId skill)
        {
            for (int i = 0; i < characterClass.Learnable.Length; i++)
            {
                if (characterClass.Learnable[i].SkillId == skill)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>It knows a cone at the start or can learn one.</summary>
        private bool HasCone(ref ContentBlob content, ref ClassBlob characterClass)
        {
            for (int i = 0; i < characterClass.SkillIds.Length; i++)
            {
                if (content.Skills[content.FindSkill(characterClass.SkillIds[i])].Target == SkillTarget.EnemiesInCone)
                {
                    return true;
                }
            }

            for (int i = 0; i < characterClass.Learnable.Length; i++)
            {
                if (content.Skills[content.FindSkill(characterClass.Learnable[i].SkillId)].Target == SkillTarget.EnemiesInCone)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The hero, on manual control among these enemies, aims a skill of its bar, ready and paid for, at a place beside it.
        /// The interface is drawn again after <see cref="StageFight"/>: the aimed slot has a frame.
        /// The picture is taken before the next frame draws, in which the mouse, wherever it is, moves the aim.
        /// </summary>
        /// <param name="isBlocked">Whether a wall must stand in the way.</param>
        private IEnumerator Aim(Entity hero, ContentId skill, float2 offset, (int Kind, float2 Offset)[] enemies, bool isBlocked)
        {
            var entityManager = _game.World.EntityManager;
            TakeOrders(hero);
            SetMana(hero, 100);
            // An earlier stop may have used the skill.
            entityManager.GetBuffer<SkillCooldown>(hero).Clear();
            SpawnSturdyEnemies(hero, enemies);
            // The new ones are drawn, and the physics knows them.
            yield return _game.NextTick();
            yield return _game.NextTick();
            yield return Frames(2);

            var bar = entityManager.GetBuffer<SkillBarSlot>(hero, true).ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            int place = Array.FindIndex(bar, slot => slot.SkillId == skill);
            Assert.That(place, Is.GreaterThanOrEqualTo(0), "the skill is on the bar");
            var container = _game.Container;
            var aiming = container.Resolve<Aiming>();
            aiming.Begin(hero, place, bar[place]);
            var watched = container.Resolve<WatchedLocation>();
            var local = entityManager.GetComponentData<LocalTransform>(hero).Position.xy - watched.Origin + offset;
            var scene = container.Resolve<PresentationScene>();
            aiming.Point(scene.Camera.WorldToScreenPoint(scene.ViewRoot.TransformPoint(container.Resolve<IsoProjection>().ToView(local))), isOverUi: false);
            Assert.That(container.Resolve<AimedPlaceReader>().TryRead(out var aimed), Is.True, "aimed at a place");
            Assert.That(aimed.IsBlocked, Is.EqualTo(isBlocked), "a wall in the way");
            yield return null;
            Assert.That(aiming.IsOn, Is.True, "still aimed: the skill can be used");
            Assert.That(container.Resolve<AimShape>().IsShown, Is.True, "its shape");
            container.Resolve<Canvas>().enabled = true;
            Assert.That(Object.FindAnyObjectByType<BottomBarView>().Slots[place].Lit.enabled, Is.True, "the frame of its slot");
        }

        /// <summary>A shot with an area of its own.</summary>
        private bool IsBurst(ref ContentBlob content, ContentId id)
        {
            ref var skill = ref content.Skills[content.FindSkill(id)];
            return skill.IsShot && skill.AreaRadius > 0f;
        }

        private float RangeOf(ContentId skill)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            return content.Skills[content.FindSkill(skill)].AtLevel(1).Range;
        }

        /// <summary>The first shot with an area of its own that the hero knows.</summary>
        private ContentId BurstOf(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            foreach (var known in entityManager.GetBuffer<KnownSkill>(hero, true))
            {
                if (IsBurst(ref content, known.SkillId))
                {
                    return known.SkillId;
                }
            }

            Assert.Fail("the hero knows a shot that bursts");
            return default;
        }

        /// <summary>The first shot the hero knows whose effect deals damage over time.</summary>
        private ContentId OverTimeShotOf(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            foreach (var known in entityManager.GetBuffer<KnownSkill>(hero, true))
            {
                ref var skill = ref content.Skills[content.FindSkill(known.SkillId)];
                int effect = content.FindEffect(skill.EffectId);
                if (skill.IsShot && effect >= 0 && content.Effects[effect].HasHits)
                {
                    return known.SkillId;
                }
            }

            Assert.Fail("the hero knows a shot that leaves damage over time");
            return default;
        }

        /// <summary>The first shot the hero knows that its gear allows, and the first that it doesn't.</summary>
        private (ContentId Usable, ContentId Unusable) ShotsOf(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            var rule = default(SkillRequirements);
            var gear = rule.GearOf(entityManager.GetBuffer<EquipmentSlot>(hero, true), ref content);
            ContentId usable = default, unusable = default;
            foreach (var known in entityManager.GetBuffer<KnownSkill>(hero, true))
            {
                ref var skill = ref content.Skills[content.FindSkill(known.SkillId)];
                if (skill.IsShot && rule.AreMet(ref skill, gear))
                {
                    usable = usable.IsNone ? skill.Id : usable;
                }
                else if (skill.IsShot)
                {
                    unusable = unusable.IsNone ? skill.Id : unusable;
                }
            }

            Assert.That(usable.IsNone || unusable.IsNone, Is.False, "a shot for the bow in hand and one for another bow");
            return (usable, unusable);
        }

        /// <summary>A setup shortcut: the first weapon by rank that meets the skill's needs in the hero's hands (<see cref="ArmWith"/>).</summary>
        private void ArmFor(Entity hero, ContentId skill)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            ArmWith(hero, content.Skills[content.FindSkill(skill)].Weapons);
        }

        /// <summary>A setup shortcut: the first weapon by rank of the needed types in the hero's hands; whoever changed the gear first puts it back.</summary>
        private void ArmWith(Entity hero, WeaponType needed)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            int best = -1;
            for (int i = 0; i < content.Items.Length; i++)
            {
                if ((content.Items[i].Weapon & needed) != 0 && (best < 0 || content.Items[i].Rank < content.Items[best].Rank))
                {
                    best = i;
                }
            }

            Assert.That(best, Is.GreaterThanOrEqualTo(0), "a weapon of the needed types");
            Arm(entityManager.GetBuffer<EquipmentSlot>(hero), content.Items[best].Id);
            entityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
        }

        /// <summary>The hero uses the skill from its bar on the target with full mana, and the picture is taken with its arrow in the air.</summary>
        private IEnumerator ShootOnItsWay(Entity hero, ContentId skill, Entity target, string name)
        {
            SetMana(hero, 100);
            // An earlier stop may have used the skill.
            _game.World.EntityManager.GetBuffer<SkillCooldown>(hero).Clear();
            var bar = _game.World.EntityManager.GetBuffer<SkillBarSlot>(hero, true).ToNativeArray(Unity.Collections.Allocator.Temp).ToArray();
            int place = Array.FindIndex(bar, slot => slot.SkillId == skill);
            _game.Container.Resolve<ISimCommandSender>().UseSkillBarSlot(hero, place, skill, default, new SkillAim { Kind = AimKind.Unit, Unit = target });
            yield return WaitUntil(() => IsInTheAir(hero, skill), "the shot is in the air");
            // Stopped as it leaves the hands, then one tick on its way: an arrow needs only a few to arrive.
            Time.timeScale = 0f;
            yield return _game.NextTick();
            yield return Frames(2);
            AssertOpenWindows(0);
            Shoot(name);
        }

        /// <summary>The living enemy nearest to the hero in its location whose basic attack is a shot, and that shot.</summary>
        private (Entity Shooter, ContentId Shot) NearestShooter(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            var place = entityManager.GetComponentData<LocalTransform>(hero).Position;
            var nearest = (Shooter: Entity.Null, Shot: default(ContentId));
            float least = float.MaxValue;
            foreach (var unit in _game.Living(entityManager.GetSharedComponent<LocationId>(hero).Index))
            {
                if (!entityManager.HasComponent<EnemyUnit>(unit))
                {
                    continue;
                }

                var attack = content.Enemies[content.FindEnemy(entityManager.GetComponentData<EnemyUnit>(unit).DefinitionId)].BasicAttackSkillId;
                float distance = math.distance(place, entityManager.GetComponentData<LocalTransform>(unit).Position);
                if (content.Skills[content.FindSkill(attack)].IsShot && distance < least)
                {
                    least = distance;
                    nearest = (unit, attack);
                }
            }

            Assert.That(nearest.Shooter, Is.Not.EqualTo(Entity.Null), "the location has an enemy that shoots");
            return nearest;
        }

        /// <summary>
        /// A setup shortcut: the hero, whole, stands down the screen from the enemy, within its shot. The tear-down puts the hero back
        /// and lets everyone decide again.
        /// </summary>
        private void StandBefore(Entity hero, Entity enemy)
        {
            var entityManager = _game.World.EntityManager;
            var transform = entityManager.GetComponentData<LocalTransform>(hero);
            var health = entityManager.GetComponentData<Health>(hero);
            _restore += () =>
            {
                _game.SetDecisions(true);
                if (entityManager.Exists(hero))
                {
                    entityManager.SetComponentData(hero, transform);
                    entityManager.SetComponentData(hero, health);
                }
            };
            var place = entityManager.GetComponentData<LocalTransform>(enemy);
            place.Position.xy += OnScreen(-2.2f, -2f);
            entityManager.SetComponentData(hero, place);
            entityManager.SetComponentData(hero, new Health { Current = MaxHpOf(hero) });
            entityManager.SetComponentEnabled<MoveIntent>(hero, false);
            entityManager.SetComponentEnabled<Swing>(hero, false);
        }

        private Entity Toughest(List<Entity> units)
        {
            var entityManager = _game.World.EntityManager;
            units.Sort((a, b) => entityManager.GetComponentData<Health>(b).Current.CompareTo(entityManager.GetComponentData<Health>(a).Current));
            return units[0];
        }

        /// <summary>Whether an arrow of the skill the hero shot is on its way.</summary>
        private bool IsInTheAir(Entity hero, ContentId skill)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Projectile>());
            using var shots = query.ToComponentDataArray<Projectile>(Unity.Collections.Allocator.Temp);
            foreach (var shot in shots)
            {
                if (shot.Source == hero && shot.SkillId == skill)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The camera as close as the player can bring it; the tear-down puts its distance back.</summary>
        private void ZoomIn()
        {
            var rig = _game.Container.Resolve<CameraRig>();
            var config = _game.Container.Resolve<PresentationConfig>();
            float previous = rig.CurrentZoom;
            _restore += () => rig.Zoom((previous - rig.CurrentZoom) / config.ZoomStep);
            rig.Zoom((config.MinZoom - previous) / config.ZoomStep);
        }

        private void AssertHelmetDrawn(Entity unit, bool isDrawn)
        {
            Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(unit, out var view), Is.True, "the hero is drawn");
            Assert.That(view!.Renderers[(int)UnitLayer.Helmet].enabled, Is.EqualTo(isDrawn), "its helmet");
            Assert.That(view.Renderers[(int)UnitLayer.Hair].enabled, Is.EqualTo(!isDrawn), "its hair");
        }

        /// <summary>One enemy of every kind, side by side up the screen from the hero, clear of the trees below it.</summary>
        private List<Entity> LineUpEnemies(Entity hero)
        {
            const float Spacing = 1.6f;
            var kinds = EnemyKinds();
            int count = kinds.Count;
            var row = new (int Kind, float2 Offset)[count];
            for (int i = 0; i < count; i++)
            {
                row[i] = (kinds[i], OnScreen((i - (count - 1) / 2f) * Spacing, 4f));
            }

            return SpawnEnemies(hero, row);
        }

        /// <summary>
        /// A setup shortcut (<see cref="GameScenes.SpawnEnemy"/>): one enemy for each entry, of the kind at that index of the
        /// content, at that offset from the unit, in the same order. The tear-down takes them away.
        /// </summary>
        private List<Entity> SpawnEnemies(Entity beside, IReadOnlyList<(int Kind, float2 Offset)> places)
        {
            var entityManager = _game.World.EntityManager;
            var middle = entityManager.GetComponentData<LocalTransform>(beside).Position.xy;
            int location = entityManager.GetSharedComponent<LocationId>(beside).Index;
            var spawned = new List<Entity>();
            _restore += () =>
            {
                foreach (var unit in spawned)
                {
                    if (entityManager.Exists(unit))
                    {
                        entityManager.DestroyEntity(unit);
                    }
                }
            };
            foreach (var (kind, offset) in places)
            {
                spawned.Add(_game.SpawnEnemy(kind, location, middle + offset));
            }

            return spawned;
        }

        /// <summary>The kinds of enemies that act, by their index in the content: every one but a dummy.</summary>
        private List<int> EnemyKinds()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var enemies = ref query.GetSingleton<ContentDatabase>().Blob.Value.Enemies;
            var kinds = new List<int>();
            for (int i = 0; i < enemies.Length; i++)
            {
                if (!enemies[i].IsDummy)
                {
                    kinds.Add(i);
                }
            }

            return kinds;
        }

        private int KindOf(string enemy)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            return query.GetSingleton<ContentDatabase>().Blob.Value.FindEnemy(new ContentId(enemy));
        }

        /// <summary>The content's first enemy whose swing leaves a trail.</summary>
        private int KindWithTrail()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var enemies = ref query.GetSingleton<ContentDatabase>().Blob.Value.Enemies;
            var looks = _game.Container.Resolve<UnitLooks>();
            for (int i = 0; i < enemies.Length; i++)
            {
                if (looks.ForEnemy(enemies[i].Id, 0).Trail != SwingTrail.None)
                {
                    return i;
                }
            }

            Assert.Fail("an enemy whose swing leaves a trail");
            return -1;
        }

        /// <summary>Enemies of every kind in turn, evenly around the unit at this distance, the first at its right.</summary>
        private (int Kind, float2 Offset)[] RingOfEnemies(float radius)
        {
            const int Count = 8;
            var kinds = EnemyKinds();
            var ring = new (int Kind, float2 Offset)[Count];
            for (int i = 0; i < Count; i++)
            {
                math.sincos(math.PI * 2f * i / Count - math.PI / 4f, out float y, out float x);
                ring[i] = (kinds[i % kinds.Count], new float2(x, y) * radius);
            }

            return ring;
        }

        /// <summary>
        /// The hero alone on the widest open ground of the location, whole, standing, and the game still between the test's
        /// steps, each frame as long as the others. The enemies and the loot are out of the world, nobody decides or spawns,
        /// and the canvas and the regeneration's numbers, which go by when the game started, aren't drawn. All of it is put back after.
        /// </summary>
        /// <param name="ground">Where the hero stands, in world positions; <see cref="WidestOpenGround"/> by default.</param>
        private IEnumerator StageFight(Entity hero, Func<NavGridView, float2>? ground = null)
        {
            var entityManager = _game.World.EntityManager;
            int location = entityManager.GetSharedComponent<LocationId>(hero).Index;
            SetSpawns(false);
            _game.SetDecisions(false);
            _restore += () =>
            {
                _game.SetDecisions(true);
                SetSpawns(true);
            };
            TakeAwayOthers(location);

            HideCanvas();
            var settings = _game.Container.Resolve<GameSettings>();
            bool showedRegen = settings.ShowRegenNumbers;
            settings.ShowRegenNumbers = false;
            _restore += () => settings.ShowRegenNumbers = showedRegen;

            var transform = entityManager.GetComponentData<LocalTransform>(hero);
            var health = entityManager.GetComponentData<Health>(hero);
            _restore += () =>
            {
                // No unit when a stop that kills it failed halfway.
                if (entityManager.HasComponent<LocalTransform>(hero))
                {
                    entityManager.SetComponentData(hero, transform);
                    entityManager.SetComponentData(hero, health);
                }
            };
            _game.Stand(hero, (ground ?? WidestOpenGround)(_game.NavGrid(_game.FindLocation(location))));
            entityManager.SetComponentData(hero, new Health { Current = MaxHpOf(hero) });

            Time.captureDeltaTime = StagedFrameSeconds;
            // The camera comes to rest and what the fight before left is gone.
            yield return Step(ClearSeconds + SettleSeconds * 3f);
            yield return WaitUntil(() => _game.Container.Resolve<UnitViews>().CorpseCount == 0, "the corpses are gone");
            Time.timeScale = 0f;
        }

        /// <summary>
        /// A picture of an edge: the camera at that zoom over a local position. The place, the cells given and props past the
        /// map must be on it.
        /// </summary>
        private IEnumerator ShootEdge(string name, float zoom, float2 place, params float2[] shown)
        {
            yield return LookAt(zoom, place);
            AssertOpenWindows(0);
            var view = View();
            Assert.That(view.Shows(place), Is.True, $"{name}: {place} is on the screen");
            foreach (var cell in shown)
            {
                Assert.That(view.Shows(cell), Is.True, $"{name}: {cell} is on the screen");
            }

            var map = _game.Container.Resolve<MapView>().Instance;
            Assert.That(map, Is.Not.Null, "the map is drawn");
            var scenery = new BorderScenery(map!, _game.Outline(), _game.Container.Resolve<WatchedLocation>().Size, _game.Tufts());
            Assert.That(scenery.CountOver(view.MiddleCell, view.CellOffsets()).EdgeProps, Is.GreaterThan(0), $"{name}: the forest past the map is on the screen");
            Shoot(name);
        }

        /// <summary>
        /// Numbered frames of the paused game, WindFrameSeconds apart in real time (Time.captureDeltaTime doesn't change unscaled
        /// time, which the wind runs on). They become PNGs only after the last one, since encoding takes longer than a frame may;
        /// a late one is taken when it comes, and the largest gap is printed, so the film can be judged. The gaps are the drawn wind's own
        /// clock, not the captures' times: the game writes it after this coroutine has run, so a picture shows the frame before.
        /// </summary>
        private IEnumerator RecordWind(string name, float zoom, float2 place)
        {
            yield return LookAt(zoom, place);
            AssertOpenWindows(0);
            Time.timeScale = 0f;
            yield return Frames(2);
            yield return Record(name);
        }

        /// <summary>The next frames on the screen, as far apart in real time as a GIF's, as name-NN in screenshots/wind/.</summary>
        private IEnumerator Record(string name)
        {
            var camera = _game.Container.Resolve<PresentationScene>().Camera;
            var wind = _game.Container.Resolve<Wind>();
            float period = (float)wind.ClockPeriod;
            var pictures = new List<Texture2D>(WindFrames);
            try
            {
                float start = Time.unscaledTime;
                float last = 0f;
                float length = 0f;
                float largestGap = 0f;
                for (int i = 0; i < WindFrames; i++)
                {
                    // At least one game frame between two pictures, also after a late one.
                    do
                    {
                        yield return null;
                    }
                    while (Time.unscaledTime < start + i * WindFrameSeconds);

                    pictures.Add(_game.Capture(camera));
                    float clock = wind.PlantMaterial.GetFloat("_WindTime");
                    if (i > 0)
                    {
                        // The clock may have started again in between.
                        float gap = Mathf.Repeat(clock - last, period);
                        length += gap;
                        largestGap = Mathf.Max(largestGap, gap);
                    }

                    last = clock;
                }

                float recorded = Time.realtimeSinceStartup;
                Assert.That((pictures[0].width, pictures[0].height), Is.EqualTo((Width, Height)));
                Assert.That(IsSamePicture(pictures[0], pictures[^1]), Is.False, $"{name}: the plants moved");
                for (int i = 0; i < WindFrames; i++)
                {
                    _game.Save(pictures[i], $"screenshots/wind/{name}-{i:00}.png");
                    Object.Destroy(pictures[i]);
                    yield return null;
                }

                TestContext.WriteLine($"[Wind] {name}: {WindFrames} frames over {length:F2} s of wind, wanted {WindFrameSeconds * 1000f:F0} ms apart, the largest gap {largestGap * 1000f:F0} ms; written in {Time.realtimeSinceStartup - recorded:F1} s");
            }
            finally
            {
                foreach (var picture in pictures)
                {
                    // Null: written and destroyed already.
                    if (picture != null)
                    {
                        Object.Destroy(picture);
                    }
                }
            }
        }

        /// <summary>Moves them all by the same step in each of some ticks, so that they walk, and stops in the middle of the last one.</summary>
        /// <param name="step">In cells; a unit walks from <see cref="PresentationConfig.MoveThreshold"/> on.</param>
        private IEnumerator WalkALine(List<Entity> units, float2 step)
        {
            var entityManager = _game.World.EntityManager;
            for (int i = 0; i < LineSteps; i++)
            {
                foreach (var unit in units)
                {
                    _game.Stand(unit, entityManager.GetComponentData<LocalTransform>(unit).Position.xy + step);
                }

                yield return _game.NextTick();
            }

            Time.timeScale = 0f;
        }

        private void PrintWading(string name)
        {
            var steps = _game.Container.Resolve<WaterSteps>();
            Assert.That(steps.WadingCount, Is.GreaterThan(0), "somebody wades");
            TestContext.WriteLine($"[Ford] {name}: {steps.WadingCount} wade, {steps.SplashCount} splashes");
        }

        /// <summary>The first item of the content that is worn, to lie on the ground.</summary>
        private ContentId FirstLoot()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            for (int i = 0; i < content.Items.Length; i++)
            {
                if (content.Items[i].MaxStack == 1)
                {
                    return content.Items[i].Id;
                }
            }

            Assert.Fail("no item that doesn't stack");
            return default;
        }

        /// <summary>The picture, and beside it, as name-close, so much of its middle enlarged <see cref="CloseScale"/> times, pixel by pixel.</summary>
        /// <param name="rise">How many pixels above the picture's middle.</param>
        private void ShootClose(string name, Vector2Int size, int rise = 0)
        {
            Shoot(name);
            var picture = _game.Capture(_game.Container.Resolve<PresentationScene>().Camera);
            var close = new Texture2D(size.x * CloseScale, size.y * CloseScale, TextureFormat.RGB24, false);
            try
            {
                var from = picture.GetPixels32();
                var to = new Color32[close.width * close.height];
                int left = (picture.width - size.x) / 2;
                int low = (picture.height - size.y) / 2 + rise;
                for (int i = 0; i < to.Length; i++)
                {
                    to[i] = from[(low + i / close.width / CloseScale) * picture.width + left + i % close.width / CloseScale];
                }

                close.SetPixels32(to);
                _game.Save(close, $"screenshots/{name}-close.png");
            }
            finally
            {
                Object.Destroy(picture);
                Object.Destroy(close);
            }
        }

        /// <summary>The middles of the field's bridge and of its ford on the greater x side of it.</summary>
        private (float2 Bridge, float2 Ford) BridgeAndFord()
        {
            var bridge = MiddleOf(CellsOf(tile => tile.Water == WaterDepth.Covered));
            return (bridge, MiddleOf(CellsOf(tile => tile.Water == WaterDepth.Shallow).Where(cell => cell.x > bridge.x).ToList()));
        }

        /// <summary>The painted map's cells of such ground, by row.</summary>
        private List<int2> CellsOf(Func<MapTile, bool> isWanted)
        {
            var ground = _game.PaintedMap().Ground;
            var cells = new List<int2>();
            foreach (var cell in ground.cellBounds.allPositionsWithin)
            {
                if (ground.GetTile(cell) is MapTile tile && isWanted(tile))
                {
                    cells.Add(new int2(cell.x, cell.y));
                }
            }

            Assert.That(cells, Is.Not.Empty, "such ground on the map");
            return cells;
        }

        /// <summary>The middles, as local positions, of the painted map's cells with a wall tile whose name starts so.</summary>
        private List<float2> CellsOfWalls(string name)
        {
            var walls = _game.PaintedMap().Walls;
            var cells = new List<float2>();
            foreach (var cell in walls.cellBounds.allPositionsWithin)
            {
                if (walls.GetTile(cell) is { } tile && tile.name.StartsWith(name, StringComparison.Ordinal))
                {
                    cells.Add(new float2(cell.x, cell.y) + 0.5f);
                }
            }

            Assert.That(cells, Is.Not.Empty, "such walls on the map");
            return cells;
        }

        /// <summary>Where the watched location's living enemies of this kind stand, as local positions.</summary>
        private List<float2> PlacesOf(string enemy)
        {
            var entityManager = _game.World.EntityManager;
            var watched = _game.Container.Resolve<WatchedLocation>();
            var kind = new ContentId(enemy);
            return _game.Living(watched.Index)
                .Where(unit => entityManager.HasComponent<EnemyUnit>(unit) && entityManager.GetComponentData<EnemyUnit>(unit).DefinitionId == kind)
                .Select(unit => entityManager.GetComponentData<LocalTransform>(unit).Position.xy - watched.Origin)
                .ToList();
        }

        /// <summary>The middle, as a local position, of the cell nearest to the middle of them all.</summary>
        private float2 MiddleOf(List<int2> cells)
        {
            var middle = new float2((float)cells.Average(cell => cell.x), (float)cells.Average(cell => cell.y));
            return (float2)cells.OrderBy(cell => math.distancesq(cell, middle)).First() + 0.5f;
        }

        /// <summary>The middle, as a local position, of an open cell straight up the screen from reeds in one of these waters; the first by row.</summary>
        private float2 BehindReeds(List<int2> water)
        {
            var map = _game.PaintedMap();
            var reeds = water.Where(cell => map.Decor.GetTile(new Vector3Int(cell.x, cell.y, 0)) is { } tile && tile.name.StartsWith("reeds", StringComparison.Ordinal));
            foreach (var cell in reeds)
            {
                var behind = cell + 1;
                if (!water.Contains(behind) && !map.Walls.HasTile(new Vector3Int(behind.x, behind.y, 0)))
                {
                    return (float2)behind + 0.5f;
                }
            }

            Assert.Fail("reeds on a far shore");
            return float2.zero;
        }

        /// <summary>The walk spot of the village in the highest of such tall tiles; the first by its number of equals.</summary>
        private int SpotIn(Func<MapTile, bool> isWanted)
        {
            var decor = _game.PaintedMap().Decor;
            var spots = _game.Container.Resolve<HubWalkers>().Spots;
            int found = -1;
            double highest = 0.0;
            for (int spot = 0; spot < spots.Count; spot++)
            {
                var cell = spots.CellOf(spot);
                if (decor.GetTile(new Vector3Int(cell.x, cell.y, 0)) is MapTile { Clumps: { Length: > 0 } } tile && isWanted(tile))
                {
                    double height = tile.Clumps.Average(clump => clump.rect.height);
                    if (height > highest)
                    {
                        found = spot;
                        highest = height;
                    }
                }
            }

            Assert.That(found, Is.GreaterThanOrEqualTo(0), "a walk spot in such a patch");
            return found;
        }

        /// <summary>A setup shortcut: a walker arrives at a walk spot at once, without the walk there, and stands until well after its picture.</summary>
        private IEnumerator PutAt(Walker walker, int spot)
        {
            walker.Position = _game.Container.Resolve<HubWalkers>().Spots.CenterOf(spot);
            walker.Target = spot;
            yield return WaitUntil(() => walker.Target < 0, "the walker arrives");
            walker.IdleLeft = 2f * WaitSeconds;
        }

        private void AssertStandsAt(Walker walker, int spot)
        {
            Assert.That(walker.Spot, Is.EqualTo(spot), "the walker is at the spot");
            Assert.That(walker.Target, Is.LessThan(0), "and stands");
        }

        /// <summary>The middle, as a local position, of the watched map's largest patch of tall grass of the lowest or the highest kind.</summary>
        private float2 MiddleOfGrass(bool isHighest)
        {
            var decor = _game.PaintedMap().Decor;
            var used = new TileBase[decor.GetUsedTilesCount()];
            decor.GetUsedTilesNonAlloc(used);
            var kinds = used.OfType<MapTile>().Where(tile => tile.Clumps.Length > 0 && !tile.IsSown).OrderBy(tile => tile.Clumps.Average(clump => clump.rect.height)).ToList();
            Assert.That(kinds, Is.Not.Empty, "tall grass on the map");
            var kind = isHighest ? kinds[^1] : kinds[0];
            return MiddleOfClumps(tile => tile == kind);
        }

        /// <summary>The middle of the cell with the widest square of such tall tiles around it that nothing blocks; the first by row of equals.</summary>
        private float2 MiddleOfClumps(Func<MapTile, bool> isWanted)
        {
            var map = _game.PaintedMap();
            var cells = new HashSet<int2>();
            foreach (var cell in map.Decor.cellBounds.allPositionsWithin)
            {
                if (map.Decor.GetTile(cell) is MapTile { Clumps: { Length: > 0 } } tile && isWanted(tile) && !map.Walls.HasTile(cell))
                {
                    cells.Add(new int2(cell.x, cell.y));
                }
            }

            Assert.That(cells, Is.Not.Empty, "such a patch on the map");
            int widest = -1;
            var middle = int2.zero;
            foreach (var cell in cells)
            {
                int around = 0;
                while (IsWhole(cell, around + 1))
                {
                    around++;
                }

                if (around > widest)
                {
                    widest = around;
                    middle = cell;
                }
            }

            return (float2)middle + 0.5f;

            bool IsWhole(int2 cell, int reach)
            {
                for (int y = -reach; y <= reach; y++)
                {
                    for (int x = -reach; x <= reach; x++)
                    {
                        if (!cells.Contains(cell + new int2(x, y)))
                        {
                            return false;
                        }
                    }
                }

                return true;
            }
        }

        /// <summary>
        /// The camera at a zoom over a local position of the drawn map, at rest; it can't leave the map's outline. The tear-down
        /// puts the zoom back and lets it follow the hero.
        /// </summary>
        private IEnumerator LookAt(float zoom, float2 place)
        {
            var rig = _game.Container.Resolve<CameraRig>();
            var config = _game.Container.Resolve<PresentationConfig>();
            float previous = rig.CurrentZoom;
            Action undo = () =>
            {
                rig.Zoom((previous - rig.CurrentZoom) / config.ZoomStep);
                rig.Follow();
            };
            // Before the earlier ones, so of several looks the first one's zoom is the last put back.
            _restore = undo + _restore;
            rig.Zoom((zoom - rig.CurrentZoom) / config.ZoomStep);
            Time.timeScale = 1f;
            var view = View();
            view.LookAt(place);
            yield return view.Settle(() => null);
        }

        /// <summary>As <see cref="LookAt"/>, until the tall plants there are built too.</summary>
        private IEnumerator LookAtBuilt(float zoom, float2 place)
        {
            yield return LookAt(zoom, place);
            yield return _game.SettleMeadows();
        }

        private MapScreen View()
        {
            var container = _game.Container;
            return new MapScreen(container.Resolve<PresentationScene>(), container.Resolve<PresentationConfig>(), container.Resolve<IsoProjection>(), container.Resolve<CameraRig>());
        }

        /// <summary>The middles of the cells where the watched map's roads leave it, and of the next ones, past the map.</summary>
        private float2[] RoadCells()
        {
            var cells = new List<float2>();
            foreach (var road in _game.Edges().Roads)
            {
                cells.Add((float2)road.Cell + 0.5f);
                cells.Add((float2)(road.Cell + road.Step) + 0.5f);
            }

            Assert.That(cells, Is.Not.Empty, "a road leaves the map");
            return cells.ToArray();
        }

        /// <summary>
        /// The middle of the walkable cell near the field's two low sides where most props stand over the unit, with ground for
        /// another one at the offset and a tree of the forest past the map over both; the first by row of equals. A local position.
        /// </summary>
        private float2 MostCoveredByLowSide(Entity unit, float2 beside)
        {
            const int Reach = 12;
            var grid = _game.NavGrid(_game.FindLocation(_game.Container.Resolve<WatchedLocation>().Index));
            var outline = _game.Outline();
            float2 best = default;
            int most = 0;
            for (int y = 0; y < grid.Size.y; y++)
            {
                for (int x = 0; x < grid.Size.x; x++)
                {
                    var cell = new int2(x, y);
                    var place = (float2)cell + 0.5f;
                    if (math.cmin(cell) >= Reach || outline.Distance(place) > 0f || !grid.IsWalkable(cell) || !grid.IsWalkable((int2)math.floor(place + beside)))
                    {
                        continue;
                    }

                    var over = PropsOver(unit, place);
                    if (over.Count > most && HasStripProp(over) && HasStripProp(PropsOver(unit, place + beside)))
                    {
                        (most, best) = (over.Count, place);
                    }
                }
            }

            Assert.That(most, Is.GreaterThan(1), "a place under several trees by the low side");
            return best;
        }

        /// <summary>The numbers of the drawn props that would stand over a unit if it stood at a local position.</summary>
        private List<int> PropsOver(Entity unit, float2 place)
        {
            foreach (var visible in _game.Container.Resolve<UnitViews>().Visible)
            {
                if (visible.Entity == unit)
                {
                    var feet = (Vector2)_game.Container.Resolve<IsoProjection>().ToView(place);
                    var body = visible.PickBounds;
                    body.position += feet - visible.Feet;
                    var over = new List<int>();
                    _game.Container.Resolve<PropIndex>().FindCovering(body, feet, over);
                    return over;
                }
            }

            Assert.Fail("the unit is drawn");
            return new List<int>();
        }

        private bool HasStripProp(List<int> props)
        {
            var index = _game.Container.Resolve<PropIndex>();
            return props.Exists(prop => index.CellOf(prop).x < 0 || index.CellOf(prop).y < 0);
        }

        /// <summary>The unit is drawn on the screen under a tree of the forest past the map, and everything over it is see-through.</summary>
        private void AssertBehindTrees(Entity unit, string what)
        {
            var origin = _game.Container.Resolve<WatchedLocation>().Origin;
            var place = _game.World.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy - origin;
            Assert.That(View().Shows(place), Is.True, $"{what} is on the screen");
            var over = PropsOver(unit, place);
            Assert.That(HasStripProp(over), Is.True, $"a tree past the map over {what}");
            var index = _game.Container.Resolve<PropIndex>();
            var walls = _game.Container.Resolve<MapView>().Instance!.Walls;
            float alpha = _game.Container.Resolve<PresentationConfig>().PropFadeAlpha;
            foreach (int prop in over)
            {
                Assert.That(walls.GetColor(index.CellOf(prop)).a, Is.LessThanOrEqualTo(alpha + 0.01f), $"the tree at {index.CellOf(prop)} over {what} is see-through");
            }
        }

        /// <summary>The first location a group can be sent to whose edge is a row of walls.</summary>
        private ContentId FirstWalled()
        {
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            foreach (var location in _game.Container.Resolve<SendableLocations>().All)
            {
                if (assets.TryGetLocation(location.Id, out var asset) && asset!.Edges.TopLeft != null && asset.Edges.TopLeft.Row.Count > 0)
                {
                    return location.Id;
                }
            }

            Assert.Fail("a location that ends in walls");
            return default;
        }

        /// <summary>The group goes there through the hub, watched; the tear-down recalls it.</summary>
        private IEnumerator EnterLocation(ContentId location)
        {
            var watched = _game.Container.Resolve<WatchedLocation>();
            var sender = _game.Container.Resolve<ISimCommandSender>();
            _isGroupAway = true;
            sender.RecallGroup(_group);
            yield return WaitUntil(() => watched.IsHub, "the group is recalled");
            sender.SendGroup(_group, location);
            yield return WaitUntil(() => watched.IsLocation && watched.Id == location, "the group is in the location");
            yield return _game.FadeEnd();
        }

        /// <summary>Saves the game and opens the main menu at the tour's size; what the stop has of the game is gone then.</summary>
        private IEnumerator LeaveToMenu()
        {
            // The game's camera and canvas, and its world's group.
            _screen!.Dispose();
            _screen = null;
            _group = Entity.Null;
            _scenes.Begin();
            yield return _scenes.Leave();
            // The menu's own first frame scales the canvas for the real screen.
            yield return Frames(2);
            var menu = Object.FindAnyObjectByType<MenuLifetimeScope>().Container;
            int scale = menu.Resolve<UiScale>().ScaleFor(Height);
            // It draws nothing in the game, where the canvas lies over the screen; it goes with the menu.
            MenuCamera().cullingMask = ~0;
            _screen = new CameraScreen(MenuCamera(), menu.Resolve<Canvas>(), menu.Resolve<CanvasScaler>(), Width, Height);
            _screen.Show(scale);
            // The frames take their places a few frames after the canvas has its size.
            yield return Frames(5);
            Assert.That(menu.Resolve<Canvas>().scaleFactor, Is.EqualTo((float)scale), "the menu is drawn at the tour's size");
        }

        private Camera MenuCamera() => Object.FindAnyObjectByType<Camera>();

        private void ShootMenu(string name) => Shoot(name, MenuCamera());

        /// <summary>A save in every slot between the game's own and the last one, each of another class, name, level and day: what the menu reads of a save and nothing more. The tear-down deletes them.</summary>
        private void FillSlots()
        {
            var slots = _scenes.App.Resolve<SaveSlots>();
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            for (int slot = 2; slot < SaveSlots.Count; slot++)
            {
                string path = slots.PathOf(slot);
                Assert.That(File.Exists(path), Is.False, "the slot is free");
                _restore += () => File.Delete(path);
                var save = new SaveGame();
                save.Characters.Add(new CharacterRecord { Id = 1, Name = assets.FemaleNames[slot], ClassId = assets.ClassIds[slot % assets.ClassIds.Count].Value, Level = slot * 3 });
                File.WriteAllText(path, new SaveSerializer().Serialize(save));
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-slot));
            }
        }

        /// <summary>The first quest of the training, who gives it and the location that one stands in.</summary>
        private (ContentId Quest, ContentId Giver, ContentId Location) FirstTraining()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var quests = ref query.GetSingleton<ContentDatabase>().Blob.Value.Quests;
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            for (int i = 0; i < quests.Length; i++)
            {
                if (!quests[i].IsTraining || !quests[i].RequiredQuestId.IsNone)
                {
                    continue;
                }

                var giver = quests[i].GiverId;
                foreach (var location in _game.Container.Resolve<SendableLocations>().All)
                {
                    if (assets.TryGetLocation(location.Id, out var asset) && asset!.Npcs.Exists(place => new ContentId(place.Npc!.name) == giver))
                    {
                        return (quests[i].Id, giver, location.Id);
                    }
                }
            }

            Assert.Fail("a location where the training begins");
            return default;
        }

        /// <summary>How many NPCs the world has this near to one of the watched location, itself too, drawn or not.</summary>
        private int NpcsAround(ContentId id, float radius)
        {
            var middle = _game.Container.Resolve<WatchedLocation>().Origin + NpcOf(id).LocalPosition;
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Npc>(), ComponentType.ReadOnly<LocalTransform>());
            using var places = query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            int count = 0;
            for (int i = 0; i < places.Length; i++)
            {
                count += math.distance(places[i].Position.xy, middle) < radius ? 1 : 0;
            }

            return count;
        }

        private VisibleNpc NpcOf(ContentId id)
        {
            foreach (var npc in _game.Container.Resolve<NpcViews>().Visible)
            {
                if (npc.DefinitionId == id)
                {
                    return npc;
                }
            }

            Assert.Fail("the NPC is drawn in the watched location");
            return default;
        }

        /// <summary>A setup shortcut: <see cref="WriteLog(ContentId, int4)"/>; the tear-down puts back what was in the quest log.</summary>
        private void TakeAlone(ContentId quest)
        {
            var log = QuestLogEntity();
            var taken = _game.World.EntityManager.GetBuffer<ActiveQuest>(log, true).AsNativeArray().ToArray();
            var completed = _game.World.EntityManager.GetBuffer<CompletedQuest>(log, true).AsNativeArray().ToArray();
            WriteLog(quest, default);
            _restore += () => WriteLog(taken, completed);
        }

        /// <summary>A setup shortcut: the whole training claimed and nothing taken; the tear-down puts back what was in the quest log.</summary>
        private void LeaveTrainingBehind()
        {
            var first = new ContentId("bread_for_an_army");
            TakeAlone(first);
            WriteLog(Array.Empty<ActiveQuest>(), QuestsBefore(first));
        }

        /// <summary>Of its plain drops, then of its rare ones.</summary>
        private ContentId[] EveryOtherDrop(WikiFacts facts, ContentId enemy)
        {
            var drops = facts.DropsOf(enemy).Select(drop => drop.ItemId).Concat(facts.RareListsOf(enemy).SelectMany(list => list.Items)).Distinct();
            return drops.Where((_, place) => place % 2 == 0).ToArray();
        }

        /// <summary>How many parts an item's page has besides who drops it.</summary>
        private int PartsOf(WikiFacts facts, WikiKnowledge knowledge, ContentId item)
        {
            return new[]
            {
                facts.RecipesFor(item).Any(knowledge.IsRecipeKnown),
                facts.IsSold(item),
                facts.QuestsGiving(item).Count > 0,
                facts.IsFromDismantling(item),
                facts.RecipesUsing(item).Any(knowledge.IsRecipeKnown),
            }.Count(hasPart => hasPart);
        }

        /// <summary>A setup shortcut: the player has met this enemy only and found these of its drops, which opened the items too; the tear-down puts back what was met and found.</summary>
        private void MeetAlone(ContentId enemy, int kills, ContentId[] found)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<FoundItem>());
            var itemsBefore = query.GetSingletonBuffer<FoundItem>(true).AsNativeArray().ToArray();
            var items = itemsBefore.Concat(found.Select(item => new FoundItem { ItemId = item })).Distinct().ToArray();
            WriteDiscoveries(new[] { new MetEnemy { EnemyId = enemy, Kills = kills } }, found.Select(item => new FoundDrop { EnemyId = enemy, ItemId = item }).ToArray(), items);
        }

        /// <summary>A setup shortcut: the player has met nobody and found these items only; the tear-down puts back what was met and found.</summary>
        private void FindAlone(params ContentId[] found)
        {
            WriteDiscoveries(Array.Empty<MetEnemy>(), Array.Empty<FoundDrop>(), found.Select(item => new FoundItem { ItemId = item }).ToArray());
        }

        private void WriteDiscoveries(MetEnemy[] met, FoundDrop[] drops, FoundItem[] items)
        {
            // Before the earlier ones, so of several calls the first one's state, the player's, is the last put back.
            _restore = _game.WriteDiscoveries(met, drops, items) + _restore;
        }

        /// <summary>A setup shortcut: the village isn't open yet, as in a new game; the tear-down opens it again.</summary>
        private void CloseVillage()
        {
            var entityManager = _game.World.EntityManager;
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadWrite<OpenedLocation>());
            var locations = query.GetSingletonEntity();
            var before = entityManager.GetBuffer<OpenedLocation>(locations, true).AsNativeArray().ToArray();
            Action undo = () => entityManager.GetBuffer<OpenedLocation>(locations).CopyFrom(before);
            _restore = undo + _restore;
            var others = before.Where(place => !(assets.TryGetLocation(place.LocationId, out var asset) && asset.IsHub)).ToArray();
            entityManager.GetBuffer<OpenedLocation>(locations).CopyFrom(others);
        }

        /// <summary>A click on an open entry's row of the wiki, its page drawn.</summary>
        private IEnumerator ChooseEntry(WikiListView list, ContentId entry)
        {
            Click(list.Rows.Single(row => row.gameObject.activeSelf && row.Entry == entry).Button);
            yield return Frames(3);
        }

        /// <summary>The slots of a page's rare lists; a drop's own slot is none of them.</summary>
        private void AssertRareOpenAndClosed(WikiColumn page)
        {
            var slots = page.GetComponentsInChildren<WikiSlotView>().Where(slot => slot.transform.parent == page.SlotTemplate.transform.parent);
            Assert.That(slots.Select(slot => slot.Item.IsNone).Distinct().Count(), Is.EqualTo(2), "open rare slots and closed ones");
        }

        /// <summary>The header as a build without the dev tools has it; the tear-down puts the wrench back.</summary>
        private void TakeWrenchAway(GroupPanelView panel)
        {
            void Show(bool isShown)
            {
                panel.ToolButton.gameObject.SetActive(isShown);
                foreach (var button in new[] { panel.HubButton, panel.GroupsButton, panel.QuestsButton, panel.WikiButton })
                {
                    ((RectTransform)button.transform).anchoredPosition += new Vector2(isShown ? panel.HeaderPitch : -panel.HeaderPitch, 0f);
                }
            }

            Show(false);
            _restore += () => Show(true);
        }

        /// <summary>A setup shortcut: nobody is above this level; the tear-down puts the levels back.</summary>
        private void CapLevels(int level)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>());
            foreach (var character in query.ToEntityArray(Allocator.Temp).ToArray())
            {
                var before = entityManager.GetComponentData<Character>(character);
                if (before.Level <= level)
                {
                    continue;
                }

                entityManager.SetComponentData(character, new Character { ClassId = before.ClassId, Level = level, Xp = before.Xp });
                _restore += () => entityManager.SetComponentData(character, before);
            }
        }

        /// <summary>The quest log as it is once this quest is taken and has this progress, those it comes after claimed. After <see cref="TakeAlone"/>, which puts it back.</summary>
        private void WriteLog(ContentId quest, int4 progress)
        {
            WriteLog(new[] { new ActiveQuest { QuestId = quest, Progress = progress } }, QuestsBefore(quest));
        }

        private void WriteLog(ActiveQuest[] taken, CompletedQuest[] completed)
        {
            var log = QuestLogEntity();
            var actives = _game.World.EntityManager.GetBuffer<ActiveQuest>(log);
            actives.Clear();
            foreach (var one in taken)
            {
                actives.Add(one);
            }

            var dones = _game.World.EntityManager.GetBuffer<CompletedQuest>(log);
            dones.Clear();
            foreach (var one in completed)
            {
                dones.Add(one);
            }
        }

        private Entity QuestLogEntity()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<QuestLog>());
            return query.GetSingletonEntity();
        }

        /// <summary>The quests that had to be claimed before this one, the first of them first.</summary>
        private CompletedQuest[] QuestsBefore(ContentId quest)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            var before = new List<CompletedQuest>();
            var required = content.Quests[content.FindQuest(quest)].RequiredQuestId;
            while (!required.IsNone)
            {
                before.Insert(0, new CompletedQuest { QuestId = required });
                required = content.Quests[content.FindQuest(required)].RequiredQuestId;
            }

            return before.ToArray();
        }

        private bool HasEnemies(int location)
        {
            var entityManager = _game.World.EntityManager;
            return Array.Exists(_game.Living(location), unit => entityManager.GetComponentData<Team>(unit).Value == TeamKind.Enemies);
        }

        /// <summary>Nobody decides anything until the tear-down.</summary>
        private void FreezeDecisions()
        {
            _game.SetDecisions(false);
            _restore += () => _game.SetDecisions(true);
        }

        /// <summary>The user interface isn't drawn until the tear-down.</summary>
        private void HideCanvas()
        {
            var canvas = _game.Container.Resolve<Canvas>();
            canvas.enabled = false;
            _restore += () => canvas.enabled = true;
        }

        /// <summary>The location's enemies and ground items are disabled, so nothing sees them; the tear-down enables them.</summary>
        private void TakeAwayOthers(int location)
        {
            var entityManager = _game.World.EntityManager;
            var taken = new List<Entity>();
            foreach (var unit in _game.Living(location))
            {
                if (entityManager.GetComponentData<Team>(unit).Value == TeamKind.Enemies)
                {
                    taken.Add(unit);
                }
            }

            using var items = entityManager.CreateEntityQuery(ComponentType.ReadOnly<GroundItem>(), ComponentType.ReadOnly<LocationId>());
            items.SetSharedComponentFilter(new LocationId { Index = location });
            using var loot = items.ToEntityArray(Unity.Collections.Allocator.Temp);
            taken.AddRange(loot.ToArray());
            foreach (var one in taken)
            {
                entityManager.SetEnabled(one, false);
            }

            _restore += () =>
            {
                foreach (var one in taken)
                {
                    if (entityManager.Exists(one))
                    {
                        entityManager.SetEnabled(one, true);
                    }
                }
            };
        }

        private void SetSpawns(bool isOn)
        {
            var world = _game.World;
            world.Unmanaged.ResolveSystemStateRef(world.GetExistingSystem<EnemySpawnSystem>()).Enabled = isOn;
        }

        /// <summary>The cell farthest from anything a unit can't walk on, the first of them by row; in world positions.</summary>
        private float2 WidestOpenGround(NavGridView grid)
        {
            int widest = -1;
            var middle = int2.zero;
            for (int y = 0; y < grid.Size.y; y++)
            {
                for (int x = 0; x < grid.Size.x; x++)
                {
                    var cell = new int2(x, y);
                    while (IsOpenAround(grid, cell, widest + 1))
                    {
                        widest++;
                        middle = cell;
                    }
                }
            }

            Assert.That(widest, Is.GreaterThan(2), "open ground for a fight");
            return grid.ToWorld(middle);
        }

        /// <summary>
        /// The cell nearest the map's middle with open ground around it, a cell two to the right on the screen blocked by something
        /// tall (a shot flies over what is low) and open ground behind that one; in world positions.
        /// </summary>
        private float2 BeforeAWall(NavGridView grid)
        {
            var right = (int2)OnScreen(1f, 0f);
            var best = new int2(-1);
            float least = float.MaxValue;
            for (int y = 0; y < grid.Size.y; y++)
            {
                for (int x = 0; x < grid.Size.x; x++)
                {
                    var cell = new int2(x, y);
                    float distance = math.distance((float2)cell, (float2)grid.Size / 2f);
                    if (distance < least && !grid.IsWalkable(cell + (2 * right)) && !grid.IsLow(cell + (2 * right)) && grid.IsWalkable(cell + (3 * right)) && IsOpenAround(grid, cell, 1))
                    {
                        least = distance;
                        best = cell;
                    }
                }
            }

            Assert.That(least, Is.LessThan(float.MaxValue), "a blocked cell between open ones");
            return grid.ToWorld(best);
        }

        /// <summary>The cell nearest the map's middle with open ground around it and that many cells on to the right on the screen; in world positions.</summary>
        /// <param name="isWanted">What each cell of that ground has to be too; any by default.</param>
        private float2 BeforeOpenGround(NavGridView grid, int steps, Func<int2, bool>? isWanted = null)
        {
            var right = (int2)OnScreen(1f, 0f);
            var best = new int2(-1);
            float least = float.MaxValue;
            for (int y = 0; y < grid.Size.y; y++)
            {
                for (int x = 0; x < grid.Size.x; x++)
                {
                    var cell = new int2(x, y);
                    float distance = math.distance((float2)cell, (float2)grid.Size / 2f);
                    if (distance < least && IsOpenRow(grid, cell, right, steps, isWanted))
                    {
                        least = distance;
                        best = cell;
                    }
                }
            }

            Assert.That(least, Is.LessThan(float.MaxValue), "a row of open cells");
            return grid.ToWorld(best);
        }

        private bool IsOpenRow(NavGridView grid, int2 cell, int2 way, int steps, Func<int2, bool>? isWanted)
        {
            for (int step = 0; step <= steps; step++)
            {
                if (!IsOpenAround(grid, cell + (step * way), 1, isWanted))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsOpenAround(NavGridView grid, int2 cell, int radius, Func<int2, bool>? isWanted = null)
        {
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    var near = cell + new int2(x, y);
                    if (!grid.IsWalkable(near) || (isWanted != null && !isWanted(near)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// The attackers swing together and every blow lands in the tick their swings end; then to where a blow shows best.
        /// The swing names no skill, so it only draws, and the damage is the request's: the same number every run.
        /// </summary>
        /// <param name="blocked">Of how many of the blows, the first ones, a shield takes a part; the damage is what is left.</param>
        /// <param name="areParried">Two swords turn every blow aside; the damage is then 0.</param>
        private IEnumerator Strike(IReadOnlyList<(Entity Attacker, Entity Target, int Damage, bool IsCritical)> blows, int blocked = 0, bool areParried = false)
        {
            var entityManager = _game.World.EntityManager;
            // The new ones are drawn, and stand where they were put.
            yield return _game.NextTick();
            yield return _game.NextTick();
            using var clock = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            uint start = clock.GetSingleton<SimClock>().Tick + 1;
            foreach (var blow in blows)
            {
                entityManager.SetComponentData(blow.Attacker, new Swing { Target = blow.Target, StartTick = start, ImpactTick = start + SwingTicks });
                entityManager.SetComponentEnabled<Swing>(blow.Attacker, true);
            }

            for (int i = 0; i < SwingTicks; i++)
            {
                yield return _game.NextTick();
            }

            for (int i = 0; i < blows.Count; i++)
            {
                var blow = blows[i];
                entityManager.AddComponentData(entityManager.CreateEntity(), new DamageRequest { Target = blow.Target, Source = blow.Attacker, Amount = blow.Damage * StatRules.Point, IsCritical = blow.IsCritical, IsBlocked = i < blocked, IsParried = areParried });
            }

            yield return _game.NextTick();
            yield return Step(BlowSeconds);
        }

        /// <summary>
        /// The unit's swing of a skill at an enemy to its right, stopped in the tick before its impact, or after so many of its ticks,
        /// the camera as close as it goes.
        /// </summary>
        private IEnumerator SwingUpToImpact(Entity user, ContentId skill, int ticks = SwingTicks)
        {
            ZoomIn();
            var entityManager = _game.World.EntityManager;
            var target = SpawnSturdyEnemies(user, new[] { (0, OnScreen(2.2f, 0f)) })[0];
            // The new one is drawn, and stands where it was put.
            yield return _game.NextTick();
            yield return _game.NextTick();
            using var clock = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            uint start = clock.GetSingleton<SimClock>().Tick + 1;
            entityManager.SetComponentData(user, new Swing { SkillId = skill, Target = target, Level = 1, StartTick = start, ImpactTick = start + SwingTicks });
            entityManager.SetComponentEnabled<Swing>(user, true);
            for (int i = 0; i < ticks; i++)
            {
                yield return _game.NextTick();
            }
        }

        /// <summary>The unit runs at the target, straight to a side of the screen, and stops halfway with the streaks behind it drawn; the charge isn't over.</summary>
        private IEnumerator ChargeAcross(Entity unit, Entity target, ContentId skill)
        {
            const int StepsDrawn = 3;
            var entityManager = _game.World.EntityManager;
            // The new one is drawn, and the physics knows it.
            yield return _game.NextTick();
            yield return _game.NextTick();
            using var clock = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            uint tick = clock.GetSingleton<SimClock>().Tick;
            entityManager.SetComponentData(unit, new Charge { Target = target, SkillId = skill, Level = 1, EndTick = tick + MostChargeTicks });
            entityManager.SetComponentEnabled<Charge>(unit, true);
            for (int i = 0; i < StepsDrawn; i++)
            {
                yield return _game.NextTick();
            }

            yield return Step(BlowSeconds);
            Assert.That(entityManager.IsComponentEnabled<Charge>(unit), Is.True, "still on the way");
            var streaks = _game.Container.Resolve<PresentationConfig>().HitEffects.ChargeStreaks;
            // Drawn to the right, mirrored for the left.
            Assert.That(IsDrawn(streaks[(SkillAsset.DrawnConeWays - 1) / 2]), Is.True, "the streaks of a way to the side");
        }

        /// <summary>The unit's drawn view plays the motion, on one of the frames its wind-up shows in the last tick before the hit.</summary>
        private void AssertPlays(Entity unit, SwingMotion motion)
        {
            Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(unit, out var view), Is.True, "the unit is drawn");
            Assert.That((view!.Clip, view.Motion), Is.EqualTo((UnitClip.Swing, motion)));
            int hitFrame = view.Look!.SwingOf(motion)!.HitFrames[0];
            int shownInATick = Mathf.CeilToInt(hitFrame / (float)SwingTicks);
            // The tick can start on the edge between two frames.
            int first = hitFrame - shownInATick - (shownInATick > 1 ? 1 : 0);
            Assert.That(view.Frame, Is.InRange(first, hitFrame - 1), "just before the hit");
        }

        /// <summary>
        /// The user's swing starts, lands by the simulation's rules (a shot flies first) and its area is drawn, stopped where
        /// that shows best.
        /// </summary>
        private IEnumerator LandArea(Entity user, Swing swing)
        {
            using var areas = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<AreaHitEvent>());
            yield return Land(user, swing, () => !areas.IsEmptyIgnoreFilter);
            Assert.That(areas.IsEmptyIgnoreFilter, Is.False, "the area landed");
            yield return Step(AreaSeconds);
        }

        /// <summary>The user's swing starts, and the ticks go on until it has landed, or for longer than it can take.</summary>
        private IEnumerator Land(Entity user, Swing swing, Func<bool> hasLanded)
        {
            const int MostTicks = 3 * SwingTicks;
            var entityManager = _game.World.EntityManager;
            // Whom it strikes is drawn, and the physics knows them.
            yield return _game.NextTick();
            yield return _game.NextTick();
            using var clock = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            swing.Level = 1;
            swing.StartTick = clock.GetSingleton<SimClock>().Tick + 1;
            swing.ImpactTick = swing.StartTick + SwingTicks;
            entityManager.SetComponentData(user, swing);
            entityManager.SetComponentEnabled<Swing>(user, true);
            for (int i = 0; i < MostTicks && !hasLanded(); i++)
            {
                yield return _game.NextTick();
            }
        }

        /// <summary>The user's shot, or its area without one, lands on an enemy to its right with others around it, and its clip is drawn.</summary>
        private IEnumerator LandBurst(Entity user, Swing swing)
        {
            swing.Target = SpawnPack(user)[0];
            yield return LandArea(user, swing);
            Assert.That(IsDrawn(_game.Container.Resolve<ContentAssetIndex>().AreaClip(swing.SkillId)), Is.True, "the burst");
        }

        /// <summary>An enemy to the unit's right with others around it; the one in the middle comes first.</summary>
        private List<Entity> SpawnPack(Entity beside)
        {
            var middle = OnScreen(2.2f, 0f);
            var places = new List<(int Kind, float2 Offset)> { (0, middle) };
            foreach (var (kind, offset) in RingOfEnemies(1.1f))
            {
                places.Add((kind, middle + offset));
            }

            return SpawnSturdyEnemies(beside, places);
        }

        /// <summary>The ticks to a cast's impact pass and its light is drawn on each of these, the cast's own gone; then the last light leaves.</summary>
        private IEnumerator ShootLanding(int ticks, AreaClip? light, IEnumerable<Entity> lit, string name)
        {
            for (int i = 0; i <= ticks; i++)
            {
                yield return _game.NextTick();
            }

            yield return Step(LightSeconds);
            Assert.That(light, Is.Not.Null, $"{name}: a clip");
            var places = _game.Container.Resolve<PresentationScene>().ViewRoot.GetComponentsInChildren<SpriteRenderer>()
                .Where(renderer => renderer.enabled && Array.IndexOf(light!.Ground, renderer.sprite) >= 0)
                .Select(renderer => renderer.transform.localPosition).ToArray();
            Assert.That(places, Has.Length.EqualTo(lit.Count()), $"{name}: a light on each");
            Shoot(name);
            yield return Step(ClearSeconds);
        }

        /// <summary>
        /// The unit's cast at another starts with the next tick, as long as the content says; returns its ticks. An area at an enemy
        /// follows it, a cast at a member doesn't.
        /// </summary>
        private int CastAt(Entity user, ContentId skill, Entity target, bool follows = true)
        {
            var entityManager = _game.World.EntityManager;
            using var clock = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            using var database = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref database.GetSingleton<ContentDatabase>().Blob.Value;
            int castTicks = content.Skills[content.FindSkill(skill)].ImpactTicks;
            uint start = clock.GetSingleton<SimClock>().Tick + 1;
            var aim = follows ? new SkillAim { Place = entityManager.GetComponentData<LocalTransform>(target).Position.xy } : default;
            entityManager.SetComponentData(user, new Swing { SkillId = skill, Target = target, Aim = aim, FollowsTarget = follows, Level = 1, StartTick = start, ImpactTick = start + (uint)castTicks });
            entityManager.SetComponentEnabled<Swing>(user, true);
            return castTicks;
        }

        /// <summary>As <see cref="SpawnEnemies"/>, with so much health that no blow kills one.</summary>
        private List<Entity> SpawnSturdyEnemies(Entity beside, IReadOnlyList<(int Kind, float2 Offset)> places)
        {
            var enemies = SpawnEnemies(beside, places);
            enemies.ForEach(_game.MakeSturdy);
            return enemies;
        }

        /// <summary>The content's first skill of this target.</summary>
        private ContentId SkillWith(SkillTarget target)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var skills = ref query.GetSingleton<ContentDatabase>().Blob.Value.Skills;
            for (int i = 0; i < skills.Length; i++)
            {
                if (skills[i].Target == target)
                {
                    return skills[i].Id;
                }
            }

            Assert.Fail($"a skill with target {target}");
            return default;
        }

        /// <summary>The content's first skill whose effect is a taunt.</summary>
        private ContentId TauntSkill()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            for (int i = 0; i < content.Skills.Length; i++)
            {
                int effect = content.FindEffect(content.Skills[i].EffectId);
                if (effect >= 0 && content.Effects[effect].IsTaunt)
                {
                    return content.Skills[i].Id;
                }
            }

            Assert.Fail("a taunt");
            return default;
        }

        private bool IsAllyHeal(ref SkillBlob skill) => skill.Target == SkillTarget.Ally && skill.Heals;

        private bool IsGroupHeal(ref SkillBlob skill) => skill.Target == SkillTarget.Group && skill.Heals;

        private bool IsManaForAlly(ref SkillBlob skill) => skill.Target == SkillTarget.Ally && skill.RestoresMana;

        private bool IsGroupBuff(ref SkillBlob skill) => skill.Target == SkillTarget.Group && IsLandingShown(ref skill);

        private bool IsAllyBuff(ref SkillBlob skill) => skill.Target == SkillTarget.Ally && IsLandingShown(ref skill);

        private bool IsLandingShown(ref SkillBlob skill) => _game.Container.Resolve<ContentAssetIndex>().LandingClip(skill.EffectId) != null;

        private ContentId EffectOf(ContentId skill)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            return content.Skills[content.FindSkill(skill)].EffectId;
        }

        /// <summary>The content's first skill that is such a one.</summary>
        private ContentId FirstSkill(SkillChoice isWanted, string wanted)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var skills = ref query.GetSingleton<ContentDatabase>().Blob.Value.Skills;
            for (int i = 0; i < skills.Length; i++)
            {
                if (isWanted(ref skills[i]))
                {
                    return skills[i].Id;
                }
            }

            Assert.Fail(wanted);
            return default;
        }

        /// <summary>Takes an effect and its modifiers off a unit; nothing for one that isn't there any more.</summary>
        private void Drop(Entity unit, ContentId effect)
        {
            var entityManager = _game.World.EntityManager;
            if (!entityManager.HasBuffer<ActiveEffect>(unit))
            {
                return;
            }

            var held = entityManager.GetBuffer<ActiveEffect>(unit);
            for (int i = held.Length - 1; i >= 0; i--)
            {
                if (held[i].EffectId == effect)
                {
                    held.RemoveAt(i);
                }
            }

            new StatModifierEditor(entityManager.GetBuffer<StatModifier>(unit)).RemoveModifiersOf(effect);
            entityManager.SetComponentEnabled<StatsDirty>(unit, true);
        }

        /// <summary>A rect in the canvas's own units.</summary>
        private Rect OnCanvas(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var canvas = _game.Container.Resolve<Canvas>().transform;
            var min = canvas.InverseTransformPoint(corners[0]);
            return new Rect(min, canvas.InverseTransformPoint(corners[2]) - min);
        }

        /// <summary>The content's first skill whose effect launches a shot by itself, that effect and that shot.</summary>
        private (ContentId Skill, ContentId Effect, ContentId Shot) LaunchingBuff()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            for (int i = 0; i < content.Skills.Length; i++)
            {
                int effect = content.Skills[i].EffectId.IsNone ? -1 : content.FindEffect(content.Skills[i].EffectId);
                if (effect >= 0 && !content.Effects[effect].LaunchedSkillId.IsNone)
                {
                    return (content.Skills[i].Id, content.Skills[i].EffectId, content.Effects[effect].LaunchedSkillId);
                }
            }

            Assert.Fail("a buff that launches by itself");
            return default;
        }

        /// <summary>The content's first shot whose effect tints its holder.</summary>
        private ContentId TintingShot()
        {
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var skills = ref query.GetSingleton<ContentDatabase>().Blob.Value.Skills;
            for (int i = 0; i < skills.Length; i++)
            {
                if (skills[i].IsShot && assets.HolderTint(skills[i].EffectId) != Color.white)
                {
                    return skills[i].Id;
                }
            }

            Assert.Fail("a shot that tints whom it hits");
            return default;
        }

        /// <summary>The content's first effect that is such a one.</summary>
        private ContentId FirstEffect(Func<ContentId, bool> isWanted, string wanted)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var effects = ref query.GetSingleton<ContentDatabase>().Blob.Value.Effects;
            for (int i = 0; i < effects.Length; i++)
            {
                if (isWanted(effects[i].Id))
                {
                    return effects[i].Id;
                }
            }

            Assert.Fail(wanted);
            return default;
        }

        private bool LetsAShieldBeside(ref SkillBlob skill) => skill.IsPassive && skill.ShieldBeside != WeaponType.None;

        private bool IsShieldPassive(ref SkillBlob skill) => skill.IsPassive && skill.Weapons == WeaponType.Shield;

        private bool IsShieldBuff(ref SkillBlob skill) => skill.Target == SkillTarget.Self && !skill.IsPassive && !skill.IsToggle && !skill.EffectId.IsNone && skill.Weapons == WeaponType.Shield;

        /// <summary>A character's charge: a beast's needs no weapon.</summary>
        private bool IsCharge(ref SkillBlob skill)
        {
            return skill.IsCharge && skill.Weapons != WeaponType.None;
        }

        private bool PushesAround(ref SkillBlob skill)
        {
            return skill.Target == SkillTarget.EnemiesAround && skill.PushDistance > 0f;
        }

        private bool IsBowRain(ref SkillBlob skill)
        {
            return skill.Weapons == WeaponType.PhysicalBow && IsRain(ref skill);
        }

        private bool IsSpellRain(ref SkillBlob skill)
        {
            return skill.Kind == SkillKind.Magic && IsRain(ref skill);
        }

        /// <summary>An area around its target that lands at the impact.</summary>
        private bool IsRain(ref SkillBlob skill)
        {
            return skill.Target == SkillTarget.Enemy && !skill.IsShot && skill.AreaRadius > 0f;
        }

        /// <summary>The content's first stun, and the kinds of enemies, by their index, that it lands on.</summary>
        private (ContentId Stun, List<int> Kinds) StunAndItsKinds()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            var kinds = new List<int>();
            for (int i = 0; i < content.Enemies.Length; i++)
            {
                if (!content.Enemies[i].IsControlImmune)
                {
                    kinds.Add(i);
                }
            }

            for (int i = 0; i < content.Effects.Length; i++)
            {
                if (content.Effects[i].IsStun)
                {
                    return (content.Effects[i].Id, kinds);
                }
            }

            Assert.Fail("a stun");
            return default;
        }

        /// <summary>The first heal for an ally, the first shot and the first resurrection that the hero knows.</summary>
        private (ContentId Heal, ContentId Shot, ContentId Resurrection) HealerSkillsOf(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            ContentId heal = default, shot = default, resurrection = default;
            foreach (var known in entityManager.GetBuffer<KnownSkill>(hero, true))
            {
                ref var skill = ref content.Skills[content.FindSkill(known.SkillId)];
                heal = heal.IsNone && skill.Target == SkillTarget.Ally && skill.Heals ? skill.Id : heal;
                shot = shot.IsNone && skill.IsShot ? skill.Id : shot;
                resurrection = resurrection.IsNone && skill.Revives ? skill.Id : resurrection;
            }

            Assert.That(heal.IsNone || shot.IsNone || resurrection.IsNone, Is.False, "the hero knows a heal, a shot and a resurrection");
            return (heal, shot, resurrection);
        }

        /// <summary>Opens the hero's skills window on its active skills.</summary>
        private IEnumerator OpenSkills(Entity hero)
        {
            yield return OpenByKey(Key.K);
            // The window reads the gear when it opens, the bar only when the roster walks (a tick), so wait for one.
            yield return _game.NextTick();
            yield return Frames(3);
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(WindowId.Skills, hero), Is.True, "the skills window is open");
        }

        /// <summary>The Learn tab of the hero as a character of the first such class that knows only what its class starts with. The tear-down puts the hero back.</summary>
        private IEnumerator ShootLearnTab(ClassChoice takes, string wanted, string name)
        {
            yield return StartInField();
            var hero = Selected();
            Become(hero, takes, wanted);
            ForgetLearned(hero);
            yield return OpenSkills(hero);
            var view = _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SkillsView>();
            Click(view.Tabs[(int)SkillTab.Learn]);
            view.LearnScroll.verticalNormalizedPosition = 1f;
            yield return Frames(2);
            Assert.That(view.Rows.Count(row => row.gameObject.activeSelf), Is.GreaterThan(1), "the skills to learn");
            Shoot(name);
        }

        /// <summary>The Learn tab's row to the top of its list, or as near as the list's end lets it.</summary>
        private void ScrollToRow(SkillsView view, int place)
        {
            var list = view.LearnScroll;
            float end = Mathf.Max(0f, list.content.rect.height - list.viewport.rect.height);
            list.content.anchoredPosition = new Vector2(0f, Mathf.Min(place * list.Step, end));
        }

        /// <summary>The active skills in the open skills window.</summary>
        private SkillGridView ShownSkills()
        {
            return _game.Container.Resolve<WindowStack>().Layer.GetComponentInChildren<SkillsView>().ActiveGrid;
        }

        /// <summary>The picture of a skill's tooltip in a grid of the skills window, with these words in it.</summary>
        private IEnumerator ShootSkillTip(SkillGridView grid, ContentId skill, string words, string name)
        {
            var slot = SlotOf(grid, skill);
            yield return Hover(slot);
            Assert.That(_game.Container.Resolve<Tooltip>().Description.GetParsedText(), Does.Contain(words), name);
            Shoot(name);
            Leave(slot);
        }

        /// <summary>
        /// A setup shortcut: one of the content's first item used on a trigger in the first free slot of the hero's bag.
        /// Returns the slot; the tear-down empties it.
        /// </summary>
        private int PutInBag(Entity hero, ConsumableTrigger trigger)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var items = ref query.GetSingleton<ContentDatabase>().Blob.Value.Items;
            ContentId item = default;
            for (int i = 0; i < items.Length && item.IsNone; i++)
            {
                item = !items[i].UseSkillId.IsNone && items[i].UseTrigger == trigger ? items[i].Id : default;
            }

            Assert.That(item.IsNone, Is.False, $"an item used on {trigger}");
            var bag = entityManager.GetBuffer<InventorySlot>(hero);
            int free = Array.FindIndex(bag.ToNativeArray(Unity.Collections.Allocator.Temp).ToArray(), slot => slot.IsEmpty);
            Assert.That(free, Is.GreaterThanOrEqualTo(0), "a free slot in the bag");
            var previous = bag[free];
            bag[free] = new InventorySlot { ItemId = item, Count = 1 };
            _restore += () =>
            {
                if (entityManager.Exists(hero))
                {
                    entityManager.GetBuffer<InventorySlot>(hero).ElementAt(free) = previous;
                }
            };
            return free;
        }

        /// <summary>How many of the units have an effect's sign over their heads.</summary>
        private int MarksOver(List<Entity> units)
        {
            var views = _game.Container.Resolve<UnitViews>();
            int count = 0;
            foreach (var unit in units)
            {
                count += views.TryGetView(unit, out var view) && view.Mark != null ? 1 : 0;
            }

            return count;
        }

        /// <summary>The first shot of the content that an upgrade makes burst, and how far that burst reaches.</summary>
        private (ContentId Shot, float Radius) BurstingShot()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            for (int i = 0; i < content.Skills.Length; i++)
            {
                ref var upgrade = ref content.Skills[i];
                if (upgrade.ExtraAreaRadius > 0f && content.Skills[content.FindSkill(upgrade.UpgradedSkillId)].IsShot)
                {
                    return (upgrade.UpgradedSkillId, upgrade.ExtraAreaRadius);
                }
            }

            Assert.Fail("an upgrade that makes a shot burst");
            return default;
        }

        /// <summary>
        /// The physical damage over time that a class's skill lands: burning counts from the magic attack, and poison comes from
        /// enemies alone.
        /// </summary>
        private ContentId Bleeding()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            for (int i = 0; i < content.Classes.Length; i++)
            {
                for (int j = 0; j < content.Classes[i].Learnable.Length; j++)
                {
                    int effect = content.FindEffect(content.Skills[content.FindSkill(content.Classes[i].Learnable[j].SkillId)].EffectId);
                    if (effect >= 0 && content.Effects[effect].HitAttackPercent > 0 && content.Effects[effect].HitMagicAttackPercent == 0)
                    {
                        return content.Effects[effect].Id;
                    }
                }
            }

            Assert.Fail("a class learns a skill that makes its target bleed");
            return default;
        }

        /// <summary>The effect that the content's first upgrade with one adds to its skill.</summary>
        private ContentId ExtraEffect()
        {
            var upgrade = FirstSkill((ref SkillBlob candidate) => !candidate.ExtraEffectId.IsNone, "an upgrade that adds an effect");
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            return content.Skills[content.FindSkill(upgrade)].ExtraEffectId;
        }

        /// <summary>Whether an effect shows a frame of the clip now.</summary>
        private bool IsDrawn(SpriteClip? clip) => IsDrawn(clip?.Frames);

        /// <summary>Whether an area shows a frame of any of its parts now.</summary>
        private bool IsDrawn(AreaClip? clip)
        {
            Assert.That(clip, Is.Not.Null, "the skill has a clip");
            return IsDrawn(clip!.Strips.SelectMany(strip => strip.Frames).Concat(clip.Ground).ToArray());
        }

        private bool IsDrawn(Sprite[]? frames)
        {
            Assert.That(frames, Is.Not.Null, "the skill has a clip");
            foreach (var renderer in _game.Container.Resolve<PresentationScene>().ViewRoot.GetComponentsInChildren<SpriteRenderer>())
            {
                if (Array.IndexOf(frames!, renderer.sprite) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The blood clips take turns over the whole session, so plain blows go on until the last clip's turn: the next one
        /// shows the first, in every run. The one who took them is whole again.
        /// </summary>
        private IEnumerator ShowLastBlood(Entity attacker, Entity target)
        {
            var clips = _game.Container.Resolve<PresentationConfig>().HitEffects.Blood;
            var last = clips[clips.Length - 1].Frames;
            bool isShown = false;
            for (int i = 0; i < clips.Length && !isShown; i++)
            {
                yield return Strike(new[] { (attacker, target, 1, false) });
                foreach (var renderer in _game.Container.Resolve<PresentationScene>().ViewRoot.GetComponentsInChildren<SpriteRenderer>())
                {
                    isShown |= Array.IndexOf(last, renderer.sprite) >= 0;
                }

                yield return Step(ClearSeconds);
            }

            Assert.That(isShown, Is.True, "the last blood clip had its turn");
            _game.World.EntityManager.SetComponentData(target, new Health { Current = MaxHpOf(target) });
        }

        private int MaxHpOf(Entity unit)
        {
            return _game.World.EntityManager.GetComponentData<FinalStats>(unit).Value.MaxHp;
        }

        /// <summary>Runs a staged fight on by whole frames, then the game stands still again. A standing unit's clip starts with the step, whatever its phase.</summary>
        private IEnumerator Step(float seconds)
        {
            foreach (var unit in _game.Container.Resolve<UnitViews>().Visible)
            {
                if (_game.Container.Resolve<UnitViews>().TryGetView(unit.Entity, out var view) && view.Clip is UnitClip.Idle or UnitClip.Ready)
                {
                    view.ClipStart = Time.time;
                }
            }

            Time.timeScale = 1f;
            yield return Frames(Mathf.RoundToInt(seconds / StagedFrameSeconds));
            Time.timeScale = 0f;
        }

        private FlashKind? FlashOf(UnitViews views, Entity unit)
        {
            Assert.That(views.TryGetView(unit, out var view), Is.True, "the unit is drawn");
            return view!.Flash;
        }

        /// <summary>The living units drawn inside the camera's view, nearest to its middle first.</summary>
        private List<VisibleUnit> UnitsOnScreen()
        {
            var scene = _game.Container.Resolve<PresentationScene>();
            var units = new List<VisibleUnit>();
            foreach (var unit in _game.Container.Resolve<UnitViews>().Visible)
            {
                var place = scene.Camera.WorldToViewportPoint(scene.ViewRoot.TransformPoint(unit.Feet));
                if (place.x > 0.05f && place.x < 0.95f && place.y > 0.15f && place.y < 0.85f)
                {
                    units.Add(unit);
                }
            }

            var middle = (Vector2)scene.ViewRoot.InverseTransformPoint(scene.Camera.transform.position);
            units.Sort((a, b) => (a.Feet - middle).sqrMagnitude.CompareTo((b.Feet - middle).sqrMagnitude));
            return units;
        }

        /// <summary>How many of the drawn units show a health bar.</summary>
        private int HealthBars()
        {
            var units = _game.Container.Resolve<UnitViews>();
            return units.Visible.Count(unit => units.TryGetView(unit.Entity, out var view) && view.IsHealthBarShown);
        }

        /// <summary>The units on the screen are whole but the two nearest to its middle: a bar half empty and one nearly.</summary>
        private void WoundHeroAndNearest()
        {
            var entityManager = _game.World.EntityManager;
            var units = UnitsOnScreen();
            var previous = new Health[units.Count];
            for (int i = 0; i < units.Count; i++)
            {
                previous[i] = entityManager.GetComponentData<Health>(units[i].Entity);
                int max = entityManager.GetComponentData<FinalStats>(units[i].Entity).Value.MaxHp;
                entityManager.SetComponentData(units[i].Entity, new Health { Current = i == 0 ? max * 6 / 10 : i == 1 ? Math.Max(max / 4, 1) : max });
            }

            _restore += () =>
            {
                for (int i = 0; i < units.Count; i++)
                {
                    if (entityManager.Exists(units[i].Entity))
                    {
                        entityManager.SetComponentData(units[i].Entity, previous[i]);
                    }
                }
            };
        }

        /// <summary>
        /// A setup shortcut: the content's first item of every rarity on the hero's right, a stack up on its left, and up on
        /// its right five items in one spot, as a boss leaves them: clear of the hero and of the trees below it.
        /// Returns how many lie there; the tear-down takes them away.
        /// </summary>
        private int DropLootAround(Entity hero)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref query.GetSingleton<ContentDatabase>().Blob.Value;
            var ofRarity = new SortedDictionary<ItemRarity, ContentId>();
            var single = new List<ContentId>();
            ContentId stackable = default;
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                ofRarity.TryAdd(item.Rarity, item.Id);
                if (item.MaxStack == 1)
                {
                    single.Add(item.Id);
                }
                else if (stackable.IsNone)
                {
                    stackable = item.Id;
                }
            }

            Assert.That(stackable.IsNone || ofRarity.Count < 2 || single.Count < 4, Is.False, "items of two rarities, a stackable one and four that don't stack");
            var dropped = new List<Entity>();
            float right = 1.4f;
            foreach (var id in ofRarity.Values)
            {
                dropped.Add(Drop(hero, id, 1, OnScreen(right, 1f)));
                right += 2f;
            }

            dropped.Add(Drop(hero, stackable, 12, OnScreen(-2f, 3f)));
            for (int i = 0; i < 4; i++)
            {
                dropped.Add(Drop(hero, single[i], 1, OnScreen(2.1f + i * 0.2f, 3.6f + i % 2 * 0.3f)));
            }

            dropped.Add(Drop(hero, stackable, 3, OnScreen(2.3f, 3.3f)));
            _restore += () =>
            {
                foreach (var item in dropped)
                {
                    if (entityManager.Exists(item))
                    {
                        entityManager.DestroyEntity(item);
                    }
                }
            };
            return dropped.Count;
        }

        /// <summary>An offset over the ground, in tiles, that goes right and up on the screen: right is (1, -1) of the ground's axes, up (1, 1).</summary>
        private float2 OnScreen(float right, float up)
        {
            return new float2(up + right, up - right);
        }

        /// <summary>An item on the ground beside a unit, as the simulation's own drops are made; the game stands still, so nobody takes it.</summary>
        private Entity Drop(Entity beside, ContentId itemId, int count, float2 offset)
        {
            var entityManager = _game.World.EntityManager;
            using var allocator = entityManager.CreateEntityQuery(ComponentType.ReadWrite<PersistentIdAllocator>());
            ulong id = allocator.GetSingletonRW<PersistentIdAllocator>().ValueRW.Allocate();
            var position = entityManager.GetComponentData<LocalTransform>(beside).Position.xy + offset;
            int location = entityManager.GetSharedComponent<LocationId>(beside).Index;
            using var commands = new EntityCommandBuffer(Unity.Collections.Allocator.Temp);
            new GroundItemFactory(commands).Create(itemId, count, location, position, id, uint.MaxValue);
            commands.Playback(entityManager);
            using var items = entityManager.CreateEntityQuery(ComponentType.ReadOnly<GroundItem>(), ComponentType.ReadOnly<PersistentId>());
            using var entities = items.ToEntityArray(Unity.Collections.Allocator.Temp);
            foreach (var item in entities)
            {
                if (entityManager.GetComponentData<PersistentId>(item).Value == id)
                {
                    return item;
                }
            }

            Assert.Fail($"{itemId} was not dropped");
            return Entity.Null;
        }

        /// <summary>The names on their plates drawn now: the ground items' and that of the body a click would raise.</summary>
        private int LootNames()
        {
            int count = 0;
            foreach (var text in _game.Container.Resolve<PresentationScene>().ViewRoot.GetComponentsInChildren<TextMeshPro>())
            {
                // A damage number stands under the view root itself, a name under its label.
                count += text.transform.parent != _game.Container.Resolve<PresentationScene>().ViewRoot ? 1 : 0;
            }

            return count;
        }

        /// <summary>The first slot an item of the type goes on.</summary>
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
        /// <param name="camera">The game's own by default.</param>
        private void Shoot(string name, Camera? camera = null)
        {
            string path;
            var picture = _game.Capture(camera != null ? camera : _game.Container.Resolve<PresentationScene>().Camera);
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

        private bool IsSamePicture(Texture2D one, Texture2D other)
        {
            return one.GetRawTextureData().AsSpan().SequenceEqual(other.GetRawTextureData());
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
