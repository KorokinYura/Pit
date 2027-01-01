using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI.Wiki;
using UnityEngine;

namespace Pit.Tests.UI.Wiki
{
    /// <summary>An enemy's page: what it says of an open enemy, and what it keeps back of what is closed.</summary>
    public sealed class EnemyPageTests
    {
        private const string Rat = "rat";
        private const string King = "rat_king";
        private const string Closed = "???";
        private const float LineHeight = 12f;

        private ContentDefinitions _content = null!;
        private WikiWindowStage? _stage;

        [SetUp]
        public void SetUp()
        {
            _content = new TestContent().Create();
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _stage = null;
        }

        [Test]
        public void Head_SaysWhatTheEnemyIsAndHas()
        {
            var rat = Enemy(Rat);
            rat.Stats.MaxHp = 1234;
            rat.Stats.Defense = 85;
            rat.Stats.MagicDefense = 75;
            var page = Show(Rat).EnemyPage;

            Assert.That((page.Name.text, page.Kind.text, page.Killed.text), Is.EqualTo(("Rat", "Beast", "Killed: 0")));
            Assert.That(Stats(page), Is.EqualTo(new[] { ("Health", "1,234"), ("Physical attack", "6"), ("Physical defense", "85"), ("Magic defense", "75"), ("Experience", "20"), ("Gold", "1-3") }));
        }

        [Test]
        public void Head_LeavesOutTheAttackAndTheGoldItHasNot()
        {
            var rat = Enemy(Rat);
            rat.Stats.Attack = 0;
            rat.Stats.MagicAttack = 7;
            rat.GoldMin = rat.GoldMax = 0;
            var page = Show(Rat).EnemyPage;

            Assert.That(Stats(page).Select(stat => stat.Label), Is.EqualTo(new[] { "Health", "Magic attack", "Physical defense", "Magic defense", "Experience" }));
        }

        /// <summary>The attacks and the defenses are named as in the stats window, from UiConfig.StatLines.</summary>
        [Test]
        public void Stats_AreNamedAsInTheStatsWindow()
        {
            _stage = new WikiWindowStage(_content);
            var lines = Shown.Panel.Ui.Config.StatLines;
            lines[System.Array.FindIndex(lines, line => line.Stat == StatType.Defense)].Name = "Toughness";

            Assert.That(Stats(ShowMet(Rat).EnemyPage).Select(stat => stat.Label), Is.EqualTo(new[] { "Health", "Physical attack", "Toughness", "Magic defense", "Experience", "Gold" }));
        }

        [Test]
        public void Gold_AlwaysAsMuch_IsOneNumber()
        {
            Enemy(Rat).GoldMin = Enemy(Rat).GoldMax = 5;

            Assert.That(Stats(Show(Rat).EnemyPage).Last(), Is.EqualTo(("Gold", "5")));
        }

        /// <summary>The picture takes eight lines; the numbers of an enemy that has them all take nine.</summary>
        [Test]
        public void FirstPart_StandsUnderTheLongerOfPictureAndNumbers([Values] bool hasBothAttacks)
        {
            Enemy(Rat).Stats.MagicAttack = hasBothAttacks ? 7 : 0;
            Show(Rat);

            float y = ((RectTransform)Shown.View.GetComponentsInChildren<WikiHeaderView>()[0].transform).anchoredPosition.y;
            Assert.That(y, Is.EqualTo(-((hasBothAttacks ? 9f : 8f) * LineHeight) - 3f));
        }

        /// <summary>Look.Idle's first frame: a unit to a pixel, in the middle, its lowest row on the frame's floor.</summary>
        [Test]
        public void Picture_StandsOnTheFloor_Unscaled()
        {
            var page = Show(Rat).EnemyPage;
            Assert.That(Shown.Panel.Assets.TryGetEnemy(new ContentId(Rat), out var asset), Is.True);
            var sprite = asset!.Look.Idle.Frames[0];
            var rect = page.Picture.rectTransform;

            Assert.That(page.Picture.sprite, Is.SameAs(sprite));
            Assert.That(rect.rect.size, Is.EqualTo(sprite.rect.size));
            Assert.That(-rect.anchoredPosition.y + rect.rect.height, Is.EqualTo(84f));
            Assert.That(rect.anchoredPosition.x, Is.EqualTo((112f - sprite.rect.width) / 2f).Within(0.5f));
            Assert.That(rect.anchoredPosition.x % 1f, Is.Zero, "on whole units");
        }

