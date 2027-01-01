using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Tavern;
using Pit.UI.Village;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Tavern
{
    /// <summary>
    /// What the player does on the shipped tavern window's Hire tab (decisions 45 to 52) and what it sends. The classes are
    /// <see cref="TavernContent"/>'s: the cleric (not a starter class) listed before the warrior. A frame here syncs the
    /// rejections before the windows, as the presentation loop does; what Hire sends is delivered to the simulation by hand.
    /// </summary>
    public sealed class TavernControllerTests
    {
        private readonly List<Object> _copies = new List<Object>();
        private GroupPanelStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        private RecordingCommandSender Sent => _stage.Orders;

        private UiConfig Config => _stage.Ui.Config;

        private WindowStack Windows => _stage.Windows;

        private ContentId Warrior => new ContentId(TavernContent.Warrior);

        private ContentId Cleric => new ContentId(TavernContent.Cleric);

        [SetUp]
        public void SetUp()
        {
            var (catalog, content) = new TavernContent().Create(_copies);
            content.Classes.Find(definition => definition.Key == TavernContent.Warrior).CharacterStats.Vitality = 40;
            _stage = null!;
            try
            {
                _stage = new GroupPanelStage(hasWindows: true, catalog: catalog, content: content);
                Frame();
            }
            catch
            {
                // NUnit runs no TearDown after a SetUp that threw.
                _stage?.Dispose();
                _copies.ForEach(Object.DestroyImmediate);
                _copies.Clear();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _copies.ForEach(Object.DestroyImmediate);
            _copies.Clear();
        }

        [Test]
        public void OpensOnHire_RandomNameAndLook_FirstHireableClass_Centered()
        {
            var view = Open();
            var window = Controller();

            Assert.That(view.Tab, Is.EqualTo(TavernTab.Hire));
            Assert.That(view.HirePage.activeSelf, Is.True);
            Assert.That(view.LooksPage.activeSelf, Is.False, "Looks shown when chosen");
            Assert.That(window.Chosen, Is.EqualTo(Warrior), "the first class that can be the first character");
            Assert.That(IsValid(window.Look), Is.True, window.Look.ToString());
            Assert.That(NamesOf(window.Look.Body), Has.Member(view.Name.Text), "a name from the body's list");
            Assert.That(view.Plate.text, Is.EqualTo(view.Name.Text), "the plate under the drawing");
            Assert.That(view.Message.text, Is.Empty);
            Assert.That(view.Frame.Rect.anchoredPosition.x, Is.Zero, "in the middle across");

            Sim.Hire("Mira", "warrior");
            Frame();
            Windows.TryCloseFocused();
            var again = Open();

            Assert.That(again, Is.SameAs(view), "the pooled view");
            Assert.That(Controller().Chosen, Is.EqualTo(Cleric), "someone hired: the first class");
        }

        [Test]
        public void Classes_NonStarterDimmedForFirstHire_TooltipNamesReason()
        {
            var view = Open();
            var cleric = Row(view, Cleric);
            var warrior = Row(view, Warrior);

            Assert.That(view.ClassRows.Where(row => row.gameObject.activeSelf).Select(row => row.Class), Is.EqualTo(new[] { Cleric, Warrior }), "the catalog's order");
            Assert.That(cleric.Name.color, Is.EqualTo(Config.DisabledTextColor), "dimmed");
            Assert.That(cleric.Icon.material, Is.SameAs(Config.DimmedIconMaterial), "its icon greyed, as a dimmed slot's");
            Assert.That(cleric.Icon.color, Is.EqualTo(new DimmedLook(Config).Darkening), "and darkened");
            Assert.That(warrior.Icon.material, Is.Not.SameAs(Config.DimmedIconMaterial));
            Assert.That(cleric.Starter.gameObject.activeSelf, Is.False);
            Assert.That(warrior.Name.color, Is.EqualTo(Config.TitleColor), "chosen");
            Assert.That(warrior.Starter.gameObject.activeSelf, Is.True);
            Assert.That(warrior.Starter.text, Is.EqualTo("Starter class"));
            _stage.Hover(cleric.Tip);
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo(RosterRefusals.NotStarter));
            _stage.Leave(cleric.Tip);

            _stage.Click(cleric.Button);
            Frame();
            Assert.That(Controller().Chosen, Is.EqualTo(Cleric), "it can be chosen");
            Assert.That(view.Hire.interactable, Is.False);
            _stage.Hover(view.Hire);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(RosterRefusals.NotStarter));
            _stage.Leave(view.Hire);

            _stage.Hover(cleric.NameTip);
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo(RosterRefusals.NotStarter), "precondition: the name's tooltip says why");

            Sim.Hire("Mira", "warrior");
            Frame();
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, "hovered, the name's tooltip goes with the reason");
            _stage.Leave(cleric.NameTip);
            Assert.That(cleric.Name.color, Is.EqualTo(Config.TitleColor), "chosen and no longer dimmed");
            Assert.That(view.Hire.interactable, Is.True);
        }

        /// <summary>
        /// The shipped classes in the shipped tavern: the warrior first, then the archer and the mage, the healer below the rows
        /// shown (Tavern_ListsHealer). The warrior is chosen, the first starter class. The archer, a starter class too, has its
        /// own icon and can be the first character; chosen, it shows its numbers and the bow and the armor it starts with.
        /// </summary>
        [Test]
        public void Tavern_ListsArcher()
        {
            _stage.Dispose();
            _stage = null!;
            _stage = new GroupPanelStage(hasWindows: true, content: new ShippedContent().Create());
            Frame();
            var id = new ContentId(ArcherContent.Archer);
            var view = Open();
            var archer = Row(view, id);

            Assert.That(view.ClassRows.Where(row => row.gameObject.activeSelf).Select(row => row.Class), Is.EqualTo(new[] { Warrior, id, new ContentId(MageContent.Mage) }));
            Assert.That(Controller().Chosen, Is.EqualTo(Warrior));
            Assert.That((archer.Name.text, archer.Icon.sprite.name), Is.EqualTo(("Archer", "archer")));
            Assert.That(archer.Starter.gameObject.activeSelf, Is.True);
            Assert.That(archer.Name.color, Is.Not.EqualTo(Config.DisabledTextColor));

            _stage.Click(archer.Button);
            Frame();

            Assert.That(view.Stats.Title.text, Is.EqualTo("Archer, level 1"));
            Assert.That(view.Stats.Values.Select(value => value.text), Is.EqualTo(new[] { "32", "37", "30", "25", "27", "29", "88", "32", "10", "90", "55" }));
            Assert.That(view.WearLines.Select(line => line.text).Where(line => line.Length > 0), Is.EqualTo(new[] { Item("short_bow"), Item("leather_armor") }));
            Assert.That(archer.Name.color, Is.EqualTo(Config.TitleColor), "chosen");
            Assert.That(view.Hire.interactable, Is.True, "nobody is hired yet");
        }

        /// <summary>The elemental mage's row, a starter's, with its own icon; chosen, its numbers and the staff and the armor it starts with.</summary>
        [Test]
        public void Tavern_ListsMage()
        {
            _stage.Dispose();
            _stage = null!;
            _stage = new GroupPanelStage(hasWindows: true, content: new ShippedContent().Create());
            Frame();
            var view = Open();
            var mage = Row(view, new ContentId(MageContent.Mage));

            Assert.That((mage.Name.text, mage.Icon.sprite.name), Is.EqualTo(("Elemental mage", MageContent.Mage)));
            Assert.That(mage.Starter.gameObject.activeSelf, Is.True);
            Assert.That(mage.Name.color, Is.Not.EqualTo(Config.DisabledTextColor));

            _stage.Click(mage.Button);
            Frame();

            Assert.That(view.Stats.Title.text, Is.EqualTo("Elemental mage, level 1"));
            Assert.That(view.Stats.Values.Select(value => value.text), Is.EqualTo(new[] { "23", "28", "26", "38", "35", "30", "66", "4", "20", "72", "70" }));
            Assert.That(view.WearLines.Select(line => line.text).Where(line => line.Length > 0), Is.EqualTo(new[] { Item(MageContent.WoodenStaff), Item(MageContent.ClothArmor) }));
            Assert.That(view.Hire.interactable, Is.True, "nobody is hired yet");
        }

        /// <summary>
        /// The arcane archer's row, the last, with its own icon and no starter's mark; chosen, its numbers and the bow and the
        /// armor it starts with, for the same gold as a warrior.
        /// </summary>
        [Test]
        public void OffersArcaneArcher_ForOnePrice()
        {
            _stage.Dispose();
            _stage = null!;
            _stage = new GroupPanelStage(hasWindows: true, content: new ShippedContent().Create());
            Sim.Hire("Mira", "warrior");
            var economy = Sim.GetSingleton<EconomyRules>();
            economy.HireCost = 1500;
            economy.FreeHires = 0;
            Sim.SetSingleton(economy);
            Sim.Gold = 1500;
            Frame();
            var view = Open();
            _stage.Click(Row(view, new ContentId("warrior")).Button);
            Frame();
            string price = view.Gold.text;
            Assert.That(price, Is.EqualTo("1,500"), "precondition: a warrior's price");

            view.ClassScroll.content.anchoredPosition = new Vector2(0f, 2f * view.ClassPitch);
            Frame();
            var arcane = Row(view, new ContentId(ArcaneArcherContent.ArcaneArcher));
            Assert.That((arcane.Name.text, arcane.Icon.sprite.name), Is.EqualTo(("Arcane archer", ArcaneArcherContent.ArcaneArcher)));
            Assert.That(arcane.Starter.gameObject.activeSelf, Is.False);
            _stage.Click(arcane.Button);
            Frame();

            Assert.That(view.Stats.Title.text, Is.EqualTo("Arcane archer, level 1"));
            Assert.That(view.Stats.Values.Select(value => value.text), Is.EqualTo(new[] { "28", "35", "28", "35", "27", "27", "79", "28", "14", "85", "60" }));
            Assert.That(view.WearLines.Select(line => line.text).Where(line => line.Length > 0), Is.EqualTo(new[] { Item(BowContent.ShortBow), Item(ArcherContent.LeatherArmor) }));
            Assert.That(view.Gold.text, Is.EqualTo(price));
            Assert.That(view.Hire.interactable, Is.True);
        }

        /// <summary>The Cleric's row, the fourth, one row down the list, with its own icon; chosen, its numbers and the staff and the armor it starts with.</summary>
        [Test]
        public void Tavern_ListsHealer()
        {
            _stage.Dispose();
            _stage = null!;
            _stage = new GroupPanelStage(hasWindows: true, content: new ShippedContent().Create());
            Frame();
            var view = Open();
            view.ClassScroll.content.anchoredPosition = new Vector2(0f, view.ClassPitch);
            Frame();
            var healer = Row(view, new ContentId(HealerContent.Healer));

            Assert.That((healer.Name.text, healer.Icon.sprite.name), Is.EqualTo(("Cleric", HealerContent.Healer)));
            Assert.That(healer.Starter.gameObject.activeSelf, Is.False);

            Sim.Hire("Mira", "warrior");
            Frame();
            _stage.Click(healer.Button);
            Frame();

            Assert.That(view.Stats.Title.text, Is.EqualTo("Cleric, level 1"));
            Assert.That(view.Stats.Values.Select(value => value.text), Is.EqualTo(new[] { "22", "26", "28", "32", "36", "36", "80", "4", "17", "77", "65" }));
            Assert.That(view.WearLines.Select(line => line.text).Where(line => line.Length > 0), Is.EqualTo(new[] { Item(HealerContent.WoodenStaff), Item(HealerContent.ClothArmor) }));
            Assert.That(view.Hire.interactable, Is.True);
        }

        /// <summary>
        /// Before the first hire every class but the starter ones is refused with the same words, so a row that shows another
        /// refused class once the list moved keeps its reason; its tooltip names the class it shows.
        /// </summary>
        [Test]
        public void ClassRows_Scrolled_TooltipNamesTheShownClass()
        {
            _stage.Dispose();
            _stage = null!;
            _stage = new GroupPanelStage(hasWindows: true, content: new ShippedContent().Create());
            Frame();
            var view = Open();
            view.ClassScroll.content.anchoredPosition = new Vector2(0f, view.ClassPitch);
            Frame();
            var hovered = Row(view, new ContentId(HealerContent.Healer));
            _stage.Hover(hovered.NameTip);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Cleric"), "precondition: its name's tooltip, for the reason");

            view.ClassScroll.content.anchoredPosition = new Vector2(0f, 2f * view.ClassPitch);
            Frame();

            Assert.That(hovered.Class, Is.EqualTo(new ContentId(ArcaneArcherContent.ArcaneArcher)), "precondition: another refused class under the pointer");
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(hovered.Name.text), "the name's tooltip follows");
            _stage.Leave(hovered.NameTip);

            var rows = view.ClassRows.Where(row => row.gameObject.activeSelf).ToArray();
            Assert.That(rows[^1].Class, Is.EqualTo(new ContentId(ArcaneArcherContent.ArcaneArcher)), "precondition: moved by one row more");
            var refused = rows.Where(row => !row.Starter.gameObject.activeSelf).ToArray();
            Assert.That(refused, Has.Length.EqualTo(2), "precondition: the healer and the arcane archer");
            foreach (var row in refused)
            {
                _stage.Hover(row.Tip);
                Assert.That((_stage.Tooltip.Name.text, _stage.Tooltip.Description.text), Is.EqualTo((row.Name.text, RosterRefusals.NotStarter)));
                _stage.Leave(row.Tip);
            }

            _stage.Hover(hovered.NameTip);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True, "precondition");
            hovered.Forget();
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, "an emptied row says nothing");
        }

        /// <summary>The window's line under a still pointer: the tooltip says the new words, and nothing once they are cleared.</summary>
        [Test]
        public void Message_ChangedUnderStillPointer_TooltipFollows()
        {
            string longLine = new string('W', 100);
            var view = Open();
            view.DrawMessage(longLine + "1", false);
            _stage.Hover(view.MessageTip);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(longLine + "1"), "precondition: cut, whole in its tooltip");

            view.DrawMessage(longLine + "2", false);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(longLine + "2"));

            view.DrawMessage("", false);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False);
        }

        /// <summary>The card's numbers are those of the character it hires, in its starting gear.</summary>
        [Test]
        public void ClassNumbers_AsTheHires_StartsWearingOnePerLine()
        {
            var view = Open();
            var hired = Sim.Hire("Mira", "warrior");
            Sim.Tick();
            var stats = default(ShownPoints).Stats(Sim.EntityManager.GetComponentData<FinalStats>(hired).Value);
            var baseStats = Sim.EntityManager.GetComponentData<CharacterStats>(hired).Value;
            Assert.That(Sim.EntityManager.GetComponentData<HeldWeapons>(hired).MainHand.IsWeapon, Is.True, "precondition: in its gear, whose items give no base stat");

            Assert.That(view.Stats.Title.text, Is.EqualTo("Warrior, level 1"));
            var baseShown = new[] { StatType.Strength, StatType.Dexterity, StatType.Vitality, StatType.Intelligence, StatType.Wisdom, StatType.Willpower };
            var shown = new[] { StatType.MaxHp, StatType.Attack, StatType.MagicAttack, StatType.Defense, StatType.MagicDefense };
            var names = Config.StatLines.Where(line => baseShown.Contains(line.Stat) || shown.Contains(line.Stat)).Select(line => line.Name);
            Assert.That(view.Stats.Labels.Select(label => label.text), Is.EqualTo(names), "the stats window's names, in its order");
            Assert.That(view.Stats.Values.Select(value => value.text), Is.EqualTo(baseShown.Select(stat => $"{baseStats.Get(stat)}").Concat(shown.Select(stat => $"{stats.Get(stat)}"))), "level 1, in its gear");
            Assert.That(view.WearLabel.text, Is.EqualTo("Starts wearing:"));
            Assert.That(view.WearLines.Select(line => line.text), Is.EqualTo(new[] { Item("rusty_sword"), Item("cloth_armor"), Item("leather_cap"), "" }));

            _stage.Click(Row(view, Cleric).Button);
            Frame();
            Assert.That(view.Stats.Title.text, Is.EqualTo("Cleric, level 1"));
            Assert.That(view.WearLines, Has.Length.EqualTo(4), "the manifest's maxLines");
            Assert.That(view.WearLines.Select(line => line.text), Is.EqualTo(new[] { Item("rusty_sword"), Item("wooden_shield"), Item("leather_cap"), "…" }), "six items: the last line says more");
        }

        [Test]
        public void Price_FreeWithHiresLeftLine_ThenGold_WarningWhenShort()
        {
            var economy = Sim.GetSingleton<EconomyRules>();
            economy.HireCost = 1500;
            economy.FreeHires = 2;
            Sim.SetSingleton(economy);
            var view = Open();

            Assert.That(view.Free.gameObject.activeSelf, Is.True);
            Assert.That(view.Free.text, Is.EqualTo("Free"));
            Assert.That(view.Gold.gameObject.activeSelf, Is.False);
            Assert.That(view.GoldIcon.gameObject.activeSelf, Is.False);
            Assert.That(view.FreeLeft.gameObject.activeSelf, Is.True);
            Assert.That(view.FreeLeft.text, Is.EqualTo("Free hires left: 2"));

            Sim.Hire("Mira", "warrior");
            Frame();
            Assert.That(view.FreeLeft.text, Is.EqualTo("Free hires left: 1"));

            Sim.Hire("Ada", "warrior");
            Frame();
            long cost = economy.CalculateHireCost(2, 0);
            Assert.That(view.Free.gameObject.activeSelf, Is.False);
            Assert.That(view.GoldIcon.gameObject.activeSelf, Is.True);
            Assert.That(view.Gold.gameObject.activeSelf, Is.True);
            Assert.That(view.Gold.text, Is.EqualTo(cost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(view.Gold.color, Is.EqualTo(Config.WarningColor), "the wallet holds less");
            Assert.That(view.FreeLeft.gameObject.activeSelf, Is.False);
            Assert.That(view.Hire.interactable, Is.False);
            _stage.Hover(view.Hire);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(RosterRefusals.NoGold));

            Sim.Gold = cost;
            Frame();
            Assert.That(view.Gold.color, Is.EqualTo(Config.DigitColor));
            Assert.That(view.Hire.interactable, Is.True);
        }

        /// <summary>The characters there are of the most there may be; at the limit Hire is off and its tooltip says why.</summary>
        [Test]
        public void Characters_CountOfTheLimit_FullTurnsHireOff()
        {
            Sim.CharacterLimit = 2;
            Sim.Hire("Mira", "warrior");
            var view = Open();
            Assert.That(view.Characters.text, Is.EqualTo("Characters: 1 / 2"));
            Assert.That(view.Hire.interactable, Is.True);

            Sim.Hire("Ada", "warrior");
            Frame();

            Assert.That(view.Characters.text, Is.EqualTo("Characters: 2 / 2"));
            Assert.That(view.Hire.interactable, Is.False);
            _stage.Hover(view.Hire);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(RosterRefusals.TooMany));
        }

        /// <summary>The price asks how many were ever hired, not how many are there.</summary>
        [Test]
        public void Price_CountsEveryoneEverHired()
        {
            var economy = Sim.GetSingleton<EconomyRules>();
            (economy.HireCost, economy.FreeHires) = (1500, 2);
            Sim.SetSingleton(economy);
            Sim.Hire("Mira", "warrior");
            Sim.HiredCount = 2;
            Tick();

            var view = Open();

            Assert.That((view.Free.gameObject.activeSelf, view.Gold.text, view.Hire.interactable), Is.EqualTo((false, "1,500", false)));
        }

        /// <summary>One number for the config's and the wallet's; a quest's claim changes it in the open window, and the hire uses it.</summary>
        [Test]
        public void Price_CountsTheWalletsFreeHires()
        {
            var economy = Sim.GetSingleton<EconomyRules>();
            (economy.HireCost, economy.FreeHires) = (1500, 1);
            Sim.SetSingleton(economy);
            Sim.FreeHires = 1;
            var view = Open();
            Assert.That(view.FreeLeft.text, Is.EqualTo("Free hires left: 2"));

            Sim.Hire("Mira", "warrior");
            Sim.Hire("Ada", "warrior");
            Frame();
            Assert.That((view.Free.gameObject.activeSelf, view.FreeLeft.gameObject.activeSelf, view.Hire.interactable), Is.EqualTo((false, false, false)), "precondition: 1,500 gold");

            Sim.FreeHires = 1;
            Tick();
            Assert.That((view.Free.text, view.Free.gameObject.activeSelf, view.Gold.gameObject.activeSelf), Is.EqualTo(("Free", true, false)));
            Assert.That((view.FreeLeft.text, view.FreeLeft.gameObject.activeSelf), Is.EqualTo(("Free hires left: 1", true)));
            Assert.That(view.Hire.interactable, Is.True);

            _stage.Click(view.Hire);
            Deliver();
            Tick();
            Assert.That((Sim.CountEntitiesWith<Character>(), Sim.FreeHires), Is.EqualTo((3, 0)));
            Assert.That((view.Free.gameObject.activeSelf, view.Gold.text), Is.EqualTo((false, "1,500")));
        }

        [Test]
        public void Hire_SendsNameClassLookOnce_HeldOneTick_SaysHired_RollsNew()
        {
            var view = Open();
            var window = Controller();
            string name = view.Name.Text;
            var look = window.Look;
            Assert.That(view.Hire.interactable, Is.True, "precondition");

            _stage.Click(view.Hire);
            Assert.That(Sent.Hires, Is.EqualTo(new[] { (name, Warrior, (Appearance?)look) }));
            Assert.That(view.Hire.interactable, Is.False, "held");
            _stage.Click(view.Hire);
            Frame();
            Assert.That(view.Hire.interactable, Is.False, "held until a tick has run");

            Deliver();
            Tick();
            var hired = Sim.FindCharacter(name);
            Assert.That(hired, Is.Not.EqualTo(Entity.Null));
            Assert.That(Sim.EntityManager.GetComponentData<Appearance>(hired), Is.EqualTo(look), "the chosen look");
            Assert.That(view.Message.text, Is.EqualTo($"Hired: {name}."));
            Assert.That(view.Message.color, Is.EqualTo(Config.SuccessColor));
            Assert.That(view.Name.Text, Is.Not.EqualTo(name), "a new name drawn");
            Assert.That(NamesOf(window.Look.Body), Has.Member(view.Name.Text));
            Assert.That(IsValid(window.Look), Is.True, "a new look rolled");
            Assert.That(view.Hire.interactable, Is.True);
            Assert.That(Sent.Hires, Is.Empty, "sent once");
        }

        /// <summary>Another hire went through in the tick that refused this one: its line is the refusal, never "Hired".</summary>
        [Test]
        public void Hired_NotSaidForAnotherHireInTheSameTick()
        {
            var economy = Sim.GetSingleton<EconomyRules>();
            economy.HireCost = 50;
            economy.FreeHires = 0;
            Sim.SetSingleton(economy);
            Sim.Gold = 50;
            var view = Open();
            view.Name.Field.text = "Zed";
            Frame();
            Assert.That(view.Hire.interactable, Is.True, "precondition: one hire's gold");

            _stage.Click(view.Hire);
            Deliver();
            // Ordered by class and name, so this one spends the gold first.
            Sim.Queue(new HireCharacterRequest { Name = "Abe", ClassId = Warrior });
            Tick();

            Assert.That(Sim.FindCharacter("Abe"), Is.Not.EqualTo(Entity.Null), "precondition: the other hire");
            Assert.That(Sim.FindCharacter("Zed"), Is.EqualTo(Entity.Null));
            Assert.That(view.Message.text, Is.EqualTo(RosterRefusals.NoGold));
            Assert.That(view.Message.color, Is.EqualTo(Config.WarningColor));
            Assert.That(view.Name.Text, Is.EqualTo("Zed"), "the editor keeps what it had");
        }

        /// <summary>Every hire refusal is the window's own, so a new one can't be missed; the shop's gold words aren't.</summary>
        [Test]
        public void OwnReasons_TavernWords_OthersNot()
        {
            var words = typeof(RosterRefusals).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string))
                .Select(field => (string)field.GetRawConstantValue())
                .Where(word => System.Enum.GetValues(typeof(HireCheck)).Cast<HireCheck>().Any(check => new HireRule().ReasonOf(check).ToString() == word))
                .ToList();
            Assert.That(words, Has.Count.EqualTo(6), "precondition: HireRule's words are found");
            var view = Open();
            foreach (string word in words)
            {
                _stage.Click(view.Hire);
                Sent.Hires.Clear();
                _stage.Rejections.Say(word);
                Tick();
                Assert.That(view.Message.text, Is.EqualTo(word), word);
                WaitOutMessage(view);
            }

            _stage.Click(view.Hire);
            Sent.Hires.Clear();
            _stage.Rejections.Say(ShopRefusals.NoGold);
            Tick();
            Assert.That(_stage.Rejections.Reasons, Has.Member(ShopRefusals.NoGold), "precondition: another order's reason this tick");
            Assert.That(view.Message.text, Is.Empty, "not the tavern's");
        }

        /// <summary>Decision 45: the tavern brings the open window to the front on Hire.</summary>
        [Test]
        public void TavernClickWhileOpenOnLooks_SwitchesToHire()
        {
            var view = Open();
            _stage.Click(view.Tabs[(int)TavernTab.Looks]);
            Frame();
            Assert.That(view.Tab, Is.EqualTo(TavernTab.Looks), "precondition");
            Assert.That(view.LooksPage.activeSelf, Is.True);
            Assert.That(view.HirePage.activeSelf, Is.False);

            var again = Open();

            Assert.That(again, Is.SameAs(view));
            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.True);
            Assert.That(view.Tab, Is.EqualTo(TavernTab.Hire));
            Assert.That(view.HirePage.activeSelf, Is.True);
        }

        /// <summary>Review Focus 2.</summary>
        [Test]
        public void Hire_DoubleClick_SendsOnce()
        {
            var view = Open();

            _stage.Click(view.Hire);
            Frame();
            _stage.Click(view.Hire);
            Frame();

            Assert.That(Sent.Hires, Has.Count.EqualTo(1));
        }

        /// <summary>Review Focus 2: the hire's tick and its refusal ran in one frame of two ticks; the button comes back, nothing is said.</summary>
        [Test]
        public void Hire_RefusalLostInMultiTickFrame_ButtonBackAfterTick()
        {
            var view = Open();
            string name = view.Name.Text;
            _stage.Click(view.Hire);
            Sent.Hires.Clear();
            Sim.Queue(new HireCharacterRequest { Name = name, ClassId = Cleric });

            Sim.Tick();
            Tick();

            Assert.That(Sim.FindCharacter(name), Is.EqualTo(Entity.Null), "precondition: refused");
            Assert.That(view.Message.text, Is.Empty, "the refusal lost with its tick");
            Assert.That(view.Hire.interactable, Is.True);
            Assert.That(view.Name.Text, Is.EqualTo(name));
        }

        [Test]
        public void Hire_OffWhileNameEmpty_TooltipSaysSo_NameTrimmed()
        {
            var view = Open();

            view.Name.Field.text = "   ";
            Frame();
            Assert.That(view.Hire.interactable, Is.False);
            _stage.Hover(view.Hire);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(RosterRefusals.NoName));
            _stage.Leave(view.Hire);
            _stage.Click(view.Hire);
            Assert.That(Sent.Hires, Is.Empty);

            view.Name.Field.text = "  Zed  ";
            Frame();
            Assert.That(view.Hire.interactable, Is.True);
            Assert.That(view.Plate.text, Is.EqualTo("Zed"), "the trimmed name, what Hire sends and \"Hired: Zed.\" says");
            _stage.Click(view.Hire);
            Assert.That(Sent.Hires.Single().Name, Is.EqualTo("Zed"), "trimmed when sent");
        }

        /// <summary>Review Focus 4: the field holds NameMaxLength letters of any script; a character's name holds their bytes.</summary>
        [Test]
        public void Name_CappedAtNameMaxLength_CyrillicNotCutShort()
        {
            var view = Open();
            int cap = Config.NameMaxLength;
            Assert.That(cap * 2, Is.LessThanOrEqualTo(FixedString64Bytes.UTF8MaxLengthInBytes), "precondition: two bytes a letter fit");

            view.Name.Field.text = new string('Ж', cap + 10);
            Frame();
            Assert.That(view.Name.Text, Is.EqualTo(new string('Ж', cap)), "cut at the letters, not at a group's bytes");

            view.Name.Field.text = new string('a', cap + 10);
            Assert.That(view.Name.Text, Is.EqualTo(new string('a', cap)));

            view.Name.Field.text = new string('Ж', cap);
            Frame();
            _stage.Click(view.Hire);
            Assert.That(Sent.Hires.Single().Name, Is.EqualTo(new string('Ж', cap)), "sent whole");
        }

        /// <summary>Review Focus 4.</summary>
        [Test]
        public void NameFocused_GameKeysOff()
        {
            using var input = new EditModeInput();
            var controls = _stage.Controls;
            controls.Start();
            var view = Open();
            input.Press(Key.G);
            Assert.That(controls.IsPressed(controls.Actions!.Ui.OpenGroups), Is.True, "precondition");
            input.Release();

            input.Focus(view.Name.Field);
            Assert.That(view.Name.Field.isFocused, Is.True, "precondition: typing");
            input.Press(Key.G);
            Assert.That(controls.IsPressed(controls.Actions.Ui.OpenGroups), Is.False);
            input.Release();
        }

        [Test]
        public void Die_DrawsAnotherName_BodyChangeRedrawsOnlyDrawnName()
        {
            var view = Open();
            _stage.Click(view.LookRows.Bodies[(int)BodyType.Male]);
            Frame();
            Assert.That(_stage.Assets.MaleNames.Count, Is.GreaterThanOrEqualTo(2), "precondition");
            for (int i = 0; i < 20; i++)
            {
                string shown = view.Name.Text;
                _stage.Click(view.Die);
                Frame();
                Assert.That(view.Name.Text, Is.Not.EqualTo(shown), "never the one shown");
                Assert.That(_stage.Assets.MaleNames, Has.Member(view.Name.Text));
            }

            _stage.Click(view.LookRows.Bodies[(int)BodyType.Female]);
            Frame();
            Assert.That(_stage.Assets.FemaleNames, Has.Member(view.Name.Text), "a drawn name: drawn again from the body's list");
            Assert.That(view.LookRows.Bodies[(int)BodyType.Female].IsChosen, Is.True);

            view.Name.Field.text = "Zed";
            Frame();
            _stage.Click(view.LookRows.Bodies[(int)BodyType.Male]);
            Frame();
            Assert.That(view.Name.Text, Is.EqualTo("Zed"), "a typed name stays");

            _stage.Click(view.Die);
            Frame();
            _stage.Click(view.LookRows.Bodies[(int)BodyType.Female]);
            Frame();
            Assert.That(_stage.Assets.FemaleNames, Has.Member(view.Name.Text), "the die's name isn't a typed one");
        }

        [Test]
        public void Editor_ArrowsWrap_BeardNoneFirst()
        {
            var view = Open();
            var options = Options(BodyType.Male);
            _stage.Click(view.LookRows.Bodies[(int)BodyType.Male]);
            Frame();
            var window = Controller();

            var hair = window.Look.Hair;
            var seen = new List<ContentId>();
            for (int i = 0; i < options.Hairstyles.Count; i++)
            {
                _stage.Click(view.LookRows.HairRight);
                Frame();
                seen.Add(window.Look.Hair);
                Assert.That(view.LookRows.HairBox.text, Is.EqualTo(_stage.Assets.HairstyleName(window.Look.Hair)));
            }

            Assert.That(seen.Last(), Is.EqualTo(hair), "round to the start");
            Assert.That(seen.Distinct().Count(), Is.EqualTo(options.Hairstyles.Count), "every hairstyle once");
            _stage.Click(view.LookRows.HairLeft);
            Frame();
            Assert.That(window.Look.Hair, Is.EqualTo(options.Hairstyles[(options.Hairstyles.ToList().IndexOf(hair) + options.Hairstyles.Count - 1) % options.Hairstyles.Count]), "back one, wrapping");

            while (!window.Look.Beard.IsNone)
            {
                _stage.Click(view.LookRows.BeardRight);
                Frame();
            }

            Assert.That(view.LookRows.BeardBox.text, Is.EqualTo("None"));
            var beards = new List<ContentId>();
            for (int i = 0; i <= options.Beards.Count; i++)
            {
                _stage.Click(view.LookRows.BeardRight);
                Frame();
                beards.Add(window.Look.Beard);
            }

            Assert.That(beards, Is.EqualTo(options.Beards.Append(default(ContentId))), "None, then the beards in the content's order, then None");
            _stage.Click(view.LookRows.BeardLeft);
            Frame();
            Assert.That(window.Look.Beard, Is.EqualTo(options.Beards.Last()), "from None back to the last");
            Assert.That(view.LookRows.BeardBox.text, Is.EqualTo(_stage.Assets.BeardName(options.Beards.Last())));
        }

        /// <summary>Decision 59: on each body the hairstyle's arrows step that body's own list only, wrapping both ways.</summary>
        [Test]
        public void Editor_StepsOnlyTheBodysHairstyles_Wraps()
        {
            var view = Open();
            var window = Controller();
            foreach (var body in new[] { BodyType.Male, BodyType.Female })
            {
                _stage.Click(view.LookRows.Bodies[(int)body]);
                Frame();
                var own = Options(body).Hairstyles;
                var start = window.Look.Hair;
                Assert.That(own, Has.Member(start), $"{body}: the body's own hairstyle after the change");
                var seen = new List<ContentId>();
                for (int i = 0; i < own.Count; i++)
                {
                    _stage.Click(view.LookRows.HairRight);
                    Frame();
                    seen.Add(window.Look.Hair);
                }

                Assert.That(seen, Is.EqualTo(Enumerable.Range(1, own.Count).Select(k => own[(own.IndexOf(start) + k) % own.Count])), $"{body}: its list in order, round to the start");
                _stage.Click(view.LookRows.HairLeft);
                Frame();
                Assert.That(window.Look.Hair, Is.EqualTo(own[(own.IndexOf(start) + own.Count - 1) % own.Count]), $"{body}: back one, wrapping");
                Assert.That(IsValid(window.Look), Is.True, $"{body}");
            }
        }

        /// <summary>
        /// Review Focus 1 (M5b2), decision 59: a body change on Hire takes the new body's hairstyle at the same place in its
        /// list, wrapped by its length (content whose women's list is shorter).
        /// </summary>
        [Test]
        public void Editor_BodyChange_HairOfNewBody_SameIndexWrapped()
        {
            var view = Open();
            var window = Controller();
            var definitions = new TestContent().Create();
            definitions.Appearance!.FemaleHairstyles = new List<string> { "hair_long", "hair_tail", "hair_braids" };
            WithContent(definitions, () =>
            {
                _stage.Click(view.LookRows.Bodies[(int)BodyType.Male]);
                Frame();
                while (window.Look.Hair != new ContentId("hair_shaggy"))
                {
                    _stage.Click(view.LookRows.HairRight);
                    Frame();
                }

                _stage.Click(view.LookRows.Bodies[(int)BodyType.Female]);
                Frame();
                Assert.That(window.Look.Hair, Is.EqualTo(new ContentId("hair_tail")), "the men's fifth is the women's 5 mod 3: the second");
                Assert.That(view.LookRows.HairBox.text, Is.EqualTo(_stage.Assets.HairstyleName(new ContentId("hair_tail"))));
                Assert.That(IsValid(window.Look), Is.True);

                _stage.Click(view.LookRows.Bodies[(int)BodyType.Male]);
                Frame();
                Assert.That(window.Look.Hair, Is.EqualTo(new ContentId("hair_cropped")), "the women's second is the men's second");
                _stage.Click(view.LookRows.Bodies[(int)BodyType.Male]);
                Frame();
                Assert.That(window.Look.Hair, Is.EqualTo(new ContentId("hair_cropped")), "the same body again changes nothing");
            });
        }

        /// <summary>
        /// Decision 59: a hairstyle the content lost (or none) steps from the body's own list's start (forward) or end
        /// (back); a body change from it takes the new body's first.
        /// </summary>
        [Test]
        public void Editor_StepHair_LostOption_StartsAtBodysStart()
        {
            var view = Open();
            var window = Controller();
            _stage.Click(view.LookRows.Bodies[(int)BodyType.Male]);
            Frame();
            while (window.Look.Hair != new ContentId("hair_shaggy"))
            {
                _stage.Click(view.LookRows.HairRight);
                Frame();
            }

            var definitions = new TestContent().Create();
            definitions.Appearance!.MaleHairstyles.Remove("hair_shaggy");
            WithContent(definitions, () =>
            {
                Assert.That(window.Look.Hair, Is.EqualTo(new ContentId("hair_shaggy")), "precondition: a lost hairstyle shown");
                _stage.Click(view.LookRows.HairRight);
                Frame();
                Assert.That(window.Look.Hair, Is.EqualTo(new ContentId("hair_short")), "forward from the men's first");

                _stage.Click(view.LookRows.HairLeft);
                Frame();
                Assert.That(window.Look.Hair, Is.EqualTo(new ContentId("hair_topknot")), "back, wrapping to the men's last left");
            });

            WithContent(definitions, () =>
            {
                while (window.Look.Hair != new ContentId("hair_shaved"))
                {
                    _stage.Click(view.LookRows.HairRight);
                    Frame();
                }

                var lost = new TestContent().Create();
                lost.Appearance!.MaleHairstyles.Remove("hair_shaved");
                lost.Appearance!.MaleHairstyles.Remove("hair_shaggy");
                WithContent(lost, () =>
                {
                    _stage.Click(view.LookRows.Bodies[(int)BodyType.Female]);
                    Frame();
                    Assert.That(window.Look.Hair, Is.EqualTo(new ContentId("hair_long")), "from a lost one: the new body's first");
                });
            });
        }

        /// <summary>Review Focus 3.</summary>
        [Test]
        public void Editor_FemaleBody_BeardNone_BeardRowOff_TooltipSaysWhy()
        {
            var view = Open();
            var window = Controller();
            _stage.Click(view.LookRows.Bodies[(int)BodyType.Male]);
            Frame();
            while (window.Look.Beard.IsNone)
            {
                _stage.Click(view.LookRows.BeardRight);
                Frame();
            }

            _stage.Click(view.LookRows.Bodies[(int)BodyType.Female]);
            Frame();

            Assert.That(window.Look.Body, Is.EqualTo(BodyType.Female));
            Assert.That(window.Look.Beard.IsNone, Is.True, "the beard dropped");
            Assert.That(IsValid(window.Look), Is.True);
            Assert.That(view.LookRows.BeardBox.text, Is.EqualTo("None"));
            Assert.That(view.LookRows.BeardBox.color, Is.EqualTo(Config.DisabledTextColor));
            Assert.That(view.LookRows.BeardLeft.interactable, Is.False);
            Assert.That(view.LookRows.BeardRight.interactable, Is.False);
            _stage.Hover(view.LookRows.BeardTip);
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("Beards are for the male body only."));
            _stage.Leave(view.LookRows.BeardTip);
            _stage.Click(view.LookRows.BeardRight);
            Frame();
            Assert.That(window.Look.Beard.IsNone, Is.True, "an off row steps nothing");

            _stage.Click(view.LookRows.Bodies[(int)BodyType.Male]);
            Frame();
            Assert.That(view.LookRows.BeardRight.interactable, Is.True);
            Assert.That(view.LookRows.BeardBox.color, Is.EqualTo(Config.TextColor));
        }

        /// <summary>The window's randomness is its own: a seed gives the same name and look, and every roll is a look the simulation takes.</summary>
        [Test]
        public void RandomLook_AlwaysValid_FixedSeeds()
        {
            var view = Open();
            var window = Controller();
            var simulation = Sim.GetSingleton<SimRandom>();
            for (int i = 0; i < 200; i++)
            {
                _stage.Click(view.LookRows.RandomLook);
                Frame();
                Assert.That(IsValid(window.Look), Is.True, window.Look.ToString());
                if (window.Look.Body == BodyType.Female)
                {
                    Assert.That(window.Look.Beard.IsNone, Is.True);
                }
            }

            Assert.That(Enumerable.Range(0, 200).Select(_ => { _stage.Click(view.LookRows.RandomLook); return window.Look; }).Distinct().Count(), Is.GreaterThan(10), "random");
            Assert.That(Sim.GetSingleton<SimRandom>(), Is.EqualTo(simulation), "never the simulation's randomness");
            Windows.TryCloseFocused();

            var first = Seeded(view, 7);
            var same = Seeded(view, 7);
            var other = Enumerable.Range(8, 8).Select(seed => Seeded(view, (uint)seed)).ToList();
            Assert.That(same, Is.EqualTo(first), "a seed rolls the same name and look");
            Assert.That(other, Has.Some.Not.EqualTo(first), "other seeds roll others");
        }

        /// <summary>A new config under the open window, the content as it was.</summary>
        [Test]
        public void ClassNumbers_RulesChanged_ReadAgain()
        {
            var view = Open();
            Frame();
            string before = view.Stats.Values[6].text;
            var rules = Sim.GetSingleton<StatRules>();
            rules.NeutralBaseStat -= 10;
            Sim.SetSingleton(rules);

            Frame();

            Assert.That(view.Stats.Labels[6].text, Is.EqualTo("Max health"), "precondition");
            Assert.That(view.Stats.Values[6].text, Is.Not.EqualTo(before));
        }

        [Test]
        public void Drawing_ClassStartingGear_NoHelmetSlot_ManifestsScale_NeverDimmed()
        {
            var view = Open();
            Frame();
            var portrait = view.Portrait;

            Assert.That(portrait.transform.localScale, Is.EqualTo(new Vector3(1.5f, 1.5f, 1f)), "the manifest's portrait scale");
            Assert.That(portrait.Layers[(int)UnitLayer.MainHand].enabled, Is.True, "the class's sword");
            Assert.That(portrait.Layers[(int)UnitLayer.Armor].enabled, Is.True, "and armor");
            Assert.That(portrait.Layers[(int)UnitLayer.Helmet].enabled, Is.False, "the leather cap left off");
            Assert.That(portrait.Layers[(int)UnitLayer.Hair].enabled, Is.True, "so the hair shows");
            Assert.That(portrait.DeadMark.enabled, Is.False, "never dimmed");
            Assert.That(portrait.Layers[(int)UnitLayer.Body].color.a, Is.EqualTo(1f));

            _stage.Click(Row(view, Cleric).Button);
            Frame();
            Assert.That(portrait.Layers[(int)UnitLayer.OffHand].enabled, Is.True, "the cleric's shield");
            Assert.That(portrait.Layers[(int)UnitLayer.Helmet].enabled, Is.False);
        }

        [Test]
        public void LeavingHubView_Closes()
        {
            var view = Open();
            var window = Controller();
            Assert.That(window.Kind, Is.EqualTo(WindowKind.Global));
            Assert.That(window.Character, Is.EqualTo(Entity.Null));

            var group = Sim.CreateGroup(Sim.Hire("Mira", "warrior"));
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            Tick();
            Frame();

            Assert.That(_stage.Watched.IsHub, Is.False, "precondition: a location watched");
            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.False);
            Assert.That(view.gameObject.activeSelf, Is.False);
        }

        /// <summary>Review Focus 3: a steady frame draws no row again, writes no text again and allocates nothing.</summary>
        [Test]
        public void Unchanged_NoRebuild_NoAllocation()
        {
            var view = Open();
            Tick();
            Tick();
            var window = Windows.Open(WindowId.Tavern);
            float now = 1000f;
            window.Refresh(now += 0.05f);
            window.Refresh(now += 0.05f);

            Assert.That(() =>
            {
                for (int i = 0; i < 30; i++)
                {
                    window.Refresh(now += 0.05f);
                }
            }, Is.Not.AllocatingGCMemory(), "steady");

            view.ClassRows[0].Forget();
            view.Stats.Values[0].SetText("");
            window.Refresh(now += 0.05f);
            Assert.That(view.ClassRows[0].Name.text, Is.Empty, "no row drawn again");
            Assert.That(view.Stats.Values[0].text, Is.Empty, "no number written again");

            Sim.Hire("Mira", "warrior");
            Frame();
            Assert.That(view.ClassRows[0].Name.text, Is.Not.Empty, "a hire draws the rows again");
        }

        private TavernView Open()
        {
            Frame();
            new BuildingWindows(Windows, _stage.Assets).Open(BuildingKind.Tavern);
            Frame();
            return _stage.Ui.Canvas.GetComponentsInChildren<TavernView>().Single();
        }

        private TavernController Controller()
        {
            return (TavernController)Windows.Open(WindowId.Tavern);
        }

        /// <summary>A controller of its own over the view with a seed: its first name and look.</summary>
        private (string Name, Appearance Look) Seeded(TavernView view, uint seed)
        {
            var names = new TavernNames(_stage.Assets, Config);
            var reader = new TavernReader(
                Sim.World,
                _stage.Roster,
                _stage.Assets,
                Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>()),
                Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EconomyRules>()),
                Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LevelingRules>()),
                Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<StatRules>()),
                Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>(), ComponentType.ReadOnly<Appearance>(), ComponentType.ReadOnly<EquipmentSlot>()));
            view.Forget();
            var window = new TavernController(view, reader, names, _stage.Clock, Sent, _stage.CharacterOrders, _stage.Rejections, _stage.Watched, Config, Windows, _stage.Parts.Confirm, new DismissReader(Sim.World), seed);
            return (view.Name.Text, window.Look);
        }

        private void WaitOutMessage(TavernView view)
        {
            for (int i = 0; i <= Config.RejectionSeconds + 1f; i++)
            {
                Frame();
            }

            Assert.That(view.Message.text, Is.Empty, "the line went");
        }

        private ClassRowView Row(TavernView view, ContentId classId)
        {
            return view.ClassRows.Single(row => row.gameObject.activeSelf && row.Class == classId);
        }

        private IReadOnlyList<string> NamesOf(BodyType body)
        {
            return body == BodyType.Female ? _stage.Assets.FemaleNames : _stage.Assets.MaleNames;
        }

        private string Item(string key)
        {
            return _stage.Assets.ItemName(new ContentId(key));
        }

        private bool IsValid(Appearance look)
        {
            return Sim.GetSingleton<ContentDatabase>().Blob.Value.Appearance.IsValid(look);
        }

        /// <summary>The content's look options for a body, in its order.</summary>
        private (List<ContentId> Hairstyles, List<ContentId> Beards) Options(BodyType body)
        {
            var blob = Sim.GetSingleton<ContentDatabase>().Blob;
            ref var options = ref blob.Value.Appearance;
            ref var own = ref body == BodyType.Female ? ref options.FemaleHairstyles : ref options.MaleHairstyles;
            var hairstyles = new List<ContentId>();
            var beards = new List<ContentId>();
            for (int i = 0; i < own.Length; i++)
            {
                hairstyles.Add(own[i].Id);
            }

            for (int i = 0; i < options.Beards.Length; i++)
            {
                beards.Add(options.Beards[i].Id);
            }

            return (hairstyles, beards);
        }

        /// <summary>Runs with these definitions' blob as the world's content (a re-bake), then puts the old one back.</summary>
        private void WithContent(ContentDefinitions definitions, System.Action act)
        {
            var old = Sim.GetSingleton<ContentDatabase>();
            using var blob = new ContentBlobBuilder().Build(definitions);
            Sim.SetSingleton(new ContentDatabase { Blob = blob });
            try
            {
                Frame();
                act();
            }
            finally
            {
                // The test blob is disposed before the world; nothing may read it after this.
                Sim.SetSingleton(old);
                Frame();
            }
        }

        /// <summary>What was sent, queued for the next tick as the real sender does.</summary>
        private void Deliver()
        {
            foreach (var (name, classId, look) in Sent.Hires)
            {
                Sim.Queue(new HireCharacterRequest { Name = name, ClassId = classId, IsLookChosen = look.HasValue, Look = look ?? default });
            }

            Sent.Hires.Clear();
        }

        /// <summary>A frame as the game's: the tick clock and the rejections first, then the UI's.</summary>
        private void Frame()
        {
            _stage.Clock.Observe(0f);
            _stage.Rejections.Sync();
            _stage.Refresh();
        }

        private void Tick()
        {
            Sim.Tick();
            Frame();
        }
    }
}
