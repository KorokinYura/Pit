using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Forge;
using Pit.UI.Village;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Forge
{
    /// <summary>
    /// What the player does on the shipped forge window's Craft tab (decisions 40 and 41) and what it sends. The
    /// simulation's recipes are the test content's: treated_leather (5 leather) and long_sword (1 long sword blade, 3 iron
    /// ore, 2 coal, 10 crystals). A frame here syncs the rejections before the windows, as the presentation loop does.
    /// </summary>
    public sealed class ForgeControllerTests
    {
        private const int LongList = 30;
        private readonly List<Object> _copies = new List<Object>();
        private InventoryStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        private RecordingCraftSender Sent => _stage.Panel.CraftOrders;

        private UiConfig Config => _stage.Panel.Ui.Config;

        private WindowStack Windows => _stage.Panel.Windows;

        private ContentId LongSword => new ContentId("long_sword");

        private ContentId TreatedLeather => new ContentId("treated_leather");

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
            try
            {
                _stage.Tick();
            }
            catch
            {
                _stage.Dispose();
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
        public void OpensOnCraft_FirstRecipe_CountOne_AllCategory_SearchesEmpty_Centered()
        {
            FillForSwords(3);
            var view = Open();

            AssertFresh(view);
            Assert.That(view.Frame.Rect.anchoredPosition.x, Is.Zero, "in the middle across, as the shop");

            Choose(view, LongSword);
            _stage.Click(view.Up);
            Filter(view, ItemCategory.Weapons);
            view.Search.Field.text = "sword";
            Frame();
            view.Frame.Rect.anchoredPosition = new Vector2(40f, 0f);
            Windows.TryCloseFocused();

            var again = Open();

            Assert.That(again, Is.SameAs(view), "the pooled view");
            AssertFresh(again);
        }

        [Test]
        public void Craft_EmptyCategoryOrSearch_SaysSo_DetailsBlank()
        {
            var view = Open();

            Filter(view, ItemCategory.Jewelry);
            AssertEmpty(view, "Nothing in this category.");

            Filter(view, ItemCategory.All);
            view.Search.Field.text = "nothing like this";
            Frame();
            AssertEmpty(view, "Nothing found.");

            view.Search.Field.text = "";
            Frame();
            Assert.That(ShownRecipes(view), Is.Not.Empty);
            Assert.That(view.Empty.gameObject.activeSelf, Is.False);
            Assert.That(view.Details.activeSelf, Is.True, "a recipe chosen again");
        }

        [Test]
        public void FilterHidesChosen_FirstShownChosen_ListBackAtTop()
        {
            Restage(LongList);
            var view = Open();
            view.ListScroll.content.anchoredPosition = new Vector2(0f, 6 * view.Pitch);
            Frame();
            var row = ShownRows(view).First(shown => shown.Recipe == Id(new ManyRecipes().KeyOf(8)));
            _stage.Click(row.Button);
            Frame();
            Assert.That(view.Chosen, Is.EqualTo(Id(new ManyRecipes().KeyOf(8))), "precondition: treated leather, far down");

            Filter(view, ItemCategory.Consumables);

            Assert.That(view.ListScroll.content.anchoredPosition.y, Is.Zero, "the list from its top");
            Assert.That(view.Chosen, Is.EqualTo(ShownRows(view)[0].Recipe), "the first shown");
            Assert.That(view.Chosen, Is.EqualTo(Id(new ManyRecipes().KeyOf(1))));

            Filter(view, ItemCategory.All);
            Assert.That(view.Chosen, Is.EqualTo(Id(new ManyRecipes().KeyOf(1))), "still shown: kept");
            view.Search.Field.text = "treated";
            Frame();
            Assert.That(view.Chosen, Is.EqualTo(TreatedLeather), "a search that hides it: the first shown");
        }

        [Test]
        public void CanMake_EqualsMaxBeforeCap()
        {
            FillForSwords(2);
            Sim.Put(_stage.Stash, 4, "coal", 5);
            var view = Open();
            Choose(view, LongSword);

            Assert.That(view.CanMake.text, Is.EqualTo("Can make: 2"));
            Assert.That(view.CanMake.color, Is.EqualTo(Config.SuccessColor));
            _stage.Click(view.Max);
            Frame();
            Assert.That(view.Count.Value, Is.EqualTo(2));

            Choose(view, TreatedLeather);
            Assert.That(view.CanMake.text, Is.EqualTo("Can make: 0"));
            Assert.That(view.CanMake.color, Is.EqualTo(Config.WarningColor));
        }

        [Test]
        public void Rows_InCatalogOrder_CantMakeOnceDimmed()
        {
            Sim.Put(_stage.Stash, 0, "leather", 5);
            var view = Open();

            var rows = ShownRows(view);
            Assert.That(rows.Select(row => row.Recipe), Is.EqualTo(Listed()), "the catalog's order");
            Assert.That(rows.Select(row => row.Name.text), Is.EqualTo(Listed().Select(id => _stage.Panel.Assets.ItemName(id))), "by the result's name");
            var leather = rows.Single(row => row.Recipe == TreatedLeather);
            var sword = rows.Single(row => row.Recipe == LongSword);
            Assert.That(leather.Name.color, Is.Not.EqualTo(Config.DisabledTextColor), "the stash makes it");
            Assert.That(sword.Name.color, Is.EqualTo(Config.DisabledTextColor), "dimmed");
            Assert.That(sword.Icon.sprite, Is.SameAs(_stage.Panel.Assets.ItemIcon(LongSword)));
            Assert.That(sword.Icon.material, Is.SameAs(Config.DimmedIconMaterial), "its icon greyed, as a dimmed slot's");
            Assert.That(sword.Icon.color, Is.EqualTo(new DimmedLook(Config).Darkening), "and darkened as a dimmed slot's overlay darkens it");
            Assert.That(leather.Icon.material, Is.Not.SameAs(Config.DimmedIconMaterial));
            Assert.That(leather.Icon.color, Is.EqualTo(Color.white), "the plain tint");

            Sim.Put(_stage.Stash, 0, "leather", 4);
            Tick();
            Assert.That(leather.Name.color, Is.EqualTo(Config.DisabledTextColor), "dimmed once the stash can't make it");
        }

        [Test]
        public void FilterAndSearch_ByResult_OtherTabAbsent()
        {
            var view = Open();

            Assert.That(view.Categories, Has.No.Member(ItemCategory.Other));
            Assert.That(view.Categories, Is.EqualTo(_stage.Panel.ItemCategories.Row.Where(category => category != ItemCategory.Other)));
            Assert.That(view.Filters, Has.Length.EqualTo(view.Categories.Count));
            Filter(view, ItemCategory.Weapons);
            Assert.That(ShownRecipes(view), Is.EqualTo(new[] { LongSword }));
            Filter(view, ItemCategory.Materials);
            Assert.That(ShownRecipes(view), Is.EqualTo(new[] { TreatedLeather }));
            Assert.That(view.Filters[view.Categories.ToList().IndexOf(ItemCategory.Materials)].IsChosen, Is.True);

            Filter(view, ItemCategory.All);
            view.Search.Field.text = "LEATHER";
            Frame();
            Assert.That(ShownRecipes(view), Is.EqualTo(new[] { TreatedLeather }), "the result's name, case ignored");
            Filter(view, ItemCategory.Weapons);
            Assert.That(view.Search.Text, Is.EqualTo("LEATHER"), "a filter keeps the search");
            AssertEmpty(view, "Nothing found.");
        }

        [Test]
        public void Count_UpDownMaxResetTyped_ClampedOneToCraftCountMax_EmptyZeroOrUnparsableIsOne_EnterEndsEditOnly()
        {
            FillForSwords(5);
            var view = Open();
            Choose(view, LongSword);
            var field = view.Count.Field;
            Assert.That(field.contentType, Is.EqualTo(TMP_InputField.ContentType.IntegerNumber));
            Assert.That(field.characterLimit, Is.EqualTo(Config.CraftCountMax.ToString().Length));
            Assert.That(field.navigation.mode, Is.EqualTo(UnityEngine.UI.Navigation.Mode.None));

            _stage.Click(view.Up);
            _stage.Click(view.Up);
            Assert.That((view.Count.Value, field.text), Is.EqualTo((3, "3")));
            _stage.Click(view.Down);
            Assert.That(view.Count.Value, Is.EqualTo(2));
            _stage.Click(view.Reset);
            Assert.That(view.Count.Value, Is.EqualTo(1));
            _stage.Click(view.Down);
            Assert.That(view.Count.Value, Is.EqualTo(1), "never below 1");
            _stage.Click(view.Max);
            Assert.That(view.Count.Value, Is.EqualTo(5));

            foreach (var (typed, count) in new[] { ("4", 4), ("", 1), ("0", 1), ("-", 1), ("-3", 1), ("12000", Config.CraftCountMax) })
            {
                field.text = typed;
                field.onEndEdit.Invoke(typed);
                Frame();
                Assert.That((view.Count.Value, field.text), Is.EqualTo((count, count.ToString())), $"'{typed}'");
            }

            _stage.Click(view.Up);
            Assert.That(view.Count.Value, Is.EqualTo(Config.CraftCountMax), "never above the cap");
            Assert.That(Sent.Crafts, Is.Empty, "the end of an edit (Enter) sends nothing");
        }

        [Test]
        public void Max_IsMinOfMakeableAndCap_OneWhenNone()
        {
            // Over a thousand runs of treated leather: more than the cap.
            for (int slot = 0; slot < 7; slot++)
            {
                Sim.Put(_stage.Stash, slot, "leather", 999);
            }

            var view = Open();
            Choose(view, TreatedLeather);
            Assert.That(view.CanMake.text, Is.EqualTo("Can make: 1,398"));
            _stage.Click(view.Max);
            Assert.That(view.Count.Value, Is.EqualTo(Config.CraftCountMax), "the cap");

            Choose(view, LongSword);
            _stage.Click(view.Max);
            Assert.That(view.Count.Value, Is.EqualTo(1), "none: 1");
        }

        /// <summary>
        /// A thousand runs empty the leather's slot and so fit, 999 leave 5 leather there: their result has only the 600 free
        /// places of its own stack.
        /// </summary>
        [Test]
        public void Max_CapItselfDoesNotFit_TheMostBelowItThatDoes()
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "leather").MaxStack = 5000;
            Restage(content);
            Sim.Put(_stage.Stash, 0, "leather", 5000);
            Sim.Put(_stage.Stash, 1, "treated_leather", 399);
            Sim.SetSingleton(new SharedStash { Capacity = 2 });
            var view = Open();
            Choose(view, TreatedLeather);
            Assert.That(Config.CraftCountMax, Is.EqualTo(999), "precondition");
            Assert.That(view.CanMake.text, Is.EqualTo("Can make: 1,000"), "above the cap");

            _stage.Click(view.Max);

            Assert.That(view.Count.Value, Is.EqualTo(600));
            Assert.That(view.Make.interactable, Is.True);
        }

        [Test]
        public void Ingredients_NeedForTheCount_HaveFromStashCounts_ShortInWarningColor()
        {
            Sim.Put(_stage.Stash, 0, "long_sword_blade", 2);
            Sim.Put(_stage.Stash, 1, "iron_ore", 7);
            Sim.Put(_stage.Stash, 2, "coal", 3, isLocked: true);
            Sim.Put(_stage.Stash, 3, "crystal", 25);
            // An instanced stack is no plain stack: neither the window nor a craft counts it.
            Sim.Put(_stage.Stash, 4, "coal", 9, instance: _stage.CreateInstance(1));
            var view = Open();
            Choose(view, LongSword);
            _stage.Click(view.Up);
            Frame();

            var boxes = view.Boxes;
            Assert.That(boxes, Has.Length.EqualTo(RecipeBlob.MaxIngredients));
            Assert.That(boxes.Take(4).Select(box => box.Name.text), Is.EqualTo(new[] { "Long sword blade", "Iron ore", "Coal", "Crystal" }));
            Assert.That(boxes.Take(4).Select(box => box.Amounts.text), Is.EqualTo(new[] { "x2 (2)", "x6 (7)", "x4 (3)", "x20 (25)" }));
            Assert.That(boxes.Take(4).Select(box => box.Amounts.color), Is.EqualTo(new[] { Config.SuccessColor, Config.SuccessColor, Config.WarningColor, Config.SuccessColor }));
            Assert.That(boxes.Take(4).Select(box => box.Slot.Item.Id), Is.EqualTo(new[] { "long_sword_blade", "iron_ore", "coal", "crystal" }.Select(Id)));
            foreach (var box in boxes.Skip(4))
            {
                Assert.That((box.Slot.Item.IsNone, box.Name.text, box.Amounts.text), Is.EqualTo((true, "", "")), "an unused box");
            }

            Sim.Put(_stage.Stash, 5, "coal", 1);
            Tick();
            Assert.That((boxes[2].Amounts.text, boxes[2].Amounts.color), Is.EqualTo(("x4 (4)", Config.SuccessColor)), "the stash's new count");
        }

        /// <summary>Review Focus 5: the window's count is what the simulation takes, over plain, locked and enhanced stacks.</summary>
        [Test]
        public void Makeable_EqualsWhatTheSimulationTakes()
        {
            Sim.Put(_stage.Stash, 0, "long_sword_blade", 2);
            Sim.Put(_stage.Stash, 1, "long_sword_blade", 1, isLocked: true);
            Sim.Put(_stage.Stash, 2, "iron_ore", 7);
            Sim.Put(_stage.Stash, 3, "iron_ore", 5, instance: _stage.CreateInstance(2));
            Sim.Put(_stage.Stash, 4, "coal", 10);
            Sim.Put(_stage.Stash, 5, "crystal", 50, isLocked: true);
            var view = Open();
            Choose(view, LongSword);
            _stage.Click(view.Max);
            int max = view.Count.Value;
            Assert.That(max, Is.EqualTo(2), "the iron ore's plain stacks allow two");
            Assert.That(max, Is.LessThan(Config.CraftCountMax), "the stash's runs, not the cap");
            Assert.That(view.CanMake.text, Is.EqualTo($"Can make: {max}"));

            Sim.Queue(new CraftItemRequest { RecipeId = LongSword, Times = max + 1 });
            Tick();
            Assert.That(_stage.Rejections.Reasons, Is.EqualTo(new[] { CraftRefusals.NotEnough }), "one more is refused");
            Assert.That(Count("long_sword"), Is.Zero);

            _stage.Click(view.Make);
            Assert.That(Sent.Crafts, Is.EqualTo(new[] { (LongSword, max) }));
            Deliver();
            Tick();
            Assert.That(Count("long_sword"), Is.EqualTo(max), "Max goes through");
            Assert.That(_stage.Rejections.Reasons, Is.Empty);
        }

        [Test]
        public void Make_OffAtShort_TooltipNamesFirstShortItem()
        {
            Sim.Put(_stage.Stash, 0, "iron_ore", 1);
            var view = Open();
            Choose(view, LongSword);

            Assert.That(view.Make.interactable, Is.False);
            _stage.Panel.Hover(view.Make);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo("Not enough Long sword blade."));
            _stage.Panel.Leave(view.Make);
            _stage.Click(view.Make);
            Assert.That(Sent.Crafts, Is.Empty);

            Sim.Put(_stage.Stash, 1, "long_sword_blade", 1);
            Tick();
            _stage.Panel.Hover(view.Make);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo("Not enough Iron ore."), "the first short one");
            Assert.That(view.Message.text, Is.Empty, "the reason only in the tooltip");
        }

        [Test]
        public void Make_SendsRecipeAndCountOnce_HeldOneTick_SaysMadeWithCount_CountBackToOneWhenHoldLetsGo()
        {
            FillForSwords(3);
            var view = Open();
            Choose(view, LongSword);
            _stage.Click(view.Up);
            Frame();
            Assert.That(view.Make.interactable, Is.True, "precondition");

            _stage.Click(view.Make);
            Assert.That(Sent.Crafts, Is.EqualTo(new[] { (LongSword, 2) }));
            Assert.That(view.Make.interactable, Is.False, "held");
            _stage.Click(view.Make);
            Frame();
            Assert.That(view.Make.interactable, Is.False, "held until a tick has run");
            Assert.That(view.Count.Value, Is.EqualTo(2), "the count stays while held");

            Deliver();
            Tick();
            Assert.That(Count("long_sword"), Is.EqualTo(2));
            Assert.That(view.Message.text, Is.EqualTo("Made: 2 x Long sword."));
            Assert.That(view.Message.color, Is.EqualTo(Config.SuccessColor));
            Assert.That(view.Count.Value, Is.EqualTo(1), "back to 1");
            Assert.That(view.Make.interactable, Is.True, "one run left");
            Assert.That(Sent.Crafts, Is.Empty, "sent once");

            WaitOutMessage(view);
        }

        [Test]
        public void CraftedEvents_NotReadWhileClosed()
        {
            FillForSwords(2);
            var view = Open();
            var window = (ForgeController)Windows.Open(WindowId.Forge);
            uint version = window.Reader.Snapshot.Version;
            Windows.TryCloseFocused();
            Assert.That(Windows.IsOpen(WindowId.Forge), Is.False, "precondition");

            Sim.Queue(new CraftItemRequest { RecipeId = LongSword, Times = 1 });
            Tick();
            Assert.That(Count("long_sword"), Is.EqualTo(1), "made while closed");
            Assert.That(window.Reader.Snapshot.Version, Is.EqualTo(version), "the closed window read nothing");

            var again = Open();
            Assert.That(again.Message.text, Is.Empty, "an opening's line is empty, though the tick's made item is still there");
            Tick();
            Assert.That(again.Message.text, Is.Empty);
        }

        /// <summary>A craft that went through in the first tick of a frame that ran two leaves neither its event nor a reason.</summary>
        [Test]
        public void Make_SucceededInMultiTickFrame_NoRefusalLine()
        {
            FillForSwords(1);
            var view = Open();
            Choose(view, LongSword);
            _stage.Click(view.Make);
            Deliver();

            Sim.Tick();
            Tick();

            Assert.That(Count("long_sword"), Is.EqualTo(1));
            Assert.That(view.Message.text, Is.Empty, "no refusal, and the made line lost with its tick");
            Assert.That(view.Count.Value, Is.EqualTo(1));
        }

        /// <summary>Review Focus 2.</summary>
        [Test]
        public void Make_TwoFramesBeforeTick_SendsOnce()
        {
            FillForSwords(3);
            var view = Open();
            Choose(view, LongSword);

            _stage.Click(view.Make);
            Frame();
            _stage.Click(view.Make);
            Frame();

            Assert.That(Sent.Crafts, Has.Count.EqualTo(1));
        }

        /// <summary>Review Focus 1: the stash lost an ingredient between the click and the tick.</summary>
        [Test]
        public void Make_IngredientsGoneMeanwhile_RefusedNothingTaken()
        {
            FillForSwords(1);
            var view = Open();
            Choose(view, LongSword);
            _stage.Click(view.Make);
            Sim.Put(_stage.Stash, 2, "coal", 1);

            Deliver();
            Tick();

            Assert.That(view.Message.text, Is.EqualTo(CraftRefusals.NotEnough));
            Assert.That(view.Message.color, Is.EqualTo(Config.WarningColor));
            Assert.That(Count("long_sword"), Is.Zero);
            Assert.That(new[] { "long_sword_blade", "iron_ore", "coal", "crystal" }.Select(Count), Is.EqualTo(new[] { 1, 3, 1, 10 }), "nothing taken");
            Assert.That(view.Count.Value, Is.EqualTo(1));
        }

        [Test]
        public void StashHasRoomForThree_CanMakeAndMaxAreThree_MakeOffAtFour()
        {
            FillForSwords(10);
            // So no run empties a stack.
            Sim.Put(_stage.Stash, 0, "long_sword_blade", 11);
            Sim.SetSingleton(new SharedStash { Capacity = 7 });
            var view = Open();
            Choose(view, LongSword);

            Assert.That(view.CanMake.text, Is.EqualTo("Can make: 3"));
            _stage.Click(view.Max);
            Assert.That(view.Count.Value, Is.EqualTo(3));
            Assert.That(view.Make.interactable, Is.True);

            _stage.Click(view.Up);
            Assert.That(view.Make.interactable, Is.False, "four don't fit");
            _stage.Panel.Hover(view.Make);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo("The stash is full."));
            _stage.Panel.Leave(view.Make);
            _stage.Click(view.Make);
            Assert.That(Sent.Crafts, Is.Empty);

            _stage.Click(view.Max);
            _stage.Click(view.Make);
            Deliver();
            Tick();
            Assert.That(Count("long_sword"), Is.EqualTo(3), "Max goes through");
            Assert.That(view.CanMake.text, Is.EqualTo("Can make: 0"), "full now");
            Assert.That(view.CanMake.color, Is.EqualTo(Config.WarningColor));
        }

        /// <summary>One run leaves leather in the only slot, two empty it.</summary>
        [Test]
        public void OneRunDoesNotFit_TwoDo_MakeAsksAboutTheCount()
        {
            Sim.Put(_stage.Stash, 0, "leather", 10);
            Sim.SetSingleton(new SharedStash { Capacity = 1 });
            var view = Open();
            Choose(view, TreatedLeather);

            Assert.That(view.CanMake.text, Is.EqualTo("Can make: 2"));
            Assert.That(ShownRows(view).Single(row => row.Recipe == TreatedLeather).Name.color, Is.Not.EqualTo(Config.DisabledTextColor), "it can be made");
            Assert.That(view.Count.Value, Is.EqualTo(1));
            Assert.That(view.Make.interactable, Is.False);
            _stage.Panel.Hover(view.Make);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo("The stash is full."));
            _stage.Panel.Leave(view.Make);

            _stage.Click(view.Max);
            Assert.That(view.Count.Value, Is.EqualTo(2));
            Assert.That(view.Make.interactable, Is.True);
        }

        [Test]
        public void ShortAndNoRoom_TooltipNamesTheIngredient()
        {
            FillForSwords(2);
            Sim.SetSingleton(new SharedStash { Capacity = 4 });
            Sim.Put(_stage.Stash, 2, "coal", 1);
            var view = Open();
            Choose(view, LongSword);

            _stage.Panel.Hover(view.Make);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo("Not enough Coal."));
        }

        /// <summary>The stash filled up between the click and the tick.</summary>
        [Test]
        public void Make_RoomGoneMeanwhile_RefusedReasonShown()
        {
            FillForSwords(2);
            Sim.SetSingleton(new SharedStash { Capacity = 5 });
            var view = Open();
            Choose(view, LongSword);

            _stage.Click(view.Make);
            Assert.That(Sent.Crafts, Has.Count.EqualTo(1), "precondition");
            Sim.Put(_stage.Stash, 4, "leather_cap", 1);
            Deliver();
            Tick();

            Assert.That(view.Message.text, Is.EqualTo("The stash is full."));
            Assert.That(view.Message.color, Is.EqualTo(Config.WarningColor));
            Assert.That(Count("long_sword"), Is.Zero);
        }

        /// <summary>Every word of CraftRefusals that a craft is refused with is the window's own, so a new one can't be missed; another command's isn't.</summary>
        [Test]
        public void Refusal_EveryCraftRefusal_ShownAsOwn_OthersNot()
        {
            var words = typeof(CraftRefusals).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string))
                .Select(field => (string)field.GetRawConstantValue())
                .Except(new[] { CraftRefusals.TeachesNothing, CraftRefusals.AlreadyKnown })
                .ToList();
            Assert.That(words, Has.Count.EqualTo(5), "precondition: the words are found");
            FillForSwords(9);
            var view = Open();
            Choose(view, LongSword);
            foreach (var word in words)
            {
                _stage.Click(view.Make);
                Sent.Clear();
                _stage.Rejections.Say(word);
                Tick();
                Assert.That(view.Message.text, Is.EqualTo(word), word);
                WaitOutMessage(view);
            }

            foreach (var word in new[] { ItemRefusals.DeadCharacter, CraftRefusals.AlreadyKnown })
            {
                _stage.Click(view.Make);
                Sent.Clear();
                _stage.Rejections.Say(word);
                Tick();
                Assert.That(_stage.Rejections.Reasons, Has.Member(word), "precondition: another order's reason this tick");
                Assert.That(view.Message.text, Is.Empty, "not the forge's");
            }
        }

        [Test]
        public void CountFieldFocused_GameKeysOff()
        {
            using var input = new EditModeInput();
            var controls = _stage.Panel.Controls;
            controls.Start();
            var view = Open();
            input.Press(Key.G);
            Assert.That(controls.IsPressed(controls.Actions!.Ui.OpenGroups), Is.True, "precondition");
            input.Release();

            input.Focus(view.Count.Field);
            Assert.That(view.Count.Field.isFocused, Is.True, "precondition: typing");
            input.Press(Key.G);
            Assert.That(controls.IsPressed(controls.Actions.Ui.OpenGroups), Is.False);
            input.Release();
        }

        [Test]
        public void RowClick_Chooses_ResultAndIngredient_TooltipAndCard_NoPadlock()
        {
            var view = Open();
            Choose(view, TreatedLeather);
            Assert.That(view.Chosen, Is.EqualTo(TreatedLeather));
            Assert.That(view.ResultName.text, Is.EqualTo("Treated leather  x1"));
            Assert.That(ShownRows(view).Single(row => row.Recipe == TreatedLeather).Button.IsChosen, Is.True);

            _stage.Hover(view.Result);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo("Treated leather"));
            _stage.Click(view.Result);
            _stage.Refresh();
            var card = _stage.Parts.Card;
            Assert.That(card.IsOpen, Is.True);
            Assert.That(card.Lock.gameObject.activeSelf, Is.False, "no padlock");
            _stage.Click(view.Result);
            Assert.That(card.IsOpen, Is.False, "a second click closes it");

            _stage.Hover(view.Boxes[0].Slot);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo("Leather"));
            _stage.Click(view.Boxes[0].Slot);
            _stage.Refresh();
            Assert.That(card.IsOpen, Is.True);
            Assert.That(card.Lock.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void LeavingHubView_Closes()
        {
            var view = Open();
            var window = (ForgeController)Windows.Open(WindowId.Forge);
            Assert.That(window.Kind, Is.EqualTo(WindowKind.Global));
            Assert.That(window.Character, Is.EqualTo(Entity.Null));

            var group = Sim.CreateGroup(Sim.Hire("Mira", "warrior"));
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            Tick();
            Frame();

            Assert.That(_stage.Panel.Watched.IsHub, Is.False, "precondition: a location watched");
            Assert.That(Windows.IsOpen(WindowId.Forge), Is.False);
            Assert.That(view.gameObject.activeSelf, Is.False);
        }

        /// <summary>Review Focus 3: a steady frame makes no row again, writes no box again and allocates nothing.</summary>
        [Test]
        public void Unchanged_NoRebuild_NoAllocation([Values(1000, 4)] int capacity)
        {
            FillForSwords(3);
            Sim.SetSingleton(new SharedStash { Capacity = capacity });
            var view = Open();
            Choose(view, LongSword);
            Tick();
            Tick();
            var window = Windows.Open(WindowId.Forge);
            float now = 1000f;
            window.Refresh(now += 0.05f);
            window.Refresh(now += 0.05f);
            Assert.That(view.Make.interactable, Is.EqualTo(capacity > 4), "precondition: a full stash turns Make off");

            Assert.That(() =>
            {
                for (int i = 0; i < 30; i++)
                {
                    window.Refresh(now += 0.05f);
                }
            }, Is.Not.AllocatingGCMemory(), "steady");

            view.Rows[0].Forget();
            view.Boxes[0].Forget();
            window.Refresh(now += 0.05f);
            Assert.That(view.Rows[0].Name.text, Is.Empty, "no row made again");
            Assert.That(view.Boxes[0].Amounts.text, Is.Empty, "no box written again");

            Sim.Put(_stage.Stash, 4, "coal", 1);
            Tick();
            Assert.That(view.Rows[0].Name.text, Is.Not.Empty, "a stash change makes them again");
            Assert.That(view.Boxes[0].Amounts.text, Is.Not.Empty);
        }

        private ForgeView Open()
        {
            Frame();
            new BuildingWindows(Windows, _stage.Panel.Assets).Open(BuildingKind.Forge);
            Frame();
            return View();
        }

        /// <summary>The catalog's recipes that the simulation has, in the catalog's order.</summary>
        private List<ContentId> Listed()
        {
            var content = Sim.GetSingleton<ContentDatabase>().Blob;
            return _stage.Panel.Assets.RecipeIds.Where(id => content.Value.FindRecipe(id) >= 0).ToList();
        }

        private void AssertFresh(ForgeView view)
        {
            Assert.That(view.Tab, Is.EqualTo(ForgeTab.Craft));
            Assert.That(view.Chosen, Is.EqualTo(Listed()[0]), "the first recipe");
            Assert.That((view.Count.Value, view.Count.Field.text), Is.EqualTo((1, "1")));
            Assert.That(view.Filters[0].IsChosen, Is.True, "All");
            Assert.That(view.Search.Text, Is.Empty);
            Assert.That(view.Message.text, Is.Empty);
            Assert.That(view.ListScroll.content.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(ShownRecipes(view), Is.EqualTo(Listed()));
            Assert.That(view.CraftPage.activeSelf, Is.True);
            Assert.That(view.DismantlePage.activeSelf, Is.False);
        }

        private void WaitOutMessage(ForgeView view)
        {
            for (int i = 0; i <= Config.RejectionSeconds + 1f; i++)
            {
                Frame();
            }

            Assert.That(view.Message.text, Is.Empty, "the line went");
        }

        private void AssertEmpty(ForgeView view, string text)
        {
            Assert.That(ShownRows(view), Is.Empty, text);
            Assert.That(view.Empty.gameObject.activeSelf, Is.True, text);
            Assert.That(view.Empty.text, Is.EqualTo(text));
            Assert.That(view.Details.activeSelf, Is.False, $"{text}: the details, the count row and Make hidden");
            Assert.That(view.Chosen.IsNone, Is.True);
        }

        /// <summary>The stash holds what a number of long swords take, in slots 0 to 3.</summary>
        private void FillForSwords(int swords)
        {
            Sim.Put(_stage.Stash, 0, "long_sword_blade", swords);
            Sim.Put(_stage.Stash, 1, "iron_ore", 3 * swords);
            Sim.Put(_stage.Stash, 2, "coal", 2 * swords);
            Sim.Put(_stage.Stash, 3, "crystal", 10 * swords);
        }

        private int Count(string item)
        {
            var slots = Sim.EntityManager.GetBuffer<InventorySlot>(Sim.Stash, true);
            int count = 0;
            foreach (var slot in slots)
            {
                if (slot.ItemId == Id(item) && slot.Instance == Entity.Null)
                {
                    count += slot.Count;
                }
            }

            return count;
        }

        private void Restage(int recipes)
        {
            var (catalog, content) = new ManyRecipes().Create(recipes, _copies);
            Restage(content, catalog);
        }

        private void Restage(ContentDefinitions content, ContentCatalog? catalog = null)
        {
            _stage.Dispose();
            _stage = null!;
            _stage = new InventoryStage(hasEnhancement: true, catalog: catalog, content: content);
            _stage.Tick();
        }

        private void Filter(ForgeView view, ItemCategory category)
        {
            _stage.Click(view.Filters[view.Categories.ToList().IndexOf(category)]);
            Frame();
        }

        private void Choose(ForgeView view, ContentId recipe)
        {
            _stage.Click(ShownRows(view).Single(row => row.Recipe == recipe).Button);
            Frame();
        }

        /// <summary>What was sent, queued for the next tick as the real sender does.</summary>
        private void Deliver()
        {
            foreach (var (recipe, times) in Sent.Crafts)
            {
                Sim.Queue(new CraftItemRequest { RecipeId = recipe, Times = times });
            }

            Sent.Clear();
        }

        /// <summary>A frame as the game's: the tick clock and the rejections first, then the UI's.</summary>
        private void Frame()
        {
            _stage.Panel.Clock.Observe(0f);
            _stage.Rejections.Sync();
            _stage.Refresh();
        }

        private void Tick()
        {
            Sim.Tick();
            Frame();
        }

        private ForgeView View()
        {
            return _stage.Panel.Ui.Canvas.GetComponentsInChildren<ForgeView>().Single();
        }

        private RecipeRowView[] ShownRows(ForgeView view)
        {
            return view.Rows.Where(row => row.gameObject.activeSelf).ToArray();
        }

        private ContentId[] ShownRecipes(ForgeView view)
        {
            return ShownRows(view).Select(row => row.Recipe).ToArray();
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