        [Test]
        public void Behavior_SaysWhoAttacksFirst_AndWhoHelps()
        {
            MakeClan();
            Enemy(Rat).Temperament = Temperament.Passive;
            var page = Show(Rat, King).EnemyPage;

            Assert.That(page.Behavior.text, Is.EqualTo("Passive: never attacks first."));
            Assert.That(Labels(), Does.Contain("Helped by"));
            Assert.That(Shown.LinesUnder("Helped by").Select(line => (line.Text.text, line.Target)), Is.EqualTo(new[] { ("Rat", default(ContentId)), ("Rat king", new ContentId(King)) }), "its own name leads nowhere");
            Assert.That(Shown.LinesUnder("Helped by")[0].Text.color, Is.EqualTo(Shown.Panel.Ui.Config.TextColor));

            Shown.Panel.Click(Shown.LinesUnder("Helped by")[1]);
            Shown.Refresh();
            Assert.That((page.Name.text, page.Behavior.text), Is.EqualTo(("Rat king", "Aggressive: attacks anyone who comes near.")), "a helper's name leads to it");
        }

        [Test]
        public void NobodyHelps_FightsAlone_WithoutAHeader()
        {
            Enemy(Rat).Temperament = Temperament.Passive;
            var page = Show(Rat).EnemyPage;

            Assert.That(page.Behavior.text, Is.EqualTo("Passive: never attacks first. Fights alone."));
            Assert.That(Labels(), Is.EqualTo(new[] { "Behavior", "Found in", "Drops" }));
        }

        [Test]
        public void ClanMateNotMet_IsQuestionMarks()
        {
            MakeClan();
            Show(Rat);

            var mate = Shown.LinesUnder("Helped by")[1];
            Assert.That((mate.Text.text, mate.Target, mate.Text.color), Is.EqualTo((Closed, default(ContentId), Shown.Panel.Ui.Config.DisabledTextColor)));
        }

        /// <summary>The king lives only in the cellar, where nothing leads from the arena.</summary>
        [Test]
        public void ClanMateNotListed_IsLeftOut()
        {
            MakeClan();
            ShowFrom("arena", Rat);

            Assert.That(Shown.LinesUnder("Helped by").Select(line => line.Text.text), Is.EqualTo(new[] { "Rat" }));
        }

        [Test]
        public void OpenPlace_IsAPlainName()
        {
            Show(Rat);

            var place = Shown.LinesUnder("Found in").Single();
            Assert.That((place.Text.text, place.Target, place.Text.color), Is.EqualTo((Shown.Panel.Assets.LocationName(new ContentId("field")), default(ContentId), Shown.Panel.Ui.Config.TextColor)));
        }

        [Test]
        public void ClosedPlace_ShowsQuestionMarks()
        {
            // A quest of the catalog the window shows.
            _content.Quests.Add(new QuestDefinition { Key = "no_water_today", Objectives = _content.Quests[0].Objectives, OpensLocations = { "field" } });
            ShowFrom("arena", Rat);

            Assert.That(Shown.LinesUnder("Found in").Select(line => line.Text.text), Is.EqualTo(new[] { Closed }));
        }

        [Test]
        public void ClosedPlaceOutOfReach_IsLeftOut()
        {
            ShowFrom("arena", Rat);

            Assert.That(Labels(), Does.Not.Contain("Found in"), "its only place, so the header too");
        }

