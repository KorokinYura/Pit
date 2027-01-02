using System.Text;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Shop;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.Tests.UI
{
    public sealed class ItemTooltipTests
    {
        private readonly Entity _instance = new Entity { Index = 5, Version = 1 };
        private ItemStage _stage = null!;
        private RectTransform _slot = null!;

        private Tooltip Tooltip => _stage.Parts.Tooltip;

        [SetUp]
        public void SetUp()
        {
            _stage = new ItemStage();
            _slot = _stage.CreateSlot(100f, 400f);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        /// <summary>Everything else is on the card.</summary>
        [Test]
        public void Tooltip_ShowsNameAndStatsOnly()
        {
            Show(new ShownItem(_stage.Sword, isLocked: true, place: ItemPlace.Inventory));

            Assert.That(Tooltip.Name.text, Is.EqualTo("Fine sword"));
            Assert.That(Tooltip.Name.color, Is.EqualTo(_stage.Ui.Config.ItemNameColor));
            AssertBody("Physical attack 6");
            AssertColor(0, "Physical attack 6".Length, _stage.Ui.Config.LineColors.Gain, "a stat line");

            Show(new ShownItem(_stage.Ring, place: ItemPlace.Equipment));
            Assert.That(Tooltip.Name.text, Is.EqualTo("Plain ring"));
            AssertBody("Physical attack 10%", "Basic crit chance 0.5%");
        }

        [Test]
        public void Tooltip_EnhancedItem_NameHasPlusN_StatsIncludeEnhancement()
        {
            Show(new ShownItem(_stage.Sword, _instance, level: 3, place: ItemPlace.Inventory));

            Assert.That(Drawn(Tooltip.Name), Is.EqualTo("+3 Fine sword"));
            AssertBody("Max health 6", "Physical attack 9 (6 +3)");
            int bracket = "Max health 6\nPhysical attack 9 (6 ".Length;
            AssertColor(bracket, 2, _stage.Ui.Config.EnhancementColor, "the enhancement's part");
            AssertColor(bracket - 1, 1, _stage.Ui.Config.LineColors.Gain, "before it");
        }

        [Test]
        public void Tooltip_ItemWithoutStats_ShowsOnlyName()
        {
            Show(new ShownItem(_stage.Potion, place: ItemPlace.Inventory));

            Assert.That(Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Potion"));
            Assert.That(Tooltip.Description.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Tooltip_HealPotion_NameAndWhatItGives()
        {
            Show(new ShownItem(_stage.HealPotion, place: ItemPlace.Inventory));

            Assert.That(Tooltip.Name.text, Is.EqualTo("Healing potion"));
            AssertBody("Restores 40% of maximum health", "Cooldown 3 s");
            AssertColor(0, 1, _stage.Ui.Config.LineColors.Gain, "what using it gives");
            AssertColor("Restores 40% of maximum health\n".Length, "Cooldown 3 s".Length, _stage.Ui.Config.LineColors.Cooldown, "its cooldown, as a skill's");
        }

        /// <summary>A recipe that makes several says how many; no shipped one does.</summary>
        [Test]
        public void Tooltip_RecipeOfTwo_SaysHowManyItMakes()
        {
            var recipe = TeachTwoPotions();
            try
            {
                Show(new ShownItem(_stage.Scroll, place: ItemPlace.Stash));

                AssertBody("Makes 2 Potion", "3 Rat tail");
                AssertColor(0, "Makes 2 Potion".Length, _stage.Ui.Config.LineColors.Gain, "what it makes");
            }
            finally
            {
                Object.DestroyImmediate(recipe);
            }
        }

        [Test]
        public void Tooltip_Recipe_EachLineClosesItsColor()
        {
            var recipe = TeachTwoPotions();
            try
            {
                Show(new ShownItem(_stage.Scroll, place: ItemPlace.Stash));

                string[] lines = Tooltip.Description.text.Split('\n');
                Assert.That(lines, Has.Length.EqualTo(2), "precondition");
                Assert.That(lines, Has.All.StartsWith("<color="));
                Assert.That(lines, Has.All.Matches<string>(line => line.EndsWith(ColorTag.End, System.StringComparison.Ordinal)));
            }
            finally
            {
                Object.DestroyImmediate(recipe);
            }
        }

        [Test]
        public void Tooltip_EmptyEquipmentSlot_NamesKind()
        {
            _stage.Parts.ItemTooltip.Show(_slot, _slot, default, EquipmentSlotKind.MainHand);

            Assert.That(Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Main hand"));
            Assert.That(Tooltip.Description.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void HoveredSlotChanged_TooltipUpdates()
        {
            Show(new ShownItem(_stage.Sword));
            var tooltips = _stage.Parts.ItemTooltip;

            tooltips.Refresh(_slot, new ShownItem(_stage.Sword, _instance, level: 1));
            Assert.That(Drawn(Tooltip.Name), Is.EqualTo("+1 Fine sword"));
            tooltips.Refresh(_stage.CreateSlot(0f, 0f), new ShownItem(_stage.Ring));
            Assert.That(Drawn(Tooltip.Name), Is.EqualTo("+1 Fine sword"), "another slot's");
            tooltips.Refresh(_slot, default);
            Assert.That(Tooltip.gameObject.activeSelf, Is.False, "emptied");
            tooltips.Refresh(_slot, new ShownItem(_stage.Ring));
            Assert.That(Tooltip.gameObject.activeSelf, Is.True, "filled again under the resting pointer");
            Assert.That(Tooltip.Name.text, Is.EqualTo("Plain ring"));

            Tooltip.Hide();
            tooltips.Refresh(_slot, new ShownItem(_stage.Sword));
            Assert.That(Tooltip.gameObject.activeSelf, Is.False, "the pointer left");
        }

        /// <summary>A weapon says its own attack speed, as the stats window writes it, before what it adds to its holder's.</summary>
        [Test]
        public void Weapon_BothAttacksAndSpeed_ShieldNone()
        {
            Assert.That(_stage.Assets.TryGetItem(_stage.Sword, out var sword), Is.True, "precondition");
            sword!.AttackSpeed = 80;
            sword.Modifiers.Add(new StatModifierEntry { Stat = StatType.MagicAttack, Flat = 2 });
            sword.Modifiers.Add(new StatModifierEntry { Stat = StatType.AttackSpeed, Percent = 5 });
            Show(new ShownItem(_stage.Sword, place: ItemPlace.Inventory));
            AssertBody("Physical attack 6", "Magic attack 2", "Attack speed 80%", "Attack speed 5% of total");

            sword.Weapon = WeaponType.Shield;
            sword.AttackSpeed = 0;
            sword.Modifiers.Clear();
            sword.Modifiers.Add(new StatModifierEntry { Stat = StatType.Defense, Flat = 4 });
            Show(new ShownItem(_stage.Sword, place: ItemPlace.Inventory));
            AssertBody("Physical defense 4");
        }

        /// <summary>An item that gives a base stat names it, first.</summary>
        [Test]
        public void BaseStat_NamedFirst()
        {
            Assert.That(_stage.Assets.TryGetItem(_stage.Ring, out var ring), Is.True, "precondition");
            ring!.Modifiers.Add(new StatModifierEntry { Stat = StatType.Wisdom, Flat = 3 });

            Show(new ShownItem(_stage.Ring));

            AssertBody("Wisdom 3", "Physical attack 10%", "Basic crit chance 0.5%");
        }

        /// <summary>A stat written as a percent: the percent of it reads unlike the points of it.</summary>
        [Test]
        public void PercentStat_FlatAndPercent_ReadApart()
        {
            Show(new ShownItem(_stage.SwiftRing));
            AssertBody("Attack speed 10%", "Attack speed 10% of total");
        }

        /// <summary>An enhanced percent says both its parts as percents, alike (review, Plan 06 M2 Task 6).</summary>
        [Test]
        public void PercentStat_Enhanced_BothPartsAsPercents()
        {
            Show(new ShownItem(_stage.SwiftRing, level: 1));
            AssertBody("Attack speed 10%", "Attack speed 15% of total (10% +5%)");
        }

        /// <summary>The total has its sign (Yura, 2026-12-28), its parts in brackets as any stat's.</summary>
        [Test]
        public void Regeneration_Enhanced_TotalHasPlus()
        {
            Assert.That(_stage.Assets.TryGetItem(_stage.LeatherCap, out var cap), Is.True, "precondition");
            cap!.MaxEnhancementLevel = 10;
            cap.Modifiers.Add(new StatModifierEntry { Stat = StatType.ManaRegen, Flat = 2 });
            cap.EnhancementModifiers.Add(new StatModifierEntry { Stat = StatType.ManaRegen, Flat = 1 });

            Show(new ShownItem(_stage.LeatherCap, level: 3));

            AssertBody("Mana regeneration +5 (2 +3)");
        }

        [Test]
        public void NegativeModifier_HasItsSign()
        {
            var text = new StringBuilder();
            var line = new StatLine { Format = StatFormat.PermilleAsPercent };
            line.Append(text, -5, perInterval: "");
            Assert.That(text.ToString(), Is.EqualTo("-0.5%"));
        }

        [Test]
        public void Tooltip_BarItemSlot_SameShortText()
        {
            using var bar = new BottomBarStage();
            bar.SetSlot(bar.Hero, 0, itemKey: "iron_sword");
            bar.Refresh();
            bar.Hover(bar.View.Slots[0]);
            var shown = bar.Tooltip;
            Assert.That(shown.gameObject.activeSelf, Is.True, "precondition");
            var drawn = (shown.Name.text, shown.Name.color, shown.Description.text);

            bar.Parts.ItemTooltip.Show(_slot, _slot, new ShownItem(new ContentId("iron_sword"), place: ItemPlace.Inventory));

            Assert.That(drawn, Is.EqualTo((shown.Name.text, shown.Name.color, shown.Description.text)));
            Assert.That(default(DrawnText).Of(shown.Description), Is.EqualTo("Physical attack 22\nMagic attack 8\nAttack speed 100%"), "its stats only, the total without +");
        }

        [TestCase("sapphire_ring", "Max mana 20\nMana regeneration +2\nMagic defense 20")]
        [TestCase("jade_necklace", "Health regeneration +3\nMagic defense 25")]
        public void Tooltip_ShippedRegeneration_ReadsAsPlus(string item, string body)
        {
            using var bar = new BottomBarStage();

            bar.Parts.ItemTooltip.Show(_slot, _slot, new ShownItem(new ContentId(item), place: ItemPlace.Inventory));

            Assert.That(default(DrawnText).Of(bar.Tooltip.Description), Is.EqualTo(body));
        }

        /// <summary>
        /// Decision 18: a shop slot's tooltip ends with the shop's lines, the right-click ones and never a left click's,
        /// written when the pointer comes over it or what the hovered slot shows changed, and only then.
        /// </summary>
        [Test]
        public void ShopLines_UnderStats_WrittenOnlyWhenHoverOrItemChanged()
        {
            var lines = new CountedLines(new ShopTips(_stage.Parts.ItemText), _stage.Sword);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Pit/Presentation/UI/ItemSlot.prefab");
            var slot = Object.Instantiate(prefab, _stage.Ui.Canvas.transform, false).GetComponent<ItemSlotView>();
            slot.Attach(_stage.Ui.Config, _stage.Parts.Looks, Tooltip, _stage.Parts.ItemTooltip, lines, 3);
            var sword = new SlotItem(_stage.Sword, 1, Entity.Null, 0, false);
            slot.ShowAt(sword, ItemPlace.ShopGood, false);
            Assert.That(lines.Writes, Is.EqualTo(0), "not hovered");

            ExecuteEvents.Execute(slot.Slot.gameObject, new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
            Assert.That(lines.Writes, Is.EqualTo(1), "hovered");
            Assert.That(lines.View, Is.EqualTo(3), "its view's lines");
            AssertBody("Physical attack 6", "One-handed sword · Rank 2", "Price 300", "Right click: one to the list");
            var config = _stage.Ui.Config;
            int kind = Parsed().IndexOf("One-handed", System.StringComparison.Ordinal);
            AssertColor(kind, "One-handed sword · Rank 2".Length, config.ItemKindColor, "the kind line");
            AssertColor(Parsed().IndexOf("Price", System.StringComparison.Ordinal), "Price 300".Length, config.PriceColor, "the price");
            AssertColor(Parsed().IndexOf("Right click", System.StringComparison.Ordinal), "Right click: one to the list".Length, config.HintColor, "the hint");
            Assert.That(Tooltip.Description.text, Does.Not.Contain("Left click"));

            slot.ShowAt(sword, ItemPlace.ShopGood, false);
            Assert.That(lines.Writes, Is.EqualTo(1), "drawn again unchanged");
            slot.ShowAt(new SlotItem(_stage.Sword, 2, Entity.Null, 0, false), ItemPlace.ShopGood, false);
            Assert.That(lines.Writes, Is.EqualTo(2), "its count changed");
            slot.ShowAt(new SlotItem(_stage.Sword, 2, Entity.Null, 0, false), ItemPlace.ShopDimmed, true);
            Assert.That(lines.Writes, Is.EqualTo(3), "dimmed");

            ExecuteEvents.Execute(slot.Slot.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
            slot.ShowAt(sword, ItemPlace.ShopGood, false);
            Assert.That(lines.Writes, Is.EqualTo(3), "the pointer left");
        }

        /// <summary>
        /// Yura's reference (answer 10): the short tooltip says the type at the name's right and, for a set's piece, one line
        /// with how many of the set its owner wears.
        /// </summary>
        [Test]
        public void Tooltip_SetLine_Count()
        {
            var worn = _stage.WornSetsOf(_stage.Wear("cloth_hood", "cloth_armor"));

            Show(new ShownItem(_stage.ClothArmor, place: ItemPlace.Inventory, sets: worn));

            Assert.That((Tooltip.Name.text, Tooltip.Type.text), Is.EqualTo(("Cloth armor", "Robe")));
            Assert.That(Parsed(), Is.EqualTo("Max health 5\nPhysical defense 1\nCloth set (2/4)"));
            Show(new ShownItem(_stage.LeatherCap, place: ItemPlace.Inventory, sets: worn));
            Assert.That(Tooltip.Description.gameObject.activeSelf, Is.False, "no set, no stats");
        }

        /// <summary>Gloves in several sets say the one that gives its bonuses to their wearer, the robe's for no one's.</summary>
        [TestCase("greywatch_robe", "Greywatch robe set (2/4)")]
        [TestCase("greywatch_armor", "Greywatch armor set (2/4)")]
        [TestCase("", "Greywatch robe set (0/4)")]
        public void Tooltip_SharedGloves_TheSetThatGivesItsBonuses(string armor, string line)
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false);
            using var ui = new UiStage(sim.World);
            var parts = new UiParts(ui, new ContentAssetIndex(new ShippedContent().LoadCatalog()), new Controls());
            var slot = (RectTransform)new GameObject("Slot", typeof(RectTransform)).transform;
            slot.SetParent(ui.Canvas.transform, false);
            var worn = default(WornSets);
            if (armor.Length > 0)
            {
                var layout = default(EquipmentLayout);
                var hero = sim.Hire("a", "warrior");
                sim.Equip(hero, armor, layout.SlotOf(EquipmentSlotKind.Armor));
                sim.Equip(hero, "greywatch_gloves", layout.SlotOf(EquipmentSlotKind.Gloves));
                ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
                worn = new WornSets(sim.EntityManager.GetBuffer<EquipmentSlot>(hero, true), ref content);
            }

            parts.ItemTooltip.Show(slot, slot, new ShownItem(new ContentId("greywatch_gloves"), place: ItemPlace.Inventory, sets: worn));
            parts.Tooltip.Description.ForceMeshUpdate();

            Assert.That(parts.Tooltip.Description.GetParsedText(), Does.EndWith("\n" + line));
        }

        /// <summary>Gloves and boots of no armor type go with any armor (Yura), and the corner says so.</summary>
        [Test]
        public void Tooltip_GlovesAndBootsWithoutAType_AnyArmor([Values("cloth_gloves", "cloth_boots")] string key)
        {
            Show(new ShownItem(new ContentId(key), place: ItemPlace.Inventory));

            Assert.That(Tooltip.Type.text, Is.EqualTo("Any armor"));
        }

        /// <summary>A stash item's set line counts the selected character's pieces, and follows them while it shows.</summary>
        [Test]
        public void Tooltip_StashItem_FollowsSelectedCharactersPieces()
        {
            var hero = _stage.Wear("cloth_hood");
            _stage.Sim.Tick();
            Assert.That(_stage.Parts.Selection.TrySelect(hero), Is.True, "precondition");
            _stage.Parts.SelectedSets.Read();
            Show(new ShownItem(_stage.ClothArmor, place: ItemPlace.Stash));
            Assert.That(Parsed(), Does.EndWith("Cloth set (1/4)"));

            _stage.Sim.Equip(hero, "cloth_gloves", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Gloves));
            _stage.Parts.ItemTooltip.Sync();
            Assert.That(Parsed(), Does.EndWith("Cloth set (1/4)"), "not read yet");
            _stage.Parts.SelectedSets.Read();
            _stage.Parts.ItemTooltip.Sync();
            Assert.That(Parsed(), Does.EndWith("Cloth set (2/4)"));

            Tooltip.Hide();
            _stage.Sim.Equip(hero, "cloth_boots", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Boots));
            _stage.Parts.SelectedSets.Read();
            _stage.Parts.ItemTooltip.Sync();
            Assert.That(Tooltip.gameObject.activeSelf, Is.False, "the pointer left: it stays hidden");
        }

        /// <summary>Makes the stage's scroll a recipe of two potions, of three rat tails; the caller destroys it.</summary>
        private RecipeAsset TeachTwoPotions()
        {
            Assert.That(_stage.Assets.TryGetItem(_stage.Scroll, out var page), Is.True, "precondition");
            Assert.That(_stage.Assets.TryGetItem(_stage.Potion, out var potion), Is.True, "precondition");
            Assert.That(_stage.Assets.TryGetItem(_stage.RatTail, out var tail), Is.True, "precondition");
            var recipe = ScriptableObject.CreateInstance<RecipeAsset>();
            recipe.Result = potion;
            recipe.ResultCount = 2;
            recipe.Ingredients.Add(new RecipeIngredientEntry { Item = tail, Count = 3 });
            page!.Kind = ItemKind.Recipe;
            page.TaughtRecipe = recipe;
            return recipe;
        }

        private string Parsed()
        {
            Tooltip.Description.ForceMeshUpdate();
            return Tooltip.Description.GetParsedText();
        }

        private void Show(in ShownItem item)
        {
            _stage.Parts.ItemTooltip.Show(_slot, _slot, item);
        }

        private void AssertBody(params string[] lines)
        {
            Assert.That(Parsed(), Is.EqualTo(string.Join("\n", lines)));
        }

        private string Drawn(TMPro.TMP_Text text)
        {
            return default(DrawnText).Of(text);
        }

        /// <summary>Some drawn characters of the body are in a color.</summary>
        private void AssertColor(int start, int length, Color color, string what)
        {
            Parsed();
            var characters = Tooltip.Description.textInfo.characterInfo;
            for (int i = start; i < start + length; i++)
            {
                Assert.That(characters[i].color, Is.EqualTo((Color32)color), $"{what}: '{characters[i].character}' at {i}");
            }
        }

        /// <summary>A Buy good's lines for every view, counted.</summary>
        private sealed class CountedLines : IItemTipLines
        {
            private readonly ShopTips _tips;
            private readonly ContentId _item;

            public CountedLines(ShopTips tips, ContentId item)
            {
                _tips = tips;
                _item = item;
            }

            public int Writes { get; private set; }

            public int View { get; private set; } = -1;

            public void Write(int view, StringBuilder text)
            {
                Writes++;
                View = view;
                _tips.Good(text, _item, 300, 1);
            }
        }
    }
}