        [Test]
        public void OpenDrop_SaysItsChance_AndItsCountWhenItCanBeMore()
        {
            LootOf(Rat).Entries[1].Min = 1;
            LootOf(Rat).Entries[1].Max = 2;
            LootOf(Rat).Entries.Add(new LootEntryDefinition { Item = "leather", ChancePermille = 300, Min = 3, Max = 3 });
            _stage = new WikiWindowStage(_content);
            foreach (string item in new[] { "rat_tail", "rusty_sword", "leather" })
            {
                _stage.Player.FindDrop(Rat, item);
            }

            _stage.Player.Meet(Rat);
            _stage.OpenOn(Rat);

            Assert.That(Shown.Headers.Single(header => header.Label == "Drops").Right, Is.EqualTo("Chance per kill"));
            Assert.That(Shown.Drops.Select(drop => (drop.Name.Text.text, drop.Value.text)), Is.EqualTo(new[] { (ItemName("rat_tail"), "100%"), (ItemName("rusty_sword"), "x1-2  10%"), (ItemName("leather"), "x3  30%") }));
            var slot = Shown.Drops[0].Slot;
            Assert.That((slot.Icon.enabled, slot.Icon.sprite, slot.Unknown.gameObject.activeSelf), Is.EqualTo((true, Shown.Panel.Assets.ItemIcon(new ContentId("rat_tail")), false)));

            Shown.Panel.Hover(slot);
            Assert.That((Shown.Panel.Tooltip.gameObject.activeSelf, Shown.Panel.Tooltip.Name.text), Is.EqualTo((true, ItemName("rat_tail"))));
            Shown.Panel.Leave(slot);
            Assert.That(Shown.Panel.Tooltip.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void ClosedDrop_ShowsNoNameNoIconNoChance()
        {
            Show(Rat);

            Assert.That(Shown.Drops, Has.Length.EqualTo(2));
            foreach (var drop in Shown.Drops)
            {
                Assert.That((drop.Name.Text.text, drop.Name.Target, drop.Value.text), Is.EqualTo((Closed, default(ContentId), "?")));
                Assert.That((drop.Slot.Icon.enabled, drop.Slot.Item, drop.Slot.Unknown.gameObject.activeSelf), Is.EqualTo((false, default(ContentId), true)));
                Assert.That(drop.Slot.Back.color, Is.EqualTo(Shown.Panel.Ui.Config.EmptySlotColor), "its rarity neither");
                foreach (var part in new Component[] { drop.Slot, drop.Name })
                {
                    Shown.Panel.Hover(part);
                    Assert.That(Shown.Panel.Tooltip.gameObject.activeSelf, Is.False, $"{part.name}'s tooltip");
                    Shown.Panel.Leave(part);
                }
            }
        }

        /// <summary>A table goes from likely to rare, so a closed drop in its place there would tell about its chance.</summary>
        [Test]
        public void ClosedLikelierDrop_StandsAfterTheOpenOne()
        {
            _stage = new WikiWindowStage(_content);
            _stage.Player.Meet(Rat);
            _stage.Player.FindDrop(Rat, "rusty_sword");
            _stage.OpenOn(Rat);
            Assert.That(Shown.Drops.Select(drop => (drop.Name.Text.text, drop.Value.text)), Is.EqualTo(new[] { (ItemName("rusty_sword"), "10%"), (Closed, "?") }));

            _stage.Player.FindDrop(Rat, "rat_tail");
            Shown.Refresh();
            Assert.That(Shown.Drops.Select(drop => drop.Name.Text.text), Is.EqualTo(new[] { ItemName("rat_tail"), ItemName("rusty_sword") }), "both open: as in the table");
        }

        /// <summary>The pointer rests on its slot all the while: open, it has its tooltip at once; closed again, none, and still hovered.</summary>
        [Test]
        public void DropOpensAndCloses_UnderARestingPointer_TooltipFollows()
        {
            Show(Rat);
            Shown.Panel.Wiki.CanShowAll = true;
            var slot = Shown.Drops[0].Slot;
            var tooltip = Shown.Panel.Tooltip;
            Shown.Panel.Hover(slot);
            Assert.That(tooltip.gameObject.activeSelf, Is.False, "closed");

            Shown.Panel.Wiki.ShowsAll = true;
            Shown.Refresh();
            Assert.That((tooltip.gameObject.activeSelf, tooltip.Name.text), Is.EqualTo((true, ItemName("rat_tail"))));

            Shown.Panel.Wiki.ShowsAll = false;
            Shown.Refresh();
            Assert.That((tooltip.gameObject.activeSelf, tooltip.Hovered), Is.EqualTo((false, (RectTransform)slot.transform)), "closed again");

            Shown.Player.FindDrop(Rat, "rat_tail");
            Shown.Refresh();
            Assert.That((tooltip.gameObject.activeSelf, tooltip.Name.text), Is.EqualTo((true, ItemName("rat_tail"))), "found");
        }

        /// <summary>As the gap leaves it room, and with room for just the name: whole, without a tooltip. A unit less: cut, with one.</summary>
        [Test]
        public void DropName_ThatFits_IsNeverCut()
        {
            LootOf(Rat).Entries[0] = new LootEntryDefinition { Item = "heal_potion", ChancePermille = 300, Min = 1, Max = 2 };
            _stage = new WikiWindowStage(_content);
            _stage.Player.Meet(Rat);
            _stage.Player.FindDrop(Rat, "heal_potion");
            _stage.OpenOn(Rat);
            var drop = Shown.Drops[0];
            var potion = new ContentId("heal_potion");
            string name = ItemName("heal_potion");

            Assert.That(drop.Value.text, Is.EqualTo("x1-2  30%"));
            Assert.That(IsCut(drop.Name), Is.False, "beside the shipped gap");

            drop.Gap = drop.Value.rectTransform.rect.width - Mathf.Ceil(drop.Value.preferredWidth) - Mathf.Round(drop.Name.Text.preferredWidth);
            drop.Show(potion, name, "x1-2  30%");
            Shown.Panel.Hover(drop.Name);
            Assert.That((IsCut(drop.Name), Shown.Panel.Tooltip.gameObject.activeSelf), Is.EqualTo((false, false)), "room for just the name");
            Shown.Panel.Leave(drop.Name);

            drop.Gap++;
            drop.Show(potion, name, "x1-2  30%");
            Shown.Panel.Hover(drop.Name);
            Assert.That((IsCut(drop.Name), Shown.Panel.Tooltip.gameObject.activeSelf), Is.EqualTo((true, true)), "a unit less");
        }

        /// <summary>A name too long for its place gives way to the value: cut, and whole in its tooltip.</summary>
        [Test]
        public void LongDropName_IsCut_TheValueNever()
        {
            LootOf(Rat).Entries[0] = new LootEntryDefinition { Item = "stable_weapon_scroll", ChancePermille = 15, Min = 10, Max = 20 };
            _stage = new WikiWindowStage(_content);
            _stage.Player.Meet(Rat);
            _stage.Player.FindDrop(Rat, "stable_weapon_scroll");
            _stage.OpenOn(Rat);

            var drop = Shown.Drops[0];
            float valueLeft = drop.Value.rectTransform.anchoredPosition.x + drop.Value.rectTransform.rect.width - drop.Value.preferredWidth;
            Assert.That(drop.Value.text, Is.EqualTo("x10-20  1.5%"));
            Assert.That(drop.Name.Text.rectTransform.anchoredPosition.x + drop.Name.Text.rectTransform.rect.width, Is.LessThan(valueLeft));
            Assert.That(drop.Name.Text.preferredWidth, Is.GreaterThan(drop.Name.Text.rectTransform.rect.width), "precondition: cut");
            Shown.Panel.Hover(drop.Name);
            Assert.That(Shown.Panel.Tooltip.Name.text, Is.EqualTo(ItemName("stable_weapon_scroll")));
        }

        [Test]
        public void RareList_WithNothingOpen_ShowsNoChance()
        {
            AddRareList();
            Show(Rat);

            Assert.That(Shown.Headers.Last(), Is.EqualTo(("One of these, rarely", "?")));
            Assert.That(Shown.RareSlots.Select(slot => (slot.Item, slot.Icon.enabled)), Is.EqualTo(new[] { (default(ContentId), false), (default(ContentId), false) }));
        }

        [Test]
        public void RareList_WithOneOpen_ShowsItsChance()
        {
            AddRareList();
            _stage = new WikiWindowStage(_content);
            _stage.Player.Meet(Rat);
            _stage.Player.FindDrop(Rat, "iron_helmet");
            _stage.OpenOn(Rat);

            Assert.That(Shown.Headers.Last(), Is.EqualTo(("One of these, rarely", "0.1%")));
            Assert.That(Shown.RareSlots.Select(slot => slot.Item), Is.EqualTo(new[] { default, new ContentId("iron_helmet") }));
        }

        [Test]
        public void RareSlot_Click_OpensTheItem()
        {
            AddRareList();
            _stage = new WikiWindowStage(_content);
            _stage.Player.Meet(Rat);
            _stage.Player.FindDrop(Rat, "iron_helmet");
            var view = _stage.OpenOn(Rat);

            Shown.Panel.Click(Shown.RareSlots[0]);
            Shown.Refresh();
            Assert.That(view.EnemyPage.gameObject.activeInHierarchy, Is.True, "a closed slot does nothing");

            Shown.Panel.Click(Shown.RareSlots[1]);
            Shown.Refresh();
            Assert.That((view.ItemPage.gameObject.activeInHierarchy, view.ItemPage.Name.text), Is.EqualTo((true, ItemName("iron_helmet"))));
        }

        /// <summary>A drop that opens while the page is shown is drawn on it.</summary>
        [Test]
        public void DropFound_WhileOpen_OpensItsLine()
        {
            Show(Rat);

            Shown.Player.FindDrop(Rat, "rat_tail");
            Shown.Refresh();

            Assert.That(Shown.Drops.Select(drop => drop.Name.Text.text), Is.EqualTo(new[] { ItemName("rat_tail"), Closed }));
        }

        /// <summary>A page after a longer one shows none of that one's parts, and the column is as long as its own.</summary>
        [Test]
        public void ShorterPage_AfterALongerOne_KeepsNothingOfIt()
        {
            AddRareList();
            MakeClan();
            LootOf(King).Entries.Clear();
            Enemy(King).Clan = "";
            Enemy(King).AssistRange = 0f;
            var view = Show(Rat, King);
            float longer = view.Details.Scroll.content.sizeDelta.y;

            Shown.Choose(King);

            Assert.That(Labels(), Is.EqualTo(new[] { "Behavior", "Found in" }));
            Assert.That((Shown.Drops.Length, Shown.RareSlots.Length, Shown.Lines.Length), Is.EqualTo((0, 0, 1)));
            // The head's eight lines, two headers of two, a line of behavior and one of its place.
            Assert.That(view.Details.Scroll.content.sizeDelta.y, Is.EqualTo(14 * LineHeight).And.LessThan(longer));
        }

        /// <summary>A link has its color, the chosen one under the pointer, and only as much room as its name.</summary>
        [Test]
        public void Link_LightsUpUnderThePointer()
        {
            MakeClan();
            Show(Rat, King);
            var config = Shown.Panel.Ui.Config;
            var link = Shown.LinesUnder("Helped by")[1];

            Assert.That(link.Text.color, Is.EqualTo(config.LinkColor));
            Assert.That(link.Text.rectTransform.rect.width, Is.EqualTo(link.Text.preferredWidth).Within(2f));
            Shown.Panel.Hover(link);
            Assert.That(link.Text.color, Is.EqualTo(config.ChosenColor));
            Shown.Panel.Leave(link);
            Assert.That(link.Text.color, Is.EqualTo(config.LinkColor));
            Shown.Panel.RightClick(link);
            Shown.Refresh();
            Assert.That(Shown.View.EnemyPage.Name.text, Is.EqualTo("Rat"), "only a left click opens it");
        }

        private WikiWindowStage Shown => _stage!;

        private WikiView Show(string enemy, params string[] alsoMet)
        {
            _stage = new WikiWindowStage(_content);
            return ShowMet(enemy, alsoMet);
        }

        /// <summary>In a game that began there, with no other location open.</summary>
        private WikiView ShowFrom(string startLocation, string enemy)
        {
            _stage = new WikiWindowStage(_content, startLocation);
            return ShowMet(enemy);
        }

        private WikiView ShowMet(string enemy, params string[] alsoMet)
        {
            Shown.Player.Meet(enemy);
            foreach (string other in alsoMet)
            {
                Shown.Player.Meet(other);
            }

            return Shown.OpenOn(enemy);
        }

        private EnemyDefinition Enemy(string key) => _content.Enemies.Single(enemy => enemy.Key == key);

        private LootTableDefinition LootOf(string enemy) => _content.LootTables.Single(table => table.Key == Enemy(enemy).LootTable);

        private void MakeClan()
        {
            foreach (string key in new[] { Rat, King })
            {
                Enemy(key).Clan = "rats";
                Enemy(key).AssistRange = 3f;
            }
        }

        private void AddRareList()
        {
            LootOf(Rat).Rolls.Add(new LootRollDefinition { ChancePerMillion = 1000, Items = new List<string> { "iron_sword", "iron_helmet" } });
        }

        private bool IsCut(LinkView name)
        {
            name.Text.ForceMeshUpdate();
            return name.Text.isTextTruncated;
        }

        private string ItemName(string key) => Shown.Panel.Assets.ItemName(new ContentId(key));

        private string[] Labels() => Shown.Headers.Select(header => header.Label).ToArray();

        private (string Label, string Value)[] Stats(EnemyPage page)
        {
            return page.StatLabels.Zip(page.StatValues, (label, value) => (label, value)).Where(stat => stat.label.gameObject.activeSelf).Select(stat => (stat.label.text, stat.value.text)).ToArray();
        }
    }
}
