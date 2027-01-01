using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.DevTools;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.Enhancing;
using Pit.UI.Forge;
using Pit.UI.GroupPanel;
using Pit.UI.Groups;
using Pit.UI.Inventory;
using Pit.UI.Menu;
using Pit.UI.NewGame;
using Pit.UI.Npc;
using Pit.UI.Quests;
using Pit.UI.Settings;
using Pit.UI.Shop;
using Pit.UI.Skills;
using Pit.UI.Stash;
using Pit.UI.Stats;
using Pit.UI.Tavern;
using Pit.UI.TopBar;
using Pit.UI.Wiki;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.Tests.UI
{
    /// <summary>The shipped UI prefabs: what a broken reference would only show in play.</summary>
    public sealed class UiPrefabTests
    {
        /// <summary>The columns a corner bracket takes in window.png, from the window's side.</summary>
        private const float CornerWidth = 14f;
        // A portrait's own canvas units to a world unit (CharacterPortrait).
        private const float PortraitUnits = 128f;

        [Test]
        public void Prefabs_ReferencesSet_NoMissingScripts()
        {
            foreach (var prefab in Prefabs())
            {
                foreach (var child in prefab.GetComponentsInChildren<Transform>(true))
                {
                    Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject), Is.Zero, child.name);
                }

                foreach (var component in prefab.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    var assembly = component.GetType().Assembly;
                    if (assembly != typeof(UiConfig).Assembly && assembly != typeof(DebugView).Assembly)
                    {
                        continue;
                    }

                    foreach (var field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
                    {
                        string where = $"{prefab.name}/{component.name}.{field.Name}";
                        if (typeof(Object).IsAssignableFrom(field.FieldType))
                        {
                            Assert.That((Object?)field.GetValue(component) != null, Is.True, where);
                        }
                        else if (field.GetValue(component) is Sprite[] sprites)
                        {
                            Assert.That(sprites, Is.Not.Empty, where);
                            Assert.That(sprites, Has.All.Not.Null, where);
                        }
                    }
                }
            }
        }

        /// <summary>Only a control's own graphic and the panels, which keep clicks off the world, take the pointer.</summary>
        [Test]
        public void Prefabs_DecorationTakesNoPointer()
        {
            foreach (var prefab in Prefabs())
            {
                var targets = prefab.GetComponentsInChildren<Selectable>(true).Select(control => control.targetGraphic).ToList();
                Assert.That(targets, Is.Unique);
                Assert.That(targets, Has.All.Matches<Graphic>(graphic => graphic != null && graphic.raycastTarget), prefab.name);
                var others = prefab.GetComponentsInChildren<Graphic>(true).Where(graphic => graphic.raycastTarget && !targets.Contains(graphic)).Select(graphic => graphic.name);
                Assert.That(others, Is.EquivalentTo(PanelsOf(prefab)), prefab.name);
            }
        }

        /// <summary>Another font, or a size between whole multiples of the font's own, blurs.</summary>
        [Test]
        public void Prefabs_TextsUseTheConfigFontAndSize()
        {
            var config = Config();
            int count = 0;
            foreach (var prefab in Prefabs())
            {
                foreach (var text in prefab.GetComponentsInChildren<TMP_Text>(true))
                {
                    string where = $"{prefab.name}/{text.name}";
                    Assert.That(text.font, Is.EqualTo(config.Font), where);
                    Assert.That(text.enableAutoSizing, Is.False, where);
                    Assert.That(text.fontSize, Is.GreaterThan(0f), where);
                    Assert.That(text.fontSize % config.TextSize, Is.Zero, where);
                    count++;
                }
            }

            Assert.That(count, Is.GreaterThan(0), "the prefabs have texts");
        }

        /// <summary>
        /// Every search field's hint and typed text: the capitals in the middle of the field (seven rows in fourteen, inside
        /// a frame, leave an odd row), the tails over the frame, and every glyph clear of the mask's edges, where the font's
        /// shader fades it. The one exception is the taller parentheses: their top row is a unit into the fade, since a mask a
        /// unit higher lets the caret paint over the field's outline.
        /// </summary>
        [Test]
        public void SearchFields_TextsCenteredAndWhole()
        {
            const float frame = 2f;
            const float maskFade = 2f;
            var canvas = new GameObject("Canvas", typeof(Canvas));
            try
            {
                int count = 0;
                foreach (var prefab in Prefabs())
                {
                    foreach (var shipped in prefab.GetComponentsInChildren<SearchField>(true))
                    {
                        // A copy on a canvas: PixelText settles only the texts of live objects.
                        var search = Object.Instantiate(shipped, canvas.transform);
                        var field = (RectTransform)search.transform;
                        foreach (var text in new[] { search.Hint, search.Field.textComponent })
                        {
                            string where = $"{prefab.name}/{text.name}";
                            Write(search, text, "Search");
                            var capitals = GlyphBounds(text, field);
                            float above = field.rect.yMax - capitals.yMax;
                            float below = capitals.yMin - field.rect.yMin;
                            Assert.That(above, Is.EqualTo(below).Within(1f), where);

                            Write(search, text, "Spicy jug");
                            var tails = GlyphBounds(text, field);
                            Assert.That(tails.yMin - field.rect.yMin, Is.GreaterThanOrEqualTo(frame), where);
                            var mask = VisibleArea(search.GetComponentInChildren<RectMask2D>(), field);
                            Assert.That(tails.yMin - mask.yMin, Is.GreaterThanOrEqualTo(maskFade), where);
                            Assert.That(mask.yMax - tails.yMax, Is.GreaterThanOrEqualTo(maskFade), where);
                        }

                        count++;
                    }
                }

                Assert.That(count, Is.GreaterThan(0), "the prefabs have search fields");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        /// <summary>The count under the grid clears the frame's corner bracket and starts where the grid's own text does.</summary>
        [Test]
        public void StashWindow_CountClearsTheCorner()
        {
            var canvas = new GameObject("Canvas", typeof(Canvas));
            try
            {
                var window = Object.Instantiate(Config().WindowPrefabs.Single(shipped => shipped.Id == WindowId.Stash).Prefab, canvas.transform);
                var root = (RectTransform)window.transform;
                var view = window.GetComponent<StashView>();
                view.Count.text = "0/1000";
                view.Empty.text = "0/1000";

                var count = GlyphBounds(view.Count, root);

                Assert.That(count.xMin - root.rect.xMin, Is.GreaterThanOrEqualTo(CornerWidth));
                Assert.That(count.xMin, Is.EqualTo(GlyphBounds(view.Empty, root).xMin), "in line with the grid's text");
                view.Count.text = "1000 of 1000";
                Assert.That(view.Count.preferredWidth, Is.LessThanOrEqualTo(view.Count.rectTransform.rect.width), "the longest count is whole");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        /// <summary>The window's line keeps as far from the right corner's bracket as the count from the left one's, and is whole beside the longest count.</summary>
        [Test]
        public void StashWindow_MessageClearsTheCorner()
        {
            var canvas = new GameObject("Canvas", typeof(Canvas));
            try
            {
                var window = Object.Instantiate(Config().WindowPrefabs.Single(shipped => shipped.Id == WindowId.Stash).Prefab, canvas.transform);
                var root = (RectTransform)window.transform;
                var view = window.GetComponent<StashView>();
                view.Count.text = "1000 of 1000";
                view.Message.text = VillageLines.SelectFirst;

                var count = GlyphBounds(view.Count, root);
                var message = GlyphBounds(view.Message, root);

                Assert.That(root.rect.xMax - message.xMax, Is.GreaterThanOrEqualTo(CornerWidth));
                Assert.That(message.xMin, Is.GreaterThan(count.xMax), "the two don't meet");
                Assert.That(view.Message.preferredWidth, Is.LessThanOrEqualTo(view.Message.rectTransform.rect.width), "the message is whole");
                var place = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["stash"]!;
                var rect = view.Message.rectTransform;
                Assert.That((float)place["grid"]!["w"]! - rect.anchoredPosition.x - rect.rect.width, Is.EqualTo((float)place["message"]!["right"]!), "the manifest's stash.message.right");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        /// <summary>
        /// Only the bodies and the names of the item card and of the tooltip, and the card's text in the wiki, read markup (the card's colors by part, a skill's
        /// unmet requirement in the warning color, an item's +N in the enhancement's color); they wrap the content's words, and
        /// a name with a "&lt;", in noparse so none is read.
        /// </summary>
        [Test]
        public void Prefabs_OnlyTheCardAndTooltipBodiesAndNamesAreRichText()
        {
            var config = Config();
            var wiki = config.WindowPrefabs.Single(window => window.Id == WindowId.Wiki).Prefab.GetComponent<WikiView>();
            var bodies = new[] { config.ItemCardPrefab.Box.Description, config.TooltipPrefab.Description, config.ItemCardPrefab.Box.Name, config.TooltipPrefab.Name, wiki.ItemPage.Card };
            foreach (var prefab in Prefabs())
            {
                foreach (var text in prefab.GetComponentsInChildren<TMP_Text>(true))
                {
                    Assert.That(text.richText, Is.EqualTo(bodies.Contains(text)), $"{prefab.name}/{text.name}");
                }
            }
        }

        /// <summary>Every slot has its +N at the bottom left, apart from its count, ringed as the count is.</summary>
        [Test]
        public void Slots_HaveALevelText()
        {
            foreach (var prefab in Prefabs())
            {
                foreach (var slot in prefab.GetComponentsInChildren<SlotView>(true))
                {
                    string where = $"{prefab.name}/{slot.name}";
                    Assert.That(slot.Level != null && slot.Level != slot.Count, Is.True, where);
                    Assert.That(slot.LevelPixels != null && slot.LevelPixels.gameObject == slot.Level!.gameObject, Is.True, where);
                    Assert.That(slot.Level!.transform.parent, Is.SameAs(slot.Count.transform.parent), where);
                    Assert.That(slot.Level.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(3f, -22f)), where);
                    Assert.That(slot.Level.rectTransform.rect.height, Is.EqualTo(12f), where);
                }
            }
        }

        [Test]
        public void Prefabs_ControlsHaveNoNavigation()
        {
            foreach (var prefab in Prefabs())
            {
                var modes = prefab.GetComponentsInChildren<Selectable>(true).Select(control => control.navigation.mode);
                Assert.That(modes, Has.All.EqualTo(UnityEngine.UI.Navigation.Mode.None), prefab.name);
            }
        }

        [Test]
        public void GroupsWindow_IsShipped()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Groups).Prefab;

            Assert.That(prefab.GetComponent<GroupsWindowView>(), Is.Not.Null);
        }

        [Test]
        public void InventoryWindow_IsShipped()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Inventory).Prefab;

            Assert.That(prefab.GetComponent<InventoryView>(), Is.Not.Null);
        }

        /// <summary>The drawing stands where the manifest says, whole on its background's floor.</summary>
        [Test]
        public void InventoryWindow_DrawingOnTheFloor()
        {
            var view = Config().WindowPrefabs.Single(window => window.Id == WindowId.Inventory).Prefab.GetComponent<InventoryView>();
            var manifest = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["inventory"]!;
            var back = Block(manifest["portraitBack"]!);
            var drawing = Place((RectTransform)view.Portrait.transform);

            Assert.That(drawing, Is.EqualTo(Block(manifest["portrait"]!)));
            Assert.That(drawing.yMax + DeepestSole(), Is.LessThanOrEqualTo(back.yMax), "the nearer foot too");
        }

        [Test]
        public void SkillsWindow_IsShipped()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Skills).Prefab;

            Assert.That(prefab.GetComponent<SkillsView>(), Is.Not.Null);
        }

        /// <summary>The tabs are the kit's tab sprites; the two grids scroll by one slot pitch, the Learn list by a row.</summary>
        [Test]
        public void SkillsWindow_TabsAndGrids()
        {
            var view = Config().WindowPrefabs.Single(window => window.Id == WindowId.Skills).Prefab.GetComponent<SkillsView>();

            Assert.That(view.Tabs, Has.Length.EqualTo(3));
            Assert.That(view.TabLabels, Has.Length.EqualTo(3));
            foreach (var tab in view.Tabs)
            {
                Assert.That((tab.Plain.name, tab.Chosen.name, tab.spriteState.highlightedSprite.name), Is.EqualTo(("tab", "tab_active", "tab_hover")), tab.name);
                Assert.That(((RectTransform)tab.transform).rect.size, Is.EqualTo(new Vector2(72f, 16f)), tab.name);
            }

            foreach (var grid in new[] { view.ActiveGrid, view.PassiveGrid })
            {
                Assert.That((grid.Pitch, grid.Columns, grid.Scroll.Step), Is.EqualTo((38f, 8, 38f)), grid.name);
                Assert.That(grid.HeaderTemplate.gameObject.activeSelf || grid.SlotTemplate.gameObject.activeSelf, Is.False, "templates are hidden");
                Assert.That(grid.HeaderTemplate.GetComponentInChildren<UnityEngine.UI.Image>(true).sprite.name, Is.EqualTo("category_line"));
            }

            Assert.That(view.LearnScroll.Step, Is.EqualTo(58f));
            Assert.That(((RectTransform)view.transform).rect.height, Is.EqualTo(401f));
        }

        [Test]
        public void StatsWindow_IsShipped()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Stats).Prefab;

            Assert.That(prefab.GetComponent<StatsView>(), Is.Not.Null);
        }

        /// <summary>
        /// The two windows' check boxes: six looks swapped by the button, and the label, which takes the pointer from the box's
        /// edge on, so nothing between the two is dead.
        /// </summary>
        [Test]
        public void CheckBoxes_LooksAndLabel_AsManifest()
        {
            var place = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["stats"]!["autoAttack"]!;
            var sprites = place["sprites"]!.Select(name => (string)name!).ToArray();
            var wikiLabel = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["wiki"]!["showAll"]!;
            var windows = new[] { WindowId.Stats, WindowId.Settings, WindowId.Wiki };
            var prefabs = Config().WindowPrefabs.Where(window => windows.Contains(window.Id)).ToArray();
            Assert.That(prefabs, Has.Length.EqualTo(windows.Length), "precondition");
            var boxes = prefabs.SelectMany(window => window.Prefab.GetComponentsInChildren<CheckBox>(true)).ToArray();
            Assert.That(boxes, Has.Length.EqualTo(4), "the stats window's two, the settings' template and the wiki's");
            foreach (var box in boxes)
            {
                Assert.That(new[] { box.Off, box.OffHover, box.OffDisabled, box.On, box.OnHover, box.OnDisabled }.Select(sprite => sprite.name), Is.EqualTo(sprites), box.name);
                Assert.That(box.transition, Is.EqualTo(Selectable.Transition.SpriteSwap), box.name);

                var label = box.GetComponentInChildren<TMP_Text>(true);
                Assert.That(label.raycastTarget, Is.True, box.name);
                // The wiki's own block has its label nearer.
                float labelX = box.name == "ShowAll" ? (float)wikiLabel["label"]!["x"]! - (float)wikiLabel["box"]!["x"]! : (float)place["label"]!["x"]!;
                Assert.That(label.rectTransform.anchoredPosition.x, Is.EqualTo(labelX), box.name);
                float boxRight = box.image.rectTransform.anchoredPosition.x + box.image.rectTransform.rect.width;
                Assert.That(label.rectTransform.anchoredPosition.x + label.raycastPadding.x, Is.EqualTo(boxRight), box.name);
            }
        }

        [Test]
        public void EnhancementWindow_IsShipped()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Enhancement).Prefab;

            Assert.That(prefab.GetComponent<EnhancementView>(), Is.Not.Null);
        }

        /// <summary>Decision 11: the sort buttons in StashSort's order, their labels whole in the game's pixel font; the search field plain.</summary>
        [Test]
        public void StashWindow_IsShipped()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Stash).Prefab;
            var view = prefab.GetComponent<StashView>();

            Assert.That(view, Is.Not.Null);
            Assert.That(view.SortLabels.Select(label => label.text), Is.EqualTo(new[] { "Kind", "Rank", "Rarity", "Name" }));
            Assert.That(view.SortButtons, Has.Length.EqualTo(4));
            Assert.That(view.SortTips, Has.Length.EqualTo(4));
            foreach (var label in view.SortLabels)
            {
                label.ForceMeshUpdate();
                Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(((RectTransform)label.transform.parent).rect.width - 4f), label.text);
            }

            Assert.That(view.Search.Field.lineType, Is.EqualTo(TMP_InputField.LineType.SingleLine));
            Assert.That(view.Search.Hint.text, Is.EqualTo("Search"));
            Assert.That(view.SlotTemplate.gameObject.activeSelf, Is.False);
            Assert.That(view.Scroll.Step, Is.EqualTo(view.Pitch));
            var place = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["stash"]!["firstPlace"]!;
            Assert.That(Config().StashFirstPlace, Is.EqualTo(new Vector2((float)place["x"]!, (float)place["y"]!)), "the manifest's stash.firstPlace");
            Assert.That((Config().StashColumns, Config().StashRows), Is.EqualTo((9, 9)));
        }

        /// <summary>
        /// Decisions 14 and 18: the tabs in ShopTab's order, the left grid and the list laid out from the manifest's shop
        /// block (UiConfig takes their columns and rows), the arrow, and the confirm button, Reset and Into in the game's pixel
        /// font; the confirm button says why it is off, Reset has no tooltip. Decision 26: the list a scroll view as the left
        /// grid's, with the manifest's bar.
        /// </summary>
        [Test]
        public void ShopWindow_IsShipped()
        {
            var config = Config();
            var prefab = config.WindowPrefabs.Single(window => window.Id == WindowId.Shop).Prefab;
            var view = prefab.GetComponent<ShopView>();
            var manifest = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["shop"]!;

            Assert.That(view, Is.Not.Null);
            Assert.That(((RectTransform)prefab.transform).rect.size, Is.EqualTo(new Vector2((float)manifest["w"]!, (float)manifest["h"]!)));
            Assert.That(view.TabLabels.Select(label => label.text), Is.EqualTo(new[] { "Buy", "Sell", "Buyback" }));
            Assert.That(view.Tabs, Has.Length.EqualTo(3));
            foreach (var label in view.TabLabels)
            {
                label.ForceMeshUpdate();
                Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(((RectTransform)label.transform.parent).rect.width - 4f), label.text);
            }

            var grid = manifest["grid"]!;
            var list = manifest["list"]!;
            Assert.That((config.ShopGridColumns, config.ShopGridRows), Is.EqualTo(((int)grid["columns"]!, (int)grid["rows"]!)));
            Assert.That((config.ShopListColumns, config.ShopListRows), Is.EqualTo(((int)list["columns"]!, (int)list["rows"]!)));
            Assert.That(view.Pitch, Is.EqualTo((float)grid["pitch"]!));
            Assert.That(view.Pitch, Is.EqualTo((float)list["pitch"]!));
            Assert.That(view.Scroll.Step, Is.EqualTo(view.Pitch));
            Assert.That(view.Scroll.viewport.rect.size, Is.EqualTo(new Vector2(config.ShopGridColumns, config.ShopGridRows) * view.Pitch));
            Assert.That(view.ListScroll.viewport.rect.size, Is.EqualTo(new Vector2(config.ShopListColumns, config.ShopListRows) * view.Pitch));
            Assert.That(view.ListScroll.content, Is.SameAs(view.ListContent));
            Assert.That(view.ListScroll.Step, Is.EqualTo(view.Pitch));
            Assert.That((view.ListScroll.vertical, view.ListScroll.horizontal), Is.EqualTo((true, false)));
            Assert.That(view.ListScroll.verticalScrollbarVisibility, Is.EqualTo(ScrollRect.ScrollbarVisibility.Permanent), "the thumb fills the track when nothing scrolls");
            Assert.That((view.ListScroll.movementType, view.ListScroll.inertia, view.ListScroll.scrollSensitivity), Is.EqualTo((view.Scroll.movementType, view.Scroll.inertia, view.Scroll.scrollSensitivity)), "as the left grid's");
            Assert.That(view.ListTemplate.transform.parent, Is.SameAs(view.ListContent));
            var listCanvas = view.ListContent.GetComponent<Canvas>();
            Assert.That(listCanvas != null && listCanvas.overridePixelPerfect && !listCanvas.pixelPerfect, Is.True, "a nested canvas with Pixel Perfect off");
            Assert.That(view.ListContent.GetComponent<GraphicRaycaster>(), Is.Not.Null);
            var listBar = view.ListScroll.verticalScrollbar;
            var barBlock = list["scrollBar"]!;
            var barRect = (RectTransform)listBar.transform;
            Assert.That(barRect.parent, Is.SameAs(view.ListScroll.transform));
            Assert.That(new Rect(barRect.anchoredPosition.x, -barRect.anchoredPosition.y, barRect.rect.width, barRect.rect.height), Is.EqualTo(new Rect((float)barBlock["x"]!, (float)barBlock["y"]!, (float)barBlock["w"]!, (float)barBlock["h"]!)));
            Assert.That((listBar.GetComponent<Image>().sprite.name, listBar.handleRect.GetComponent<Image>().sprite.name), Is.EqualTo(("scroll_track", "scroll_thumb")));
            Assert.That(listBar.navigation.mode, Is.EqualTo(UnityEngine.UI.Navigation.Mode.None), "the bar takes no selection");
            Assert.That(listBar.direction, Is.EqualTo(view.Scroll.verticalScrollbar.direction));
            var viewport = view.ListScroll.viewport;
            Assert.That(viewport.anchoredPosition, Is.EqualTo(new Vector2((float)list["slotInset"]!, -(float)list["slotInset"]!)));
            Assert.That(viewport.GetComponent<RectMask2D>(), Is.Not.Null, "the viewport's mask");
            Assert.That(view.SlotTemplate.gameObject.activeSelf, Is.False);
            Assert.That(view.ListTemplate.gameObject.activeSelf, Is.False);
            Assert.That(view.Arrow.sprite.name, Is.EqualTo((string)manifest["arrow"]!["sprite"]!));
            Assert.That(view.Arrow.raycastTarget, Is.False, "decoration");
            Assert.That(view.Search.Hint.text, Is.EqualTo("Search"));
            Assert.That(view.Reset.Label.text, Is.EqualTo((string)manifest["reset"]!["label"]!));
            Assert.That(view.ConfirmTip.gameObject, Is.SameAs(view.Confirm.gameObject), "the confirm button says why it is off");
            Assert.That(view.Reset.GetComponents<PointerTip>(), Is.Empty, "Reset has no tooltip");
            foreach (var button in new[] { view.Confirm, view.Reset, view.Into })
            {
                Assert.That(button.Label.font, Is.SameAs(config.Font), button.name);
                Assert.That(button.navigation.mode, Is.EqualTo(UnityEngine.UI.Navigation.Mode.None), button.name);
            }

            foreach (string text in new[] { "Buy", "Sell", "Buy back" })
            {
                var label = view.Confirm.Label;
                label.SetText(text);
                label.ForceMeshUpdate();
                Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(((RectTransform)label.transform.parent).rect.width - 4f), text);
            }

            // The category filter (M4d): eight tabs in ItemCategories.Row's order, from the manifest's shop.filter.
            var filter = manifest["filter"]!;
            var categories = filter["categories"]!.ToList();
            var frames = filter["sprites"]!.Select(name => (string)name!).ToArray();
            var glyph = filter["glyph"]!;
            Assert.That(view.FilterRow.GetComponent<Graphic>(), Is.Null, "a click between two tabs reaches nothing");
            Assert.That(view.FilterRow.anchoredPosition, Is.EqualTo(new Vector2((float)filter["x"]!, -(float)filter["y"]!)));
            Assert.That(view.FilterNames, Is.EqualTo(categories.Select(category => (string)category["name"]!)));
            Assert.That((view.Filters.Length, view.FilterGlyphs.Length, view.FilterTips.Length), Is.EqualTo((categories.Count, categories.Count, categories.Count)));
            for (int i = 0; i < view.Filters.Length; i++)
            {
                var tab = view.Filters[i];
                var rect = (RectTransform)tab.transform;
                Assert.That(rect.parent, Is.SameAs(view.FilterRow), tab.name);
                Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(i * (float)filter["pitch"]!, 0f)), tab.name);
                Assert.That(rect.rect.size, Is.EqualTo(new Vector2((float)filter["w"]!, (float)filter["h"]!)), tab.name);
                Assert.That((tab.Plain.name, tab.spriteState.highlightedSprite.name, tab.Chosen.name), Is.EqualTo((frames[0], frames[1], frames[2])), tab.name);
                Assert.That(tab.image.sprite.name, Is.EqualTo(frames[0]), tab.name);
                Assert.That(tab.navigation.mode, Is.EqualTo(UnityEngine.UI.Navigation.Mode.None), tab.name);
                Assert.That(view.FilterTips[i].gameObject, Is.SameAs(tab.gameObject), tab.name);
                var image = view.FilterGlyphs[i];
                Assert.That(image.sprite.name, Is.EqualTo((string)categories[i]["sprite"]!), tab.name);
                Assert.That(image.raycastTarget, Is.False, tab.name);
                Assert.That(image.transform.parent, Is.SameAs(tab.transform), tab.name);
                Assert.That(image.rectTransform.anchoredPosition, Is.EqualTo(new Vector2((float)glyph["x"]!, -(float)glyph["y"]!)), tab.name);
                Assert.That(image.rectTransform.rect.size, Is.EqualTo(new Vector2((float)glyph["w"]!, (float)glyph["h"]!)), tab.name);
            }

            Assert.That(view.FilterLabel.transform.parent, Is.SameAs(view.FilterRow), "hidden with the row");
            Assert.That(view.FilterLabel.font, Is.SameAs(config.Font));
            Assert.That(view.FilterLabel.raycastTarget, Is.False);
        }

        /// <summary>
        /// Every part of the shop's content sits where the manifest's v15 shop block puts it (x, y, w, h in the content
        /// rect), so a part a layout change missed fails; the named exceptions are the deliberate differences. No two
        /// parts overlap but the tabs, which join the body's panel.
        /// </summary>
        [Test]
        public void ShopWindow_PartsSitWhereTheManifestSays()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Shop).Prefab;
            var shop = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["shop"]!;
            var content = (RectTransform)prefab.transform.Find("Content");
            var filter = shop["filter"]!;
            var expected = new Dictionary<string, Rect>
            {
                ["Body"] = Block(shop["body"]!),
                ["Search"] = Block(shop["search"]!),
                ["Grid"] = Block(shop["grid"]!),
                ["Arrow"] = Block(shop["arrow"]!),
                ["GoldField"] = Block(shop["gold"]!),
                ["TotalField"] = Block(shop["total"]!),
                ["Into"] = Block(shop["into"]!),
                ["Confirm"] = Block(shop["confirm"]!),
                ["Reset"] = Block(shop["reset"]!),
                // Exception: the manifest's tabs w is one tab's; the container holds them side by side.
                ["Tabs"] = Row(shop["tabs"]!, shop["tabs"]!["labels"]!.Count(), (float)shop["tabs"]!["w"]!),
                // Exception: the manifest's filter w is one tab's; the row holds the tabs one pitch apart.
                ["FilterRow"] = Row(filter, filter["categories"]!.Count(), (float)filter["pitch"]!),
                ["List"] = Block(shop["list"]!),
                // Exception: a line of pixel text is a 16 px rect 2 px above the manifest's 12 px line.
                ["Count"] = TextLine(shop["count"]!),
                ["Message"] = TextLine(shop["message"]!),
            };

            var parts = content.Cast<RectTransform>().ToList();
            Assert.That(parts.Select(part => part.name), Is.EquivalentTo(expected.Keys), "every part has its manifest block");
            foreach (var part in parts)
            {
                Assert.That((part.anchorMin, part.anchorMax, part.pivot), Is.EqualTo((new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f))), part.name);
                Assert.That(Place(part), Is.EqualTo(expected[part.name]), part.name);
            }

            // Exception: the filter label is a pixel text line too, in the row, so placed from the row's corner.
            var label = (RectTransform)prefab.GetComponent<ShopView>().FilterLabel.transform;
            var row = Place((RectTransform)label.parent);
            Assert.That(Place(label), Is.EqualTo(new Rect(TextLine(filter["label"]!).position - row.position, TextLine(filter["label"]!).size)));

            // A text line's overlap is checked on the manifest's 12 px line, not its 16 px rect (the count's lies right over the list, v15).
            var lines = new Dictionary<string, Rect> { ["Count"] = Block(shop["count"]!), ["Message"] = Block(shop["message"]!) };
            Rect Box(RectTransform part) => lines.TryGetValue(part.name, out var line) ? line : Place(part);
            foreach (var part in parts.Where(part => part.name != "Body"))
            {
                foreach (var other in parts.Where(other => other.name != "Body" && other != part))
                {
                    Assert.That(Box(part).Overlaps(Box(other)), Is.False, $"{part.name} over {other.name}");
                }
            }
        }

        /// <summary>
        /// The quests window (decisions 32 to 39): the manifest's size and tabs, its rows' and reward rows' templates
        /// inactive, the details' column scrolled by 12 px lines, the description wrapped on them, unread markup everywhere;
        /// Claim and Take say why they are off.
        /// </summary>
        [Test]
        public void QuestsWindow_IsShipped()
        {
            var config = Config();
            var prefab = config.WindowPrefabs.Single(window => window.Id == WindowId.Quests).Prefab;
            var view = prefab.GetComponent<QuestsView>();
            var manifest = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["quests"]!;

            Assert.That(view, Is.Not.Null);
            Assert.That(view.Frame, Is.SameAs(prefab));
            Assert.That(((RectTransform)prefab.transform).rect.size, Is.EqualTo(new Vector2((float)manifest["w"]!, (float)manifest["h"]!)));
            Assert.That(view.TabLabels.Select(label => label.text), Is.EqualTo(manifest["tabs"]!["labels"]!.Select(label => (string)label!)));
            Assert.That(view.Tabs, Has.Length.EqualTo(3));
            Assert.That(config.QuestRows, Is.EqualTo((int)manifest["list"]!["rows"]!));
            Assert.That(config.FreeWindowFirstPlace, Is.EqualTo(new Vector2(0f, (float)manifest["firstPlace"]!["y"]!)));
            Assert.That(view.Pitch, Is.EqualTo((float)manifest["list"]!["row"]!["pitch"]!));
            Assert.That(view.ListScroll.Step, Is.EqualTo(view.Pitch));
            Assert.That((view.ListScroll.vertical, view.ListScroll.horizontal), Is.EqualTo((true, false)));
            Assert.That(view.LineHeight, Is.EqualTo((float)manifest["details"]!["scroll"]!["step"]!));
            Assert.That(view.DetailsScroll.Step, Is.EqualTo(view.LineHeight));
            Assert.That((view.TextLift, view.RepeatableGap), Is.EqualTo((2f, 8f)), "a 16 px text over a 12 px line; the name's gap before 'Repeatable'");
            Assert.That(((RectTransform)view.RewardTemplate.transform).rect.height % view.LineHeight, Is.Zero, "a reward row is whole lines");
            Assert.That((view.DetailsScroll.vertical, view.DetailsScroll.horizontal), Is.EqualTo((true, false)));
            Assert.That((view.RowTemplate.gameObject.activeSelf, view.LineTemplate.gameObject.activeSelf, view.RewardTemplate.gameObject.activeSelf), Is.EqualTo((false, false, false)));
            Assert.That(view.Description.textWrappingMode, Is.EqualTo(TextWrappingModes.Normal));
            Assert.That(view.Description.richText, Is.False, "the content's words are never read as markup");
            Assert.That(view.QuestName.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(view.RowTemplate.Name.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(view.LineTemplate.Text.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(view.RewardTemplate.Name.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(view.RowTemplate.Mark.sprite.name, Is.EqualTo((string)manifest["list"]!["row"]!["mark"]!["sprite"]!));
            Assert.That(new[] { view.Claim.Label.text, view.Abandon.Label.text, view.Take.Label.text }, Is.EqualTo(new[] { "Claim", "Abandon", "Take" }));
            Assert.That(new[] { view.ClaimTip, view.TakeTip }.Select(tip => tip.gameObject), Is.EqualTo(new[] { view.Claim.gameObject, view.Take.gameObject }), "on the buttons");
            Assert.That(view.ListScroll.verticalScrollbar, Is.Not.Null);
            Assert.That(view.DetailsScroll.verticalScrollbar, Is.Not.Null);
            Assert.That(view.ListScroll.verticalScrollbarVisibility, Is.EqualTo(ScrollRect.ScrollbarVisibility.Permanent), "always beside the list, as the shop's, the forge's and the tavern's");
            Assert.That(view.DetailsScroll.verticalScrollbarVisibility, Is.EqualTo(ScrollRect.ScrollbarVisibility.AutoHide), "shown only while the column is longer");
        }

        /// <summary>
        /// Every part of the quests window sits where the manifest's v16 quests block puts it: the content's parts in the
        /// content rect, the list's and the details' in theirs, the templates' in their rows.
        /// </summary>
        [Test]
        public void QuestsWindow_PartsSitWhereTheManifestSays()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Quests).Prefab;
            var view = prefab.GetComponent<QuestsView>();
            var quests = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["quests"]!;
            var content = (RectTransform)prefab.transform.Find("Content");
            var list = quests["list"]!;
            var details = quests["details"]!;
            var row = list["row"]!;
            var buttons = quests["buttons"]!;
            var taken = quests["taken"]!;
            float contentWidth = (float)quests["w"]! - 14f;
            float countWidth = ((RectTransform)view.Count.transform).rect.width;
            AssertParts(content, new Dictionary<string, Rect>
            {
                ["Body"] = Block(quests["body"]!),
                // Exception: the manifest's tabs w is one tab's; the container holds them side by side.
                ["Tabs"] = Row(quests["tabs"]!, 3, (float)quests["tabs"]!["w"]!),
                // Exceptions: a pixel text line, right aligned from the content's right.
                ["Count"] = new Rect(contentWidth - (float)taken["right"]! - countWidth, (float)taken["y"]! - 2f, countWidth, (float)taken["h"]! + 4f),
                ["List"] = Block(list),
                ["Details"] = Block(details),
            });
            Assert.That(view.Count.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Right));
            Assert.That(countWidth, Is.GreaterThanOrEqualTo(60f), "room for the widest count");

            // Exception: the viewport holds the rows from the first row's corner, every pitch, rows of them.
            AssertParts((RectTransform)view.ListScroll.transform, new Dictionary<string, Rect>
            {
                ["Viewport"] = new Rect((float)row["x"]!, (float)row["y"]!, (float)row["w"]!, (int)list["rows"]! * (float)row["pitch"]!),
                ["Scrollbar"] = Block(list["scrollBar"]!),
                ["Empty"] = TextLine(list["empty"]!),
            });
            Assert.That(view.ListScroll.transform, Is.SameAs(prefab.transform.Find("Content/List")), "the list is the scroll");
            var rowRect = (RectTransform)view.RowTemplate.transform;
            Assert.That(rowRect.rect.size, Is.EqualTo(new Vector2((float)row["w"]!, (float)row["h"]!)));
            float rowWidth = (float)row["w"]!;
            var name = row["name"]!;
            Assert.That(Place((RectTransform)view.RowTemplate.Name.transform), Is.EqualTo(new Rect((float)name["x"]!, 0f, rowWidth - (float)name["x"]! - (float)name["right"]!, (float)name["h"]!)));
            Assert.That(Place(view.RowTemplate.Mark.rectTransform).position, Is.EqualTo(new Vector2((float)row["mark"]!["x"]!, (float)row["mark"]!["y"]!)));

            var buttonWidth = (float)buttons["w"]!;
            float claimX = (float)details["w"]! - (float)buttons["right"]! - buttonWidth;
            var button = new Rect(claimX, (float)buttons["y"]!, buttonWidth, (float)buttons["h"]!);
            AssertParts((RectTransform)prefab.transform.Find("Content/Details"), new Dictionary<string, Rect>
            {
                ["Scroll"] = Block(details["scroll"]!),
                ["Scrollbar"] = Block(details["scroll"]!["scrollBar"]!),
                ["Message"] = TextLine(quests["message"]!),
                ["Abandon"] = new Rect(claimX - (float)buttons["gap"]! - buttonWidth, button.y, buttonWidth, button.height),
                ["Claim"] = button,
                ["Take"] = button,
            });

            var reward = details["rewardRow"]!;
            var rewardRect = (RectTransform)view.RewardTemplate.transform;
            Assert.That(rewardRect.rect.size, Is.EqualTo(new Vector2((float)reward["w"]!, (float)reward["h"]!)));
            Assert.That(Place(view.RewardTemplate.Slot.Rect).position, Is.EqualTo(new Vector2((float)reward["slot"]!["x"]!, (float)reward["slot"]!["y"]!)));
            float textWidth = (float)reward["w"]! - (float)reward["name"]!["x"]!;
            Assert.That(Place((RectTransform)view.RewardTemplate.Name.transform), Is.EqualTo(new Rect((float)reward["name"]!["x"]!, (float)reward["name"]!["y"]! - 2f, textWidth, (float)reward["name"]!["h"]! + 4f)));
            Assert.That(Place((RectTransform)view.RewardTemplate.Amount.transform), Is.EqualTo(new Rect((float)reward["amount"]!["x"]!, (float)reward["amount"]!["y"]! - 2f, textWidth, (float)reward["amount"]!["h"]! + 4f)));
            Assert.That(Place(view.RewardTemplate.Mark.rectTransform), Is.EqualTo(new Rect(2f, 2f, 32f, 32f)), "over the slot's back");
            var indent = (float)((JArray)details["column"]!).Single(part => (string)part["part"]! == "objectives")["indent"]!;
            Assert.That(Place((RectTransform)view.LineTemplate.transform).x, Is.EqualTo(indent));
        }

        /// <summary>The wiki window's size, its counts and steps, the texts it never cuts or reads as markup (manifest wiki).</summary>
        [Test]
        public void WikiWindow_IsShipped()
        {
            var config = Config();
            var prefab = config.WindowPrefabs.Single(window => window.Id == WindowId.Wiki).Prefab;
            var view = prefab.GetComponent<WikiView>();
            var wiki = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["wiki"]!;
            var list = wiki["enemies"]!["list"]!;
            var column = view.Details;

            Assert.That(view.Frame, Is.SameAs(prefab));
            Assert.That(((RectTransform)prefab.transform).rect.size, Is.EqualTo(new Vector2((float)wiki["w"]!, (float)wiki["h"]!)));
            Assert.That(prefab.Title.text, Is.EqualTo((string)wiki["title"]!));
            Assert.That(view.TabLabels.Select(label => label.text), Is.EqualTo(wiki["tabs"]!["labels"]!.Select(label => (string)label!)));
            Assert.That((view.ShowAllLabel.text, view.ShowAll.gameObject.activeSelf), Is.EqualTo(((string)wiki["showAll"]!["label"]!["text"]!, false)));
            Assert.That(config.WikiEnemyRows, Is.EqualTo((int)list["rows"]!));
            Assert.That(view.Enemies.Pitch, Is.EqualTo((float)list["row"]!["pitch"]!));
            Assert.That(view.Enemies.Scroll.Step, Is.EqualTo(view.Enemies.Pitch));
            Assert.That(view.Enemies.Empty.text, Is.EqualTo((string)list["empty"]!["text"]!));
            var items = wiki["items"]!["list"]!;
            Assert.That(config.WikiItemRows, Is.EqualTo((int)items["rows"]!));
            Assert.That((view.Items.Pitch, view.Items.Scroll.Step), Is.EqualTo(((float)items["row"]!["pitch"]!, (float)items["row"]!["pitch"]!)));
            Assert.That(view.Items.Empty.text, Is.EqualTo((string)items["empty"]!["text"]!));
            Assert.That((view.Items.gameObject.activeSelf, view.ItemPage.gameObject.activeSelf), Is.EqualTo((false, false)), "until the tab is chosen");
            Assert.That(view.Nothing.text, Is.EqualTo((string)wiki["nothingChosen"]!["texts"]![0]!));
            var link = wiki["link"]!["color"]!.Select(part => (byte)part!).ToArray();
            Assert.That((Color32)config.LinkColor, Is.EqualTo(new Color32(link[0], link[1], link[2], 255)));

            Assert.That((column.LineHeight, column.Scroll.Step), Is.EqualTo(((float)wiki["enemies"]!["details"]!["step"]!, column.LineHeight)));
            Assert.That(column.TextLift, Is.EqualTo(2f), "a 16 px text over a 12 px line");
            Assert.That(column.HeaderLines, Is.EqualTo((int)wiki["header"]!["lines"]!));
            Assert.That((column.DropColumns, column.DropPitch, column.GridLines), Is.EqualTo(((int)wiki["drops"]!["columns"]!, (float)wiki["drops"]!["pitchX"]!, (int)wiki["drops"]!["lines"]!)));
            Assert.That((column.SlotColumns, column.SlotPitch, column.GridLines), Is.EqualTo(((int)wiki["rare"]!["columns"]!, (float)wiki["rare"]!["pitchX"]!, (int)wiki["rare"]!["lines"]!)));
            Assert.That(new Component[] { view.Enemies.RowTemplate, view.Items.RowTemplate, column.HeaderTemplate, column.LineTemplate, column.DropTemplate, column.SlotTemplate }.Any(template => template.gameObject.activeSelf), Is.False);
            Assert.That(view.Enemies.Scroll.verticalScrollbarVisibility, Is.EqualTo(ScrollRect.ScrollbarVisibility.Permanent));
            Assert.That(column.Scroll.verticalScrollbarVisibility, Is.EqualTo(ScrollRect.ScrollbarVisibility.AutoHide), "shown only while the column is longer");

            var page = view.EnemyPage;
            var head = wiki["enemyHead"]!;
            Assert.That((page.HeadLines, page.Floor), Is.EqualTo(((int)head["lines"]!, (float)head["picture"]!["floor"]!)));
            Assert.That(page.StatLabels.Select(label => label.text), Is.EqualTo(head["stats"]!["labels"]!.Select(label => (string)label!)));
            Assert.That(page.StatValues, Has.Length.EqualTo(page.StatLabels.Length));
            Assert.That(page.Behavior.textWrappingMode, Is.EqualTo(TextWrappingModes.Normal));
            foreach (var cut in new[] { view.Enemies.RowTemplate.Name, view.Items.RowTemplate.Name, column.LineTemplate.Name.Text, column.DropTemplate.Name.Text, page.Name, view.ItemPage.Name })
            {
                Assert.That(cut.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis), cut.name);
            }

            Assert.That((view.ItemPage.HeadLines, view.ItemPage.CardLine), Is.EqualTo(((int)wiki["itemHead"]!["lines"]!, (int)((float)wiki["itemHead"]!["card"]!["y"]! / column.LineHeight))));
            Assert.That(view.ItemPage.Card.textWrappingMode, Is.EqualTo(TextWrappingModes.Normal));
            Assert.That(prefab.GetComponentsInChildren<TMP_Text>(true).Where(text => text.richText), Is.EqualTo(new[] { view.ItemPage.Card }), "but for the card's text, the content's words are never read as markup");
            page.Killed.SetText((string)head["killed"]!["widest"]!);
            Assert.That(page.Killed.preferredWidth, Is.LessThanOrEqualTo(page.Killed.rectTransform.rect.width));
            Assert.That(page.Killed.rectTransform.anchoredPosition.x, Is.GreaterThanOrEqualTo(page.Kind.rectTransform.anchoredPosition.x + page.Kind.preferredWidth), "the widest count beside the kind");
        }

        /// <summary>Every part of the wiki window sits where the manifest's wiki block puts it.</summary>
        [Test]
        public void WikiWindow_PartsSitWhereTheManifestSays()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Wiki).Prefab;
            var view = prefab.GetComponent<WikiView>();
            var wiki = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["wiki"]!;
            var enemies = wiki["enemies"]!;
            var list = enemies["list"]!;
            var row = list["row"]!;
            var details = enemies["details"]!;
            var nothing = TextLine(wiki["nothingChosen"]!);
            var box = Block(wiki["showAll"]!["box"]!);
            var content = (RectTransform)prefab.transform.Find("Content");
            var tabPlace = Block(wiki["tabs"]!);
            Assert.That(Place((RectTransform)content.Find("Tabs")), Is.EqualTo(new Rect(tabPlace.position, new Vector2(tabPlace.width * view.Tabs.Length, tabPlace.height))));
            for (int i = 0; i < view.Tabs.Length; i++)
            {
                Assert.That(Place((RectTransform)view.Tabs[i].transform), Is.EqualTo(new Rect(tabPlace.width * i, 0f, tabPlace.width, tabPlace.height)));
            }

            Assert.That(Place((RectTransform)content.Find("Body")), Is.EqualTo(Block(wiki["body"]!)));
            Assert.That(Place((RectTransform)view.Details.transform), Is.EqualTo(Block(details)));
            Assert.That(Place(view.Nothing.rectTransform), Is.EqualTo(Moved(nothing, Block(details).position)));
            Assert.That(Moved(Place(view.ShowAll.image.rectTransform), Place((RectTransform)view.ShowAll.transform).position), Is.EqualTo(box));
            Assert.That(Place((RectTransform)view.Enemies.transform).position, Is.EqualTo(Vector2.zero));
            AssertParts((RectTransform)view.Enemies.transform, new Dictionary<string, Rect> { ["Search"] = Block(enemies["search"]!), ["List"] = Block(list) });

            // Exception: the viewport holds the rows from the first row's corner, every pitch, rows of them.
            AssertParts((RectTransform)view.Enemies.Scroll.transform, new Dictionary<string, Rect>
            {
                ["Viewport"] = new Rect((float)row["x"]!, (float)row["y"]!, (float)row["w"]!, (int)list["rows"]! * (float)row["pitch"]!),
                ["Scrollbar"] = Block(list["scrollBar"]!),
                ["Empty"] = TextLine(list["empty"]!),
            });
            var rowName = row["name"]!;
            Assert.That(((RectTransform)view.Enemies.RowTemplate.transform).rect.size, Is.EqualTo(new Vector2((float)row["w"]!, (float)row["h"]!)));
            Assert.That(Place(view.Enemies.RowTemplate.Name.rectTransform), Is.EqualTo(new Rect((float)rowName["x"]!, 0f, (float)row["w"]! - (float)rowName["x"]! - (float)rowName["right"]!, (float)rowName["h"]!)));
            Assert.That(Place((RectTransform)view.Details.Scroll.verticalScrollbar.transform), Is.EqualTo(Block(details["scrollBar"]!)));

            var head = wiki["enemyHead"]!;
            var page = view.EnemyPage;
            float width = (float)details["w"]!;
            Assert.That(Place((RectTransform)page.Picture.transform.parent), Is.EqualTo(Block(head["picture"]!)));
            Assert.That(Place(page.Name.rectTransform), Is.EqualTo(TextLine(head["name"]!)));
            Assert.That(Place(page.Kind.rectTransform).position, Is.EqualTo(new Vector2((float)head["kind"]!["x"]!, (float)head["kind"]!["y"]! - 2f)));
            Assert.That((Place(page.Killed.rectTransform).y, Place(page.Killed.rectTransform).xMax), Is.EqualTo(((float)head["killed"]!["y"]! - 2f, width - (float)head["killed"]!["right"]!)));
            var stats = head["stats"]!;
            for (int i = 0; i < page.StatLabels.Length; i++)
            {
                float y = (float)stats["y"]! + i * (float)stats["pitch"]! - 2f;
                Assert.That(Place(page.StatLabels[i].rectTransform).position, Is.EqualTo(new Vector2((float)stats["x"]!, y)));
                Assert.That((Place(page.StatValues[i].rectTransform).y, Place(page.StatValues[i].rectTransform).xMax), Is.EqualTo((y, (float)stats["x"]! + (float)stats["w"]!)));
                Assert.That(page.StatValues[i].horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Right));
            }

            var column = view.Details;
            var header = wiki["header"]!;
            var label = header["label"]!;
            Assert.That(Place((RectTransform)column.HeaderTemplate.transform), Is.EqualTo(Block(header)));
            Assert.That(Place(column.HeaderTemplate.Label.rectTransform).position, Is.EqualTo(new Vector2((float)label["x"]!, (float)label["y"]! - 2f)));
            Assert.That(Place(column.HeaderTemplate.Right.rectTransform).xMax, Is.EqualTo((float)header["w"]! - (float)header["right"]!["right"]!));
            var lines = wiki["lines"]!;
            Assert.That(Place(column.LineTemplate.Name.Text.rectTransform), Is.EqualTo(new Rect((float)lines["x"]!, -2f, (float)lines["w"]!, 16f)));
            Assert.That((Place(column.LineTemplate.Value.rectTransform).y, Place(column.LineTemplate.Value.rectTransform).xMax), Is.EqualTo((-2f, (float)lines["x"]! + (float)lines["w"]! - (float)lines["value"]!["right"]!)));
            Assert.That((Place(page.Behavior.rectTransform).x, page.Behavior.rectTransform.rect.width), Is.EqualTo(((float)lines["x"]!, (float)lines["w"]!)));
            var drops = wiki["drops"]!;
            var drop = column.DropTemplate;
            Assert.That(((RectTransform)drop.transform).rect.width, Is.EqualTo((float)drops["w"]!));
            Assert.That(Place((RectTransform)drop.Slot.transform).position, Is.EqualTo(new Vector2((float)drops["slot"]!["x"]!, (float)drops["slot"]!["y"]!)));
            Assert.That(Place(drop.Name.Text.rectTransform).position, Is.EqualTo(new Vector2((float)drops["name"]!["x"]!, (float)drops["name"]!["y"]! - 2f)));
            Assert.That((Place(drop.Value.rectTransform).y, Place(drop.Value.rectTransform).xMax), Is.EqualTo(((float)drops["value"]!["y"]! - 2f, (float)drops["w"]! - (float)drops["value"]!["right"]!)));
            Assert.That(Place((RectTransform)column.SlotTemplate.transform).position, Is.EqualTo(new Vector2((float)wiki["rare"]!["slot"]!["x"]!, (float)wiki["rare"]!["slot"]!["y"]!)));

            var slot = wiki["slot"]!;
            Assert.That(((RectTransform)column.SlotTemplate.transform).rect.size, Is.EqualTo(new Vector2((float)slot["w"]!, (float)slot["h"]!)));
            Assert.That(Place(column.SlotTemplate.Back.rectTransform).position, Is.EqualTo(new Vector2((float)slot["back"]!["x"]!, (float)slot["back"]!["y"]!)));
            Assert.That(Place(column.SlotTemplate.Icon.rectTransform), Is.EqualTo(Block(slot["icon"]!)));
        }

        /// <summary>The wiki's items tab: its filter, its list, where its page begins and the page's head (manifest wiki.items and wiki.itemHead).</summary>
        [Test]
        public void WikiWindow_ItemsTab_SitsWhereTheManifestSays()
        {
            var view = Config().WindowPrefabs.Single(window => window.Id == WindowId.Wiki).Prefab.GetComponent<WikiView>();
            var manifest = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"));
            var wiki = manifest["wiki"]!;
            var items = wiki["items"]!;
            var list = items["list"]!;
            var row = list["row"]!;
            Assert.That(Place((RectTransform)view.Items.transform).position, Is.EqualTo(Vector2.zero));
            Assert.That(Place((RectTransform)view.Items.Search.transform), Is.EqualTo(Block(items["search"]!)));
            Assert.That(Place((RectTransform)view.Items.Scroll.transform), Is.EqualTo(Block(list)));
            AssertParts((RectTransform)view.Items.Scroll.transform, new Dictionary<string, Rect>
            {
                ["Viewport"] = new Rect((float)row["x"]!, (float)row["y"]!, (float)row["w"]!, (int)list["rows"]! * (float)row["pitch"]!),
                ["Scrollbar"] = Block(list["scrollBar"]!),
                ["Empty"] = TextLine(list["empty"]!),
            });
            var rowName = row["name"]!;
            var template = (WikiItemRowView)view.Items.RowTemplate;
            Assert.That(((RectTransform)template.transform).rect.size, Is.EqualTo(new Vector2((float)row["w"]!, (float)row["h"]!)));
            Assert.That(Place((RectTransform)template.Slot.transform), Is.EqualTo(new Rect((float)row["slot"]!["x"]!, (float)row["slot"]!["y"]!, (float)wiki["slot"]!["w"]!, (float)wiki["slot"]!["h"]!)));
            Assert.That(Place(template.Name.rectTransform), Is.EqualTo(new Rect((float)rowName["x"]!, 0f, (float)row["w"]! - (float)rowName["x"]! - (float)rowName["right"]!, (float)rowName["h"]!)));

            var shop = (JObject)manifest["shop"]!["filter"]!;
            var categories = shop["categories"]!;
            Assert.That(view.FilterNames, Is.EqualTo(categories.Select(category => (string)category["name"]!)));
            Assert.That(view.FilterGlyphs.Select(glyph => glyph.sprite.name), Is.EqualTo(categories.Select(category => (string)category["sprite"]!)));
            var corner = Place((RectTransform)view.Filters[0].transform.parent).position;
            for (int i = 0; i < view.Filters.Length; i++)
            {
                Assert.That(corner + Place((RectTransform)view.Filters[i].transform).position, Is.EqualTo(new Vector2((float)items["filter"]!["x"]! + (i * (float)items["filter"]!["pitch"]!), (float)items["filter"]!["y"]!)), view.FilterNames[i]);
                Assert.That(view.FilterTips[i].gameObject, Is.SameAs(view.Filters[i].gameObject), view.FilterNames[i]);
            }

            var details = Block(items["details"]!);
            var enemies = Block(wiki["enemies"]!["details"]!);
            Assert.That((view.ItemsDrop, details.yMax), Is.EqualTo((details.y - enemies.y, enemies.yMax)), "the column's top alone moves");

            var head = wiki["itemHead"]!;
            var page = view.ItemPage;
            var name = head["name"]!;
            var card = head["card"]!;
            Assert.That(Place(page.Icon.rectTransform), Is.EqualTo(Block(head["slot"]!["icon"]!)));
            Assert.That(Place(page.Back.rectTransform), Is.EqualTo(Block(head["slot"]!["icon"]!)), "the back is as large as the icon");
            Assert.That(page.Back.sprite.name, Is.EqualTo((string)head["slot"]!["back"]!));
            var frame = page.transform.Find("Frame").GetComponent<Image>();
            Assert.That((frame.sprite.name, Place(frame.rectTransform).position, frame.rectTransform.rect.size), Is.EqualTo(((string)head["slot"]!["sprite"]!, new Vector2((float)head["slot"]!["x"]!, (float)head["slot"]!["y"]!), frame.sprite.rect.size)));
            Assert.That(Place(page.Name.rectTransform), Is.EqualTo(TextLine(name)));
            Assert.That((Place(page.Card.rectTransform).position, page.Card.rectTransform.rect.width), Is.EqualTo((new Vector2((float)card["x"]!, (float)card["y"]! - 2f), (float)card["w"]!)));
        }

        /// <summary>An NPC's window (manifest npc): its size, its parts' places, the texts it never cuts or reads as markup.</summary>
        [Test]
        public void NpcWindow_IsShipped_PartsSitWhereTheManifestSays()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Npc).Prefab;
            var view = prefab.GetComponent<NpcView>();
            var npc = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["npc"]!;
            var panel = npc["panel"]!;
            var order = Block(panel["order"]!);

            Assert.That(view, Is.Not.Null);
            Assert.That(view.Frame, Is.SameAs(prefab));
            Assert.That(((RectTransform)prefab.transform).rect.size, Is.EqualTo(new Vector2((float)npc["w"]!, (float)npc["h"]!)));
            AssertParts((RectTransform)prefab.transform.Find("Content"), new Dictionary<string, Rect> { ["Panel"] = Block(panel) });
            AssertParts((RectTransform)prefab.transform.Find("Content/Panel"), new Dictionary<string, Rect>
            {
                ["Scroll"] = Block(panel["scroll"]!),
                ["Scrollbar"] = Block(panel["scroll"]!["scrollBar"]!),
                ["Message"] = TextLine(panel["message"]!),
                ["Next"] = Block(panel["next"]!),
                ["Take"] = order,
                ["Claim"] = order,
            });
            Assert.That(view.LineHeight, Is.EqualTo((float)panel["scroll"]!["step"]!));
            Assert.That((view.Scroll.Step, view.TextLift), Is.EqualTo((view.LineHeight, 2f)));
            Assert.That(((RectTransform)view.RewardTemplate.transform).rect.height % view.LineHeight, Is.Zero, "a reward row is whole lines");
            Assert.That(view.RewardTemplate.gameObject.activeSelf, Is.False);
            Assert.That((view.Words.textWrappingMode, view.Words.richText), Is.EqualTo((TextWrappingModes.Normal, false)));
            Assert.That(view.QuestName.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(new[] { view.Next.Label.text, view.Take.Label.text, view.Claim.Label.text }, Is.EqualTo(new[] { "Next", "Take", "Claim" }));
            Assert.That(view.TakeTip.gameObject, Is.SameAs(view.Take.gameObject));
        }

        /// <summary>
        /// The forge window (decisions 40 to 42): the manifest's size and both tabs, Dismantle's page inactive until chosen;
        /// Craft's category tabs the shop's without Other, its list of rows scrolled by whole rows, the result's big
        /// slot over the backdrop, RecipeBlob.MaxIngredients ingredient boxes, the count field of whole numbers with its
        /// arrows, Max, Reset and Make, which says why it is off.
        /// </summary>
        [Test]
        public void ForgeWindow_IsShipped()
        {
            var config = Config();
            var prefab = config.WindowPrefabs.Single(window => window.Id == WindowId.Forge).Prefab;
            var view = prefab.GetComponent<ForgeView>();
            var manifest = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"));
            var forge = manifest["forge"]!;
            var craft = forge["craft"]!;
            var list = craft["list"]!;

            Assert.That(view, Is.Not.Null);
            Assert.That(view.Frame, Is.SameAs(prefab));
            Assert.That(((RectTransform)prefab.transform).rect.size, Is.EqualTo(new Vector2((float)forge["w"]!, (float)forge["h"]!)));
            Assert.That(view.TabLabels.Select(label => label.text), Is.EqualTo(forge["tabs"]!["labels"]!.Select(label => (string)label!)));
            Assert.That(view.Tabs, Has.Length.EqualTo(2));
            Assert.That(view.Tabs[(int)ForgeTab.Dismantle].gameObject.activeSelf, Is.True, "Dismantle's tab shown (Task 22c)");
            Assert.That(view.DismantlePage.activeSelf, Is.False, "its page shown when chosen");
            Assert.That(view.CraftPage.activeSelf, Is.True);
            Assert.That(config.RecipeRows, Is.EqualTo((int)list["rows"]!));
            Assert.That(config.CraftCountMax, Is.InRange(1, 999));
            Assert.That(view.Pitch, Is.EqualTo((float)list["row"]!["pitch"]!));
            Assert.That(view.ListScroll.Step, Is.EqualTo(view.Pitch));
            Assert.That((view.ListScroll.vertical, view.ListScroll.horizontal), Is.EqualTo((true, false)));
            Assert.That(view.ListScroll.verticalScrollbar, Is.Not.Null);
            Assert.That(view.RowTemplate.gameObject.activeSelf, Is.False);
            Assert.That(view.RowTemplate.Name.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(view.RowTemplate.NameTip.Name, Is.SameAs(view.RowTemplate.Name));
            Assert.That(view.RowTemplate.Icon.raycastTarget, Is.False);

            // The shop's category tabs without Other, their tooltips the categories' names.
            var shopCategories = manifest["shop"]!["filter"]!["categories"]!.ToList();
            var names = craft["filter"]!["categories"]!.Select(name => (string)name!).ToArray();
            Assert.That(view.FilterNames, Is.EqualTo(names));
            Assert.That(names, Has.No.Member("Other"));
            Assert.That((view.Filters.Length, view.FilterGlyphs.Length, view.FilterTips.Length), Is.EqualTo((names.Length, names.Length, names.Length)));
            for (int i = 0; i < view.Filters.Length; i++)
            {
                Assert.That(view.FilterGlyphs[i].sprite.name, Is.EqualTo((string)shopCategories.Single(category => (string)category["name"]! == names[i])["sprite"]!), names[i]);
                Assert.That(view.FilterTips[i].gameObject, Is.SameAs(view.Filters[i].gameObject), names[i]);
            }

            Assert.That(view.Search.Hint.text, Is.EqualTo("Search"));
            var backdrop = craft["backdrop"]!;
            var big = backdrop["slot"]!;
            Assert.That(view.Result.transform.parent.GetComponent<Image>().sprite.name, Is.EqualTo((string)backdrop["sprite"]!));
            Assert.That(view.Result.Rect.rect.size, Is.EqualTo(new Vector2(72f, 72f)));
            Assert.That(view.Result.Slot.Back.sprite.name, Is.EqualTo((string)big["back"]!));
            Assert.That(view.Result.Slot.Icon.rectTransform.rect.size, Is.EqualTo(new Vector2((float)big["icon"]!["w"]!, (float)big["icon"]!["h"]!)), "twice a slot's icon");
            Assert.That(((Image)view.Result.Slot.Control.targetGraphic).sprite.name, Is.EqualTo((string)big["sprite"]!));
            Assert.That(view.Boxes, Has.Length.EqualTo(RecipeBlob.MaxIngredients));
            Assert.That(view.Boxes.Select(box => box.Name.overflowMode), Has.All.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(view.Boxes.Select(box => box.Amounts.overflowMode), Has.All.Not.EqualTo(TextOverflowModes.Ellipsis), "the amounts are never cut");
            Assert.That(view.Headers.Select(header => header.text), Is.EqualTo(new[] { (string)craft["resultHeader"]!["text"]!, (string)craft["ingredientsHeader"]!["text"]! }));
            Assert.That(view.CountLabel.text, Is.EqualTo((string)craft["count"]!["label"]!["text"]!));
            Assert.That(view.Count.Field.contentType, Is.EqualTo(TMP_InputField.ContentType.IntegerNumber));
            Assert.That(view.Count.Field.textComponent.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Center));
            Assert.That(view.Count.Field.placeholder, Is.Null);
            Assert.That((view.Down.image.sprite.name, view.Up.image.sprite.name), Is.EqualTo(((string)craft["count"]!["down"]!["sprite"]!, (string)craft["count"]!["up"]!["sprite"]!)));
            Assert.That((view.Down.spriteState.highlightedSprite.name, view.Down.spriteState.pressedSprite.name, view.Down.spriteState.disabledSprite.name), Is.EqualTo(("count_down_hover", "count_down_pressed", "count_down_disabled")));
            Assert.That((view.Up.spriteState.highlightedSprite.name, view.Up.spriteState.pressedSprite.name, view.Up.spriteState.disabledSprite.name), Is.EqualTo(("count_up_hover", "count_up_pressed", "count_up_disabled")));
            Assert.That(new[] { view.Max.Label.text, view.Reset.Label.text, view.Make.Label.text }, Is.EqualTo(new[] { (string)craft["count"]!["max"]!["label"]!, (string)craft["count"]!["reset"]!["label"]!, (string)craft["make"]!["label"]! }));
            Assert.That(view.MakeTip.gameObject, Is.SameAs(view.Make.gameObject), "Make says why it is off");
            Assert.That(view.Message.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Center));
            Assert.That(view.Empty.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Center));
            foreach (var button in new Button[] { view.Down, view.Up, view.Max, view.Reset, view.Make })
            {
                Assert.That(button.navigation.mode, Is.EqualTo(UnityEngine.UI.Navigation.Mode.None), button.name);
            }
        }

        /// <summary>
        /// Every part of the forge window sits where the manifest's v16 forge block puts it: the content's parts in the
        /// content rect (each page and Craft's details hold the content rect), the list's in the list, the backdrop's, the
        /// headers' and the boxes' in theirs.
        /// </summary>
        [Test]
        public void ForgeWindow_PartsSitWhereTheManifestSays()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Forge).Prefab;
            var view = prefab.GetComponent<ForgeView>();
            var forge = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["forge"]!;
            var craft = forge["craft"]!;
            var dismantle = forge["dismantle"]!;
            var content = (RectTransform)prefab.transform.Find("Content");
            var page = new Rect(0f, 0f, (float)forge["w"]! - 14f, (float)forge["h"]! - 32f);
            var filter = craft["filter"]!;
            AssertParts(content, new Dictionary<string, Rect>
            {
                ["Body"] = Block(forge["body"]!),
                // Exception: the manifest's tabs w is one tab's; the container holds them side by side.
                ["Tabs"] = Row(forge["tabs"]!, 2, (float)forge["tabs"]!["w"]!),
                // Exceptions: each page holds the content rect, so its parts sit where the manifest says.
                ["Craft"] = page,
                ["Dismantle"] = page,
            });
            AssertParts((RectTransform)view.CraftPage.transform, new Dictionary<string, Rect>
            {
                // Exception: the row holds the tabs one pitch apart (the shop's tab size).
                ["FilterRow"] = new Rect((float)filter["x"]!, (float)filter["y"]!, (filter["categories"]!.Count() - 1) * (float)filter["pitch"]! + 22f, 22f),
                ["Search"] = Block(craft["search"]!),
                ["List"] = Block(craft["list"]!),
                ["Message"] = TextLine(craft["message"]!),
                ["Details"] = page,
            });
            var count = craft["count"]!;
            var boxes = craft["boxes"]!;
            int rows = ((int)boxes["count"]! + 1) / 2;
            AssertParts((RectTransform)view.Details.transform, new Dictionary<string, Rect>
            {
                ["ResultHeader"] = Block(craft["resultHeader"]!),
                ["Backdrop"] = Block(craft["backdrop"]!),
                ["IngredientsHeader"] = Block(craft["ingredientsHeader"]!),
                // Exception: the boxes' container holds them, pitchX and pitchY apart.
                ["Boxes"] = new Rect((float)boxes["x"]!, (float)boxes["y"]!, (float)boxes["pitchX"]! + (float)boxes["w"]!, (rows - 1) * (float)boxes["pitchY"]! + (float)boxes["h"]!),
                ["CountLabel"] = new Rect((float)count["label"]!["x"]!, (float)count["label"]!["y"]! - 2f, (float)count["field"]!["x"]! - (float)count["label"]!["x"]! - 4f, (float)count["label"]!["h"]! + 4f),
                ["CountField"] = Block(count["field"]!),
                ["Down"] = Block(count["down"]!),
                ["Up"] = Block(count["up"]!),
                ["Max"] = Block(count["max"]!),
                ["Reset"] = Block(count["reset"]!),
                ["Make"] = Block(craft["make"]!),
            });

            // The list: the viewport holds the rows from the first row's corner, every pitch, rows of them.
            var list = craft["list"]!;
            var row = list["row"]!;
            AssertParts((RectTransform)view.ListScroll.transform, new Dictionary<string, Rect>
            {
                ["Viewport"] = new Rect((float)row["x"]!, (float)row["y"]!, (float)row["w"]!, (int)list["rows"]! * (float)row["pitch"]!),
                ["Scrollbar"] = Block(list["scrollBar"]!),
                ["Empty"] = TextLine(list["empty"]!),
            });
            Assert.That(((RectTransform)view.RowTemplate.transform).rect.size, Is.EqualTo(new Vector2((float)row["w"]!, (float)row["h"]!)));
            Assert.That(Place(view.RowTemplate.Icon.rectTransform), Is.EqualTo(Block(row["icon"]!)));
            float nameX = (float)row["name"]!["x"]!;
            Assert.That(Place((RectTransform)view.RowTemplate.Name.transform), Is.EqualTo(new Rect(nameX, 0f, (float)row["w"]! - nameX - 4f, (float)row["name"]!["h"]!)));

            var header = craft["resultHeader"]!;
            float headerWidth = (float)header["w"]!;
            AssertParts((RectTransform)prefab.transform.Find("Content/Craft/Details/ResultHeader"), new Dictionary<string, Rect>
            {
                ["Label"] = new Rect((float)header["label"]!["x"]!, (float)header["label"]!["y"]! - 2f, headerWidth - 2f * (float)header["label"]!["x"]!, (float)header["label"]!["h"]! + 4f),
            });
            var canMake = craft["ingredientsHeader"]!["canMake"]!;
            float canMakeWidth = view.CanMake.rectTransform.rect.width;
            AssertParts((RectTransform)prefab.transform.Find("Content/Craft/Details/IngredientsHeader"), new Dictionary<string, Rect>
            {
                ["Label"] = new Rect((float)header["label"]!["x"]!, (float)header["label"]!["y"]! - 2f, headerWidth / 2f - (float)header["label"]!["x"]!, (float)header["label"]!["h"]! + 4f),
                // A pixel text line, right aligned from the header's right.
                ["CanMake"] = new Rect(headerWidth - (float)canMake["right"]! - canMakeWidth, (float)canMake["y"]! - 2f, canMakeWidth, (float)canMake["h"]! + 4f),
            });
            Assert.That(view.CanMake.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Right));
            var big = craft["backdrop"]!["slot"]!;
            var name = craft["backdrop"]!["name"]!;
            AssertParts((RectTransform)prefab.transform.Find("Content/Craft/Details/Backdrop"), new Dictionary<string, Rect>
            {
                ["Result"] = new Rect((float)big["x"]!, (float)big["y"]!, 72f, 72f),
                ["Name"] = TextLine(name),
            });
            Assert.That(Place(view.Result.Slot.Icon.rectTransform), Is.EqualTo(Block(big["icon"]!)));
            Assert.That(view.ResultName.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Center));
            for (int i = 0; i < view.Boxes.Length; i++)
            {
                var box = view.Boxes[i];
                var rect = (RectTransform)box.transform;
                Assert.That(rect.parent.name, Is.EqualTo("Boxes"));
                Assert.That(Place(rect), Is.EqualTo(new Rect(i % 2 * (float)boxes["pitchX"]!, i / 2 * (float)boxes["pitchY"]!, (float)boxes["w"]!, (float)boxes["h"]!)), box.name);
                Assert.That(box.GetComponent<Image>().sprite.name, Is.EqualTo((string)boxes["sprite"]!), box.name);
                Assert.That(box.GetComponent<Image>().type, Is.EqualTo(Image.Type.Sliced), box.name);
                Assert.That(Place(box.Slot.Rect).position, Is.EqualTo(new Vector2((float)boxes["slot"]!["x"]!, (float)boxes["slot"]!["y"]!)), box.name);
                float textWidth = (float)boxes["w"]! - (float)boxes["name"]!["x"]!;
                Assert.That(Place(box.Name.rectTransform), Is.EqualTo(new Rect((float)boxes["name"]!["x"]!, (float)boxes["name"]!["y"]! - 2f, textWidth, (float)boxes["name"]!["h"]! + 4f)), box.name);
                Assert.That(Place(box.Amounts.rectTransform), Is.EqualTo(new Rect((float)boxes["amounts"]!["x"]!, (float)boxes["amounts"]!["y"]! - 2f, textWidth, (float)boxes["amounts"]!["h"]! + 4f)), box.name);
            }

            // Dismantle's parts, laid out for Task 22c.
            AssertParts((RectTransform)view.DismantlePage.transform, new Dictionary<string, Rect>
            {
                ["Search"] = Block(dismantle["search"]!),
                ["Count"] = TextLine(dismantle["count"]!),
                ["Grid"] = Block(dismantle["grid"]!),
                ["Arrow"] = new Rect((float)dismantle["arrow"]!["x"]!, (float)dismantle["arrow"]!["y"]!, 16f, 16f),
                ["List"] = Block(dismantle["list"]!),
                ["Crystals"] = Block(dismantle["crystals"]!),
                ["Message"] = TextLine(dismantle["message"]!),
                ["Dismantle"] = Block(dismantle["dismantle"]!),
                ["Reset"] = Block(dismantle["reset"]!),
            });

            // The Dismantle tab (Task 22c): its tab shown, its grid and list virtualized as the shop's, its parts wired.
            var config = Config();
            Assert.That(view.Tabs.Select(tab => tab.gameObject.activeSelf), Has.All.True, "both tabs");
            var grid = dismantle["grid"]!;
            var dismantleList = dismantle["list"]!;
            Assert.That((config.DismantleGridColumns, config.DismantleGridRows), Is.EqualTo(((int)grid["columns"]!, (int)grid["rows"]!)));
            Assert.That((config.DismantleListColumns, config.DismantleListRows), Is.EqualTo(((int)dismantleList["columns"]!, (int)dismantleList["rows"]!)));
            Assert.That(view.SlotPitch, Is.EqualTo((float)grid["pitch"]!));
            Assert.That(view.SlotPitch, Is.EqualTo((float)dismantleList["pitch"]!));
            foreach (var (scroll, template, columns, shownRows, block) in new[]
            {
                (view.DismantleScroll, view.DismantleSlotTemplate, config.DismantleGridColumns, config.DismantleGridRows, grid),
                (view.DismantleListScroll, view.DismantleListTemplate, config.DismantleListColumns, config.DismantleListRows, dismantleList),
            })
            {
                Assert.That(scroll.Step, Is.EqualTo(view.SlotPitch), scroll.name);
                Assert.That(scroll.viewport.anchoredPosition, Is.EqualTo(new Vector2((float)block["slotInset"]!, -(float)block["slotInset"]!)), scroll.name);
                Assert.That(scroll.viewport.rect.size, Is.EqualTo(new Vector2(columns, shownRows) * view.SlotPitch), $"{scroll.name}: whole slots");
                Assert.That(Place((RectTransform)scroll.verticalScrollbar.transform), Is.EqualTo(Block(block["scrollBar"]!)), scroll.name);
                Assert.That(template.transform.parent, Is.SameAs(scroll.content), scroll.name);
                Assert.That(template.gameObject.activeSelf, Is.False, scroll.name);
                var nested = scroll.content.GetComponent<Canvas>();
                Assert.That(nested != null && nested.overridePixelPerfect && !nested.pixelPerfect, Is.True, $"{scroll.name}: a nested canvas with Pixel Perfect off");
            }

            Assert.That(view.DismantleEmpty.transform.parent, Is.SameAs(view.DismantleScroll.transform));
            Assert.That(view.Dismantle.Label.text, Is.EqualTo((string)dismantle["dismantle"]!["label"]!));
            Assert.That(view.DismantleReset.Label.text, Is.EqualTo((string)dismantle["reset"]!["label"]!));
            Assert.That(view.DismantleTip.gameObject, Is.SameAs(view.Dismantle.gameObject), "the button's tooltip says why it is off");
            Assert.That(view.CrystalsLabel.text, Is.EqualTo((string)dismantle["crystals"]!["label"]!["text"]!));
            Assert.That(view.CrystalsAmount.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Right));
            Assert.That(view.CrystalsIcon.transform.parent.name, Is.EqualTo("Crystals"));
            Assert.That(view.DismantleCount.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Right));
        }

        /// <summary>
        /// The tavern window (decisions 45 to 53): the manifest's size and both tabs, Looks' page inactive until chosen; the
        /// class list of rows scrolled by whole rows; the stats, "Starts wearing:" and its lines; the
        /// drawing at the manifest's scale over the tavern's wall with the plate; the name field and its die; the editor's
        /// body buttons, pickers, a swatch template and Random look; the price; the line with its tooltip, and Hire, which
        /// says why it is off; Looks' hub list, its line, Reset and Apply.
        /// </summary>
        [Test]
        public void TavernWindow_IsShipped()
        {
            var config = Config();
            var prefab = config.WindowPrefabs.Single(window => window.Id == WindowId.Tavern).Prefab;
            var view = prefab.GetComponent<TavernView>();
            var tavern = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["tavern"]!;
            var classes = tavern["classes"]!;
            var list = classes["list"]!;
            var portrait = tavern["portrait"]!;
            var editor = tavern["editor"]!;

            Assert.That(view, Is.Not.Null);
            Assert.That(view.Frame, Is.SameAs(prefab));
            Assert.That(prefab.Title.text, Is.EqualTo((string)tavern["title"]!));
            Assert.That(((RectTransform)prefab.transform).rect.size, Is.EqualTo(new Vector2((float)tavern["w"]!, (float)tavern["h"]!)));
            Assert.That(view.TabLabels.Select(label => label.text), Is.EqualTo(tavern["tabs"]!["labels"]!.Select(label => (string)label!)));
            Assert.That(view.Tabs.Select(tab => tab.gameObject.activeSelf), Is.EqualTo(new[] { true, true }));
            Assert.That(view.HirePage.activeSelf, Is.True);
            Assert.That(view.LooksPage.activeSelf, Is.False, "its page shown when chosen");

            Assert.That(config.ClassRows, Is.EqualTo((int)list["rows"]!));
            Assert.That(view.ClassPitch, Is.EqualTo((float)list["row"]!["pitch"]!));
            Assert.That(view.ClassScroll.Step, Is.EqualTo(view.ClassPitch));
            Assert.That((view.ClassScroll.vertical, view.ClassScroll.horizontal), Is.EqualTo((true, false)));
            Assert.That(view.ClassScroll.verticalScrollbar, Is.Not.Null);
            var row = view.ClassRowTemplate;
            Assert.That(row.gameObject.activeSelf, Is.False);
            Assert.That((row.Button.Plain.name, row.Button.Chosen.name, row.Button.spriteState.highlightedSprite.name), Is.EqualTo(("row", "row_selected", "row_hover")));
            Assert.That(row.Tip.gameObject, Is.SameAs(row.gameObject), "a dimmed row says why");
            Assert.That(row.Name.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(row.NameTip.Name, Is.SameAs(row.Name));
            Assert.That(row.Icon.raycastTarget, Is.False);
            Assert.That(row.Starter.text, Is.EqualTo((string)list["row"]!["starter"]!["text"]!));

            Assert.That((view.ClassHeader.text, view.Stats.Title.text), Is.EqualTo(((string)classes["header"]!["text"]!, "Warrior, level 1")));
            Assert.That(view.Stats.Labels.Select(label => label.name), Is.EqualTo(classes["stats"]!["parts"]!.Select(part => (string)part! + "Label")), "named by the stats window's lines at Attach");
            Assert.That(view.Stats.Values.Select(value => value.horizontalAlignment), Has.All.EqualTo(HorizontalAlignmentOptions.Right));
            Assert.That(view.WearLabel.text, Is.EqualTo((string)classes["startsWearing"]!["text"]!));
            Assert.That(view.WearLines, Has.Length.EqualTo((int)classes["startsWearing"]!["items"]!["maxLines"]!));
            Assert.That(view.WearLines.Select(line => line.overflowMode), Has.All.EqualTo(TextOverflowModes.Ellipsis));

            Assert.That(view.Portrait.transform.parent.GetComponent<Image>().sprite.name, Is.EqualTo((string)portrait["sprite"]!));
            Assert.That(view.Portrait.transform.localScale, Is.EqualTo(new Vector3((float)portrait["scale"]!, (float)portrait["scale"]!, 1f)));
            Assert.That(view.Portrait.Template, Is.Not.Null);
            Assert.That(view.Plate.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Center));
            Assert.That(view.Plate.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(view.Plate.transform.parent.GetComponent<Image>().sprite.name, Is.EqualTo((string)portrait["plate"]!["sprite"]!));

            Assert.That((view.Name.Plain.name, view.Name.Focused.name), Is.EqualTo(((string)editor["name"]!["field"]!["sprites"]![0]!, (string)editor["name"]!["field"]!["sprites"]![1]!)));
            Assert.That(view.Die.image.sprite.name, Is.EqualTo((string)editor["name"]!["die"]!["sprite"]!));
            Assert.That(view.DieTip.gameObject, Is.SameAs(view.Die.gameObject));
            Assert.That(view.LookRows.BodyLabels.Select(label => label.text), Is.EqualTo(editor["body"]!["labels"]!.Select(label => (string)label!)));
            Assert.That(view.LookRows.Bodies.Select(body => (body.Plain.name, body.Chosen.name)), Has.All.EqualTo(("button", (string)editor["body"]!["chosen"]!["sprite"]!)));
            foreach (var (left, right) in new[] { (view.LookRows.HairLeft, view.LookRows.HairRight), (view.LookRows.BeardLeft, view.LookRows.BeardRight) })
            {
                Assert.That((left.image.sprite.name, right.image.sprite.name), Is.EqualTo(((string)editor["picker"]!["left"]!["sprite"]!, (string)editor["picker"]!["right"]!["sprite"]!)));
                Assert.That((left.spriteState.highlightedSprite.name, left.spriteState.pressedSprite.name, left.spriteState.disabledSprite.name), Is.EqualTo(("pick_left_hover", "pick_left_pressed", "pick_left_disabled")));
                Assert.That((right.spriteState.highlightedSprite.name, right.spriteState.pressedSprite.name, right.spriteState.disabledSprite.name), Is.EqualTo(("pick_right_hover", "pick_right_pressed", "pick_right_disabled")));
            }

            foreach (var box in new[] { view.LookRows.HairBox, view.LookRows.BeardBox })
            {
                Assert.That(box.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Center));
                Assert.That(box.transform.parent.GetComponent<Image>().sprite.name, Is.EqualTo((string)editor["picker"]!["box"]!["sprite"]!));
            }

            Assert.That(view.LookRows.BeardTip.gameObject, Is.SameAs(view.LookRows.BeardBox.transform.parent.gameObject), "the beard's box says why it is off");
            var swatch = view.LookRows.SwatchTemplate;
            Assert.That(swatch.gameObject.activeSelf, Is.False);
            Assert.That((swatch.Button.Plain.name, swatch.Button.Chosen.name, swatch.Button.spriteState.highlightedSprite.name), Is.EqualTo(("swatch", "swatch_selected", "swatch_hover")));
            Assert.That(swatch.Fill.sprite.name, Is.EqualTo((string)editor["skin"]!["fillSprite"]!));
            Assert.That(swatch.Tip.gameObject, Is.SameAs(swatch.gameObject));
            Assert.That(view.LookRows.SwatchPitch, Is.EqualTo((float)editor["skin"]!["pitch"]!));
            Assert.That(view.LookRows.RandomLook.Label.text, Is.EqualTo((string)editor["random"]!["label"]!));
            Assert.That(view.NameLabel.text, Is.EqualTo("Name"));
            Assert.That(view.LookRows.Labels.Select(label => label.text), Is.EqualTo(new[] { "Gender", "Hair", "Beard", "Skin" }));

            var price = tavern["price"]!;
            Assert.That(view.PriceLabel.text, Is.EqualTo((string)price["label"]!["text"]!));
            Assert.That(view.Free.text, Is.EqualTo((string)price["value"]!["free"]!));
            Assert.That(view.GoldIcon.sprite.name, Is.EqualTo((string)price["value"]!["gold"]!["icon"]!));
            Assert.That(view.Hire.Label.text, Is.EqualTo((string)tavern["bottom"]!["hire"]![0]!));
            Assert.That(view.HireTip.gameObject, Is.SameAs(view.Hire.gameObject), "Hire says why it is off");
            Assert.That(view.MessageTip.Name, Is.SameAs(view.Message), "the line whole in its tooltip");
            Assert.That(view.Message.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));

            // Looks (decision 53): the hub's list of rows scrolled by whole rows, each a head in a mask, a name and a class
            // line; the empty list's words; its own line, Reset and Apply; the shared editor moved up a row.
            var hub = tavern["hub"]!;
            var hubList = hub["list"]!;
            var hubRow = hubList["row"]!;
            Assert.That(view.HubHeader.text, Is.EqualTo((string)hub["header"]!["text"]!));
            Assert.That(config.TavernRows, Is.EqualTo((int)hubList["rows"]!));
            Assert.That(view.HubPitch, Is.EqualTo((float)hubRow["pitch"]!));
            Assert.That(view.HubScroll.Step, Is.EqualTo(view.HubPitch));
            Assert.That((view.HubScroll.vertical, view.HubScroll.horizontal), Is.EqualTo((true, false)));
            Assert.That(view.HubScroll.verticalScrollbar, Is.Not.Null);
            var hubTemplate = view.HubRowTemplate;
            Assert.That(hubTemplate.gameObject.activeSelf, Is.False);
            Assert.That((hubTemplate.Button.Plain.name, hubTemplate.Button.Chosen.name, hubTemplate.Button.spriteState.highlightedSprite.name), Is.EqualTo(("row", "row_selected", "row_hover")));
            Assert.That(hubTemplate.Name.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(hubTemplate.Class.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(hubTemplate.NameTip.Name, Is.SameAs(hubTemplate.Name));
            Assert.That(hubTemplate.ClassTip.Name, Is.SameAs(hubTemplate.Class));
            Assert.That(hubTemplate.Class.raycastTarget, Is.True, "the pointer finds its tooltip");
            Assert.That(hubTemplate.Head.transform.parent.GetComponent<RectMask2D>(), Is.Not.Null, "the head in a mask");
            Assert.That(hubTemplate.Head.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(hubTemplate.Head.Template, Is.Not.Null);
            Assert.That(hubTemplate.Head.GetComponentsInChildren<Graphic>(true).Select(graphic => graphic.raycastTarget), Has.All.False, "decoration");
            Assert.That(view.HubEmpty.text, Is.EqualTo((string)hubList["empty"]!["text"]!));
            Assert.That(view.HubEmpty.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Center));
            Assert.That(view.HubEmpty.gameObject.activeSelf, Is.False);
            Assert.That(new[] { view.Reset.Label.text, view.Apply.Label.text }, Is.EqualTo(tavern["bottom"]!["looks"]!.Select(label => (string)label!)));
            Assert.That(view.Dismiss.Label.text, Is.EqualTo((string)tavern["dismiss"]!["label"]!));
            Assert.That(view.DismissTip.gameObject, Is.SameAs(view.Dismiss.gameObject));
            Assert.That(view.LooksMessageTip.Name, Is.SameAs(view.LooksMessage));
            Assert.That(view.LooksMessage.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(view.LookRows.name, Is.EqualTo("Editor"));
            var rowsHire = editor["rowsHire"]!;
            var rowsLooks = editor["rowsLooks"]!;
            // Appearance has neither the name row nor the body row (Yura, 2026-12-18): the rows under them move up by both.
            Assert.That(view.LooksEditorShift, Is.EqualTo((float)rowsHire["hair"]! - (float)rowsLooks["hair"]!));
            Assert.That(((JObject)rowsLooks).Properties().Select(row => row.Name), Is.EqualTo(new[] { "hair", "beard", "skin", "random" }), "no body row");
            foreach (string part in new[] { "hair", "beard", "skin", "random" })
            {
                Assert.That((float)rowsHire[part]! - (float)rowsLooks[part]!, Is.EqualTo(view.LooksEditorShift), $"precondition: every row moves as much ({part})");
            }

            foreach (var control in prefab.GetComponentsInChildren<Selectable>(true))
            {
                Assert.That(control.navigation.mode, Is.EqualTo(UnityEngine.UI.Navigation.Mode.None), control.name);
            }
        }

        /// <summary>
        /// The hire card's two columns, one line under another: the stats from their header to the window's line, and "Starts
        /// wearing:" with its items from the look's last button to the price, over it the count of characters; the shipped classes' starting gear needs no "…".
        /// </summary>
        [Test]
        public void TavernWindow_HireCardLinesApart_ShippedGearFits()
        {
            // A line's own rect is 2 above and 2 below its 12 px.
            const float over = 2f;
            var view = Config().WindowPrefabs.Single(window => window.Id == WindowId.Tavern).Prefab.GetComponent<TavernView>();
            AssertLinesApart((RectTransform)view.Stats.Title.transform.parent, view.Stats.Labels, view.Message.rectTransform, over);
            AssertLinesApart((RectTransform)view.LookRows.RandomLook.transform, view.WearLines.Prepend(view.WearLabel).Append(view.Characters), view.PriceLabel.rectTransform, over);
            for (int i = 0; i < view.Stats.Labels.Length; i++)
            {
                Assert.That(Place(view.Stats.Values[i].rectTransform), Is.EqualTo(Place(view.Stats.Labels[i].rectTransform)), "a number beside its name");
            }

            var classes = new ShippedContent().Create().Classes;
            Assert.That(classes, Is.Not.Empty);
            Assert.That(classes.Select(shipped => shipped.StartingGear.Count), Has.All.LessThanOrEqualTo(view.WearLines.Length));
        }

        /// <param name="over">How far a line's own rect, and that of the line below, goes past its text at each side.</param>
        private void AssertLinesApart(RectTransform above, IEnumerable<TMP_Text> lines, RectTransform below, float over)
        {
            float bottom = Place(above).yMax;
            foreach (var line in lines)
            {
                var place = Place(line.rectTransform);
                Assert.That(place.yMin + over, Is.GreaterThanOrEqualTo(bottom), line.name);
                bottom = place.yMax - over;
            }

            Assert.That(Place(below).yMin + over, Is.GreaterThanOrEqualTo(bottom), below.name);
        }

        /// <summary>
        /// The tavern draws a character whole inside its backdrop whatever it holds, a shield too, and its feet on the floor. Only a
        /// weapon in the off hand may be cut: it points away from the others, and there is no room for both.
        /// </summary>
        [Test]
        public void TavernWindow_Drawing_WholeInsideTheBackdrop()
        {
            var view = Config().WindowPrefabs.Single(window => window.Id == WindowId.Tavern).Prefab.GetComponent<TavernView>();
            var drawing = (RectTransform)view.Portrait.transform;
            var place = Place(drawing);
            var backdrop = ((RectTransform)drawing.parent).rect.size;
            float scale = drawing.localScale.x;
            // Down from the backdrop's top, as the manifest counts.
            var feet = new Vector2(place.x + (scale * place.width / 2f), place.y + (scale * place.height));
            var assets = new ShippedContent().LoadCatalog().Assets;
            var appearance = assets.OfType<AppearanceAsset>().Single();
            var sprites = appearance.MaleBody.Sets.Concat(appearance.FemaleBody.Sets).SelectMany(entry => entry.Look.Idle.Frames)
                .Concat(assets.OfType<ItemAsset>().SelectMany(item => item.Look.Worn.Sets.Concat(item.Look.Over.Sets)).SelectMany(entry => entry.Clips.Idle.Frames)).ToList();

            Assert.That(sprites, Is.Not.Empty);
            foreach (var sprite in sprites)
            {
                var low = feet + (scale * PortraitUnits * new Vector2(sprite.bounds.min.x, -sprite.bounds.max.y));
                var high = feet + (scale * PortraitUnits * new Vector2(sprite.bounds.max.x, -sprite.bounds.min.y));
                Assert.That(Mathf.Min(low.x, low.y), Is.GreaterThanOrEqualTo(0f), sprite.name);
                Assert.That(high.x, Is.LessThanOrEqualTo(backdrop.x), sprite.name);
            }

            Assert.That(feet.x % 1f, Is.Zero, "the art's pixels on the canvas's");
        }

        /// <summary>
        /// Every part of the tavern window sits where the manifest's v17 tavern block puts it: the content's parts in the
        /// content rect (each page and the editor hold the content rect), the list's in the list, the drawing's on the wall;
        /// the editor's rows at Hire's rows (the view moves them up on Looks); Looks' parts, its hub list's and a row's.
        /// </summary>
        [Test]
        public void TavernWindow_PartsSitWhereTheManifestSays()
        {
            var prefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Tavern).Prefab;
            var view = prefab.GetComponent<TavernView>();
            var tavern = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["tavern"]!;
            var classes = tavern["classes"]!;
            var portrait = tavern["portrait"]!;
            var editor = tavern["editor"]!;
            var rows = editor["rowsHire"]!;
            var price = tavern["price"]!;
            var bottom = tavern["bottom"]!;
            var content = (RectTransform)prefab.transform.Find("Content");
            var page = new Rect(0f, 0f, (float)tavern["w"]! - 14f, (float)tavern["h"]! - 32f);
            AssertParts(content, new Dictionary<string, Rect>
            {
                ["Body"] = Block(tavern["body"]!),
                // Exception: the manifest's tabs w is one tab's; the container holds them side by side.
                ["Tabs"] = Row(tavern["tabs"]!, 2, (float)tavern["tabs"]!["w"]!),
                // Exceptions: each page and the shared editor hold the content rect, so their parts sit where the manifest says.
                ["Hire"] = page,
                ["Looks"] = page,
                ["Editor"] = page,
                ["Portrait"] = Block(portrait),
            });

            float labelX = (float)editor["label"]!["x"]!;
            float labelW = (float)editor["label"]!["w"]!;
            float controlX = (float)editor["control"]!["x"]!;
            float controlW = (float)editor["control"]!["w"]!;
            float lineH = (float)editor["label"]!["h"]!;
            var stats = classes["stats"]!;
            var wearing = classes["startsWearing"]!;
            var items = wearing["items"]!;
            var nameField = editor["name"]!["field"]!;
            var die = editor["name"]!["die"]!;
            var value = price["value"]!;
            float hireW = (float)bottom["buttonW"]!["hire"]!;
            var expected = new Dictionary<string, Rect>
            {
                ["ClassHeader"] = Block(classes["header"]!),
                ["ClassList"] = Block(classes["list"]!),
                ["StatsHeader"] = Block(classes["statsHeader"]!),
                ["WearLabel"] = new Rect((float)wearing["x"]!, (float)wearing["y"]! - 2f, (float)wearing["w"]!, (float)wearing["h"]! + 4f),
                ["NameLabel"] = new Rect(labelX, (float)rows["name"]!, labelW, lineH),
                ["NameField"] = new Rect((float)nameField["x"]!, (float)rows["name"]!, (float)nameField["w"]!, (float)nameField["h"]!),
                ["Die"] = new Rect((float)die["x"]!, (float)rows["name"]!, (float)die["w"]!, (float)die["h"]!),
                ["PriceLabel"] = Block(price["label"]!),
                ["Free"] = new Rect((float)value["x"]!, (float)value["y"]!, controlW, (float)value["h"]!),
                // Exceptions: the gold icon (8x8) centered in the price's line, the price after it and the gap.
                ["GoldIcon"] = new Rect((float)value["x"]!, (float)value["y"]! + 4f, 8f, 8f),
                ["Gold"] = new Rect((float)value["x"]! + 8f + (float)value["gold"]!["gap"]!, (float)value["y"]!, controlW - 12f, (float)value["h"]!),
                ["FreeLeft"] = new Rect((float)price["freeLeft"]!["x"]!, (float)price["freeLeft"]!["y"]!, controlW, (float)price["freeLeft"]!["h"]!),
                ["Characters"] = Block(tavern["characters"]!),
                ["Message"] = new Rect((float)tavern["message"]!["x"]!, (float)tavern["message"]!["y"]!, (float)tavern["message"]!["wHire"]!, (float)tavern["message"]!["h"]!),
                ["Hire"] = new Rect(page.width - (float)bottom["right"]! - hireW, (float)bottom["y"]!, hireW, (float)bottom["h"]!),
            };
            string[] parts = stats["parts"]!.Select(part => (string)part!).ToArray();
            Assert.That(parts[(int)stats["baseStats"]!], Is.EqualTo("MaxHealth"), "the first under the base stats");
            Assert.That((float)stats["groupGap"]!, Is.GreaterThan(0f));
            for (int i = 0; i < parts.Length; i++)
            {
                // Under the base stats a gap, as the stats window's.
                float gap = i < (int)stats["baseStats"]! ? 0f : (float)stats["groupGap"]!;
                var line = new Rect((float)stats["x"]!, (float)stats["y"]! - 2f + gap + i * (float)stats["pitch"]!, (float)stats["w"]!, (float)stats["h"]! + 4f);
                // Its objects are named by the manifest's part: PhysicalAttack → PhysicalAttackLabel, PhysicalAttackValue.
                string part = parts[i];
                expected[part + "Label"] = line;
                expected[part + "Value"] = line;
            }

            for (int i = 0; i < (int)items["maxLines"]!; i++)
            {
                expected[$"Wear{i}"] = new Rect((float)items["x"]!, (float)items["y"]! - 2f + i * (float)items["pitch"]!, (float)items["w"]!, (float)wearing["h"]! + 4f);
            }

            AssertParts((RectTransform)view.HirePage.transform, expected);

            var body = editor["body"]!;
            var picker = editor["picker"]!;
            var skin = editor["skin"]!;
            var random = editor["random"]!;
            var editorParts = new Dictionary<string, Rect>
            {
                ["BodyLabel"] = new Rect(labelX, (float)rows["body"]!, labelW, lineH),
                ["Male"] = new Rect(controlX, (float)rows["body"]!, (float)body["w"]!, (float)body["h"]!),
                ["Female"] = new Rect(controlX + (float)body["w"]! + (float)body["gap"]!, (float)rows["body"]!, (float)body["w"]!, (float)body["h"]!),
                ["SkinLabel"] = new Rect(labelX, (float)rows["skin"]!, labelW, lineH),
                // The template's place: the first swatch's; the others a pitch apart, made at run time.
                ["Swatch"] = new Rect(controlX, (float)rows["skin"]! + (float)skin["y"]!, (float)skin["w"]!, (float)skin["h"]!),
                ["RandomLook"] = new Rect(controlX, (float)rows["random"]!, (float)random["w"]!, (float)random["h"]!),
            };
            foreach (string pick in new[] { "Hair", "Beard" })
            {
                float y = (float)rows[pick.ToLowerInvariant()]!;
                editorParts[pick + "Label"] = new Rect(labelX, y, labelW, lineH);
                editorParts[pick + "Left"] = new Rect(controlX + (float)picker["left"]!["x"]!, y, (float)picker["left"]!["w"]!, (float)picker["left"]!["h"]!);
                editorParts[pick + "Box"] = new Rect(controlX + (float)picker["box"]!["x"]!, y, (float)picker["box"]!["w"]!, (float)picker["box"]!["h"]!);
                editorParts[pick + "Right"] = new Rect(controlX + (float)picker["right"]!["x"]!, y, (float)picker["right"]!["w"]!, (float)picker["right"]!["h"]!);
            }

            AssertParts((RectTransform)prefab.transform.Find("Content/Editor"), editorParts);
            Assert.That(Place(view.LookRows.SwatchTemplate.Fill.rectTransform), Is.EqualTo(Block(skin["fill"]!)));

            // The drawing: the unit frame, its scale times as big, where the manifest's frame is; its feet at feetY.
            var frame = portrait["frame"]!;
            float scale = (float)portrait["scale"]!;
            AssertParts((RectTransform)prefab.transform.Find("Content/Portrait"), new Dictionary<string, Rect>
            {
                ["Character"] = new Rect((float)frame["x"]!, (float)frame["y"]!, (float)frame["w"]! / scale, (float)frame["h"]! / scale),
                ["Plate"] = Block(portrait["plate"]!),
            });
            Assert.That((float)frame["y"]! + (float)frame["h"]!, Is.EqualTo((float)portrait["feetY"]!), "precondition: the frame's bottom is the feet");
            Assert.That((float)portrait["feetY"]! + (scale * DeepestSole()), Is.LessThanOrEqualTo((float)portrait["plate"]!["y"]!), "whole above the name");
            Assert.That(prefab.transform.Find("Content/Portrait").GetComponent<RectMask2D>(), Is.Not.Null, "a long weapon is cut at the backdrop's edge");

            // The list: the viewport holds the rows from the first row's corner, every pitch, rows of them.
            var list = classes["list"]!;
            var row = list["row"]!;
            AssertParts((RectTransform)view.ClassScroll.transform, new Dictionary<string, Rect>
            {
                ["Viewport"] = new Rect((float)row["x"]!, (float)row["y"]!, (float)row["w"]!, (int)list["rows"]! * (float)row["pitch"]!),
                ["Scrollbar"] = Block(list["scrollBar"]!),
            });
            var template = view.ClassRowTemplate;
            Assert.That(((RectTransform)template.transform).rect.size, Is.EqualTo(new Vector2((float)row["w"]!, (float)row["h"]!)));
            var icon = Block(row["icon"]!);
            // Exception: the 16x16 icon at 1x, centered in the manifest's icon box.
            Assert.That(Place(template.Icon.rectTransform), Is.EqualTo(new Rect(icon.center.x - 8f, icon.center.y - 8f, 16f, 16f)));
            float nameX = (float)row["name"]!["x"]!;
            float textW = (float)row["w"]! - nameX - 4f;
            Assert.That(Place(template.Name.rectTransform), Is.EqualTo(new Rect(nameX, (float)row["name"]!["y"]! - 2f, textW, (float)row["name"]!["h"]! + 4f)));
            Assert.That(Place(template.Starter.rectTransform), Is.EqualTo(new Rect(nameX, (float)row["starter"]!["y"]! - 2f, textW, (float)row["starter"]!["h"]! + 4f)));

            // Looks: its parts in the content rect, the hub list's in the list, a row's in the row.
            var hub = tavern["hub"]!;
            var hubList = hub["list"]!;
            var hubRow = hubList["row"]!;
            var message = tavern["message"]!;
            float looksW = (float)bottom["buttonW"]!["looks"]!;
            float applyX = page.width - (float)bottom["right"]! - looksW;
            AssertParts((RectTransform)view.LooksPage.transform, new Dictionary<string, Rect>
            {
                ["HubHeader"] = Block(hub["header"]!),
                ["HubList"] = Block(hubList),
                ["LooksMessage"] = new Rect((float)message["x"]!, (float)message["y"]!, (float)message["wLooks"]!, (float)message["h"]!),
                ["Reset"] = new Rect(applyX - (float)bottom["gap"]! - looksW, (float)bottom["y"]!, looksW, (float)bottom["h"]!),
                ["Apply"] = new Rect(applyX, (float)bottom["y"]!, looksW, (float)bottom["h"]!),
                ["Dismiss"] = Block(tavern["dismiss"]!),
            });
            var empty = hubList["empty"]!;
            AssertParts((RectTransform)view.HubScroll.transform, new Dictionary<string, Rect>
            {
                ["Viewport"] = new Rect((float)hubRow["x"]!, (float)hubRow["y"]!, (float)hubRow["w"]!, (int)hubList["rows"]! * (float)hubRow["pitch"]!),
                ["Scrollbar"] = Block(hubList["scrollBar"]!),
                // Exception: the empty list's words in the list's box left of the scroll bar, a text line's height.
                ["Empty"] = TextLine(empty),
            });
            var hubTemplate = view.HubRowTemplate;
            Assert.That(((RectTransform)hubTemplate.transform).rect.size, Is.EqualTo(new Vector2((float)hubRow["w"]!, (float)hubRow["h"]!)));
            float hubNameX = (float)hubRow["name"]!["x"]!;
            float hubTextW = (float)hubRow["w"]! - hubNameX - 4f;
            AssertParts((RectTransform)hubTemplate.transform, new Dictionary<string, Rect>
            {
                ["Head"] = Block(hubRow["head"]!),
                ["Name"] = new Rect(hubNameX, (float)hubRow["name"]!["y"]! - 2f, hubTextW, (float)hubRow["name"]!["h"]! + 4f),
                ["Class"] = new Rect(hubNameX, (float)hubRow["class"]!["y"]! - 2f, hubTextW, (float)hubRow["class"]!["h"]! + 4f),
            });
            // The unit frame at scale 1 with the crop's corner at the mask's: the head shows.
            var crop = hubRow["head"]!["crop"]!;
            Assert.That(Place((RectTransform)hubTemplate.Head.transform), Is.EqualTo(new Rect(-(float)crop[0]!, -(float)crop[1]!, (float)frame["w"]! / scale, (float)frame["h"]! / scale)));
        }

        /// <summary>
        /// The main menu (manifest menu): the frame of its buttons in the middle and the game's name over it, the slots' frame
        /// in the middle, and in a slot's row its texts and its two buttons.
        /// </summary>
        [Test]
        public void Menu_IsShipped_PartsWhereManifestSays()
        {
            var view = Config().MenuPrefab;
            var menu = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["menu"]!;
            var main = menu["main"]!;
            var slots = menu["slots"]!;
            var middle = new Vector2(0.5f, 0.5f);

            foreach (var (frame, block) in new[] { (view.Main, main), (view.Slots, slots), ((RectTransform)view.Credits.transform, menu["credits"]!) })
            {
                Assert.That((frame.anchorMin, frame.anchorMax, frame.pivot, frame.anchoredPosition), Is.EqualTo((middle, middle, middle, Vector2.zero)), frame.name);
                Assert.That(frame.rect.size, Is.EqualTo(new Vector2((float)block["w"]!, (float)block["h"]!)), frame.name);
                Assert.That(frame.GetComponent<Image>().sprite.name, Is.EqualTo("window"), frame.name);
            }

            var buttons = new[] { view.Continue, view.NewGame, view.Settings, view.CreditsButton, view.Exit };
            Assert.That(buttons.Select(button => button.Label.text), Is.EqualTo(main["buttons"]!["labels"]!.Select(label => (string)label!)));
            for (int i = 0; i < buttons.Length; i++)
            {
                Assert.That(Place((RectTransform)buttons[i].transform), Is.EqualTo(new Rect((float)main["buttons"]!["x"]!, (float)main["buttons"]!["y"]! + i * (float)main["buttons"]!["pitch"]!, (float)main["buttons"]!["w"]!, (float)main["buttons"]!["h"]!)), buttons[i].name);
            }

            Assert.That((view.Title.text, view.Title.fontSize), Is.EqualTo(((string)menu["title"]!["label"]!, Config().TextSize * (float)menu["title"]!["scale"]!)));
            var title = view.Title.rectTransform;
            Assert.That((title.anchorMin, title.anchorMax, title.pivot), Is.EqualTo((middle, middle, middle)));
            Assert.That((title.anchoredPosition, title.sizeDelta), Is.EqualTo((new Vector2(0f, (float)menu["title"]!["up"]!), new Vector2((float)menu["title"]!["w"]!, (float)menu["title"]!["h"]!))));
            var row = slots["row"]!;
            Assert.That(view.RowTemplate.gameObject.activeSelf, Is.False);
            Assert.That(Place((RectTransform)view.RowTemplate.transform), Is.EqualTo(Block(slots["row"]!)));
            Assert.That(view.RowPitch, Is.EqualTo((float)row["pitch"]!));
            Assert.That(Place((RectTransform)view.RowTemplate.Continue.transform), Is.EqualTo(Block(row["continue"]!)));
            Assert.That(Place((RectTransform)view.RowTemplate.NewGame.transform), Is.EqualTo(Block(row["newGame"]!)));
            Assert.That(Place((RectTransform)view.Back.transform), Is.EqualTo(Block(slots["back"]!)));
        }

        /// <summary>A new game's creation screen (manifest newGame): every part of its frame, of a card and of the drawing; the editor's rows are the tavern's, moved.</summary>
        [Test]
        public void NewGame_IsShipped_PartsWhereManifestSays()
        {
            var view = Config().NewGamePrefab;
            var tavernPrefab = Config().WindowPrefabs.Single(window => window.Id == WindowId.Tavern).Prefab;
            var tavern = tavernPrefab.GetComponent<TavernView>();
            var manifest = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["newGame"]!;
            var classes = manifest["classes"]!;
            var card = classes["card"]!;
            var stats = classes["stats"]!;
            var portrait = manifest["portrait"]!;
            var editor = manifest["editor"]!;
            var bottom = manifest["bottom"]!;
            var moved = new Vector2((float)editor["x"]!, (float)editor["y"]!);
            // Centered in the window's title band, as a window's title, which leaves room for a close button on both sides.
            var window = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["window"]!;
            float titleX = (float)window["close"]!["right"]! + 2f;

            var root = (RectTransform)view.transform;
            Assert.That((root.anchorMin, root.anchorMax, root.sizeDelta), Is.EqualTo((Vector2.zero, Vector2.one, Vector2.zero)), "over the whole screen");
            Assert.That((view.Frame.anchorMin, view.Frame.anchorMax, view.Frame.pivot), Is.EqualTo((Vector2.zero, Vector2.zero, Vector2.zero)), "placed by the view");
            Assert.That(view.Frame.rect.size, Is.EqualTo(new Vector2((float)manifest["w"]!, (float)manifest["h"]!)));
            Assert.That(view.Frame.GetComponent<Image>().sprite.name, Is.EqualTo((string)manifest["sprite"]!));

            var expected = new Dictionary<string, Rect>
            {
                ["Title"] = new Rect(titleX, (float)window["titleBand"]!["y"]! - 2f, (float)manifest["w"]! - (2f * titleX), (float)window["titleBand"]!["h"]! + 4f),
                ["ClassHeader"] = Block(classes["header"]!),
                ["Card"] = Block(card),
                ["StatsHeader"] = Block(classes["statsHeader"]!),
                ["Portrait"] = Block(portrait),
                ["NameLabel"] = Moved(Place(tavern.NameLabel.rectTransform), moved),
                ["NameField"] = Moved(Place((RectTransform)tavern.Name.transform), moved),
                ["Die"] = Moved(Place((RectTransform)tavern.Die.transform), moved),
                ["Editor"] = Moved(Place((RectTransform)tavern.LookRows.transform), moved),
                ["Back"] = Block(bottom["back"]!),
                ["Message"] = Block(bottom["message"]!),
                ["Begin"] = Block(bottom["begin"]!),
            };
            string[] parts = stats["parts"]!.Select(part => (string)part!).ToArray();
            int baseStats = (int)stats["baseStats"]!;
            for (int i = 0; i < parts.Length; i++)
            {
                bool isBase = i < baseStats;
                var line = new Rect((float)stats[isBase ? "x" : "secondX"]!, (float)stats["y"]! + ((isBase ? i : i - baseStats) * (float)stats["pitch"]!), (float)stats["w"]!, (float)stats["h"]!);
                expected[parts[i] + "Label"] = line;
                expected[parts[i] + "Value"] = line;
            }

            AssertParts(view.Frame, expected);
            Assert.That(view.Stats.Labels.Select(label => label.name), Is.EqualTo(parts.Select(part => part + "Label")));
            Assert.That(view.Stats.Values.Select(value => value.name), Is.EqualTo(parts.Select(part => part + "Value")));

            var lines = card["lines"]!;
            var skills = card["skills"]!;
            var cardParts = new Dictionary<string, Rect>
            {
                ["Icon"] = Block(card["icon"]!),
                ["Name"] = Block(card["name"]!),
                ["Skill"] = Block(skills),
            };
            for (int i = 0; i < (int)lines["count"]!; i++)
            {
                cardParts[$"Line{i}"] = new Rect((float)lines["x"]!, (float)lines["y"]! + (i * (float)lines["pitch"]!), (float)lines["w"]!, (float)lines["h"]!);
            }

            AssertParts((RectTransform)view.CardTemplate.transform, cardParts);
            Assert.That(view.CardTemplate.Lines, Has.Length.EqualTo((int)lines["count"]!));
            Assert.That((view.CardPitch, view.CardTemplate.SkillPitch), Is.EqualTo(((float)card["pitch"]!, (float)skills["pitch"]!)));
            Assert.That((float)card["y"]! + ((int)card["count"]! * (float)card["pitch"]!), Is.LessThanOrEqualTo((float)classes["statsHeader"]!["y"]!), "the cards end over the numbers");
            int starters = new ShippedContent().LoadCatalog().Assets.OfType<ClassAsset>().Count(asset => asset.IsStarter);
            Assert.That((int)card["count"]!, Is.EqualTo(starters), "a card for every shipped starter class");

            var frame = portrait["frame"]!;
            float scale = (float)portrait["scale"]!;
            AssertParts((RectTransform)view.Portrait.transform.parent, new Dictionary<string, Rect>
            {
                ["Character"] = new Rect((float)frame["x"]!, (float)frame["y"]!, (float)frame["w"]! / scale, (float)frame["h"]! / scale),
                ["Plate"] = Block(portrait["plate"]!),
            });
            Assert.That(view.Portrait.transform.localScale, Is.EqualTo(new Vector3(scale, scale, 1f)));
            Assert.That((view.Title.text, view.ClassHeader.text, view.Back.Label.text, view.Begin.Label.text), Is.EqualTo(((string)manifest["title"]!, (string)classes["header"]!["text"]!, (string)bottom["back"]!["label"]!, (string)bottom["begin"]!["label"]!)));
        }

        /// <summary>In the tavern and on the creation screen the chosen gender has the golden frame of the chosen skin tone, the other one hasn't.</summary>
        [Test]
        public void LookRows_ChosenGender_FramedAsTheChosenSkin()
        {
            var tavern = Config().WindowPrefabs.Single(window => window.Id == WindowId.Tavern).Prefab.GetComponent<TavernView>();
            foreach (var rows in new[] { tavern.LookRows, Config().NewGamePrefab.LookRows })
            {
                var gold = FrameColor(rows.SwatchTemplate.Button.Chosen);
                Assert.That(gold, Is.Not.EqualTo(FrameColor(rows.SwatchTemplate.Button.Plain)), "precondition");
                Assert.That(rows.Bodies.Select(body => FrameColor(body.Chosen)), Has.All.EqualTo(gold), rows.name);
                Assert.That(rows.Bodies.Select(body => FrameColor(body.Plain)), Has.None.EqualTo(gold), rows.name);
            }
        }

        /// <summary>The color of a sprite's frame, one pixel in from its left edge at half its height; from its file, since the import isn't readable.</summary>
        private Color32 FrameColor(Sprite sprite)
        {
            var picture = new Texture2D(1, 1);
            try
            {
                Assert.That(picture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite))), Is.True, sprite.name);
                return picture.GetPixel(1, picture.height / 2);
            }
            finally
            {
                Object.DestroyImmediate(picture);
            }
        }

        /// <summary>At twice the size every body and what the starter classes wear stay whole inside the drawing's panel.</summary>
        [Test]
        public void NewGame_Drawing_StarterClassesWhole()
        {
            var view = Config().NewGamePrefab;
            var drawing = (RectTransform)view.Portrait.transform;
            var place = Place(drawing);
            var panel = ((RectTransform)drawing.parent).rect.size;
            float scale = drawing.localScale.x;
            var feet = new Vector2(place.x + (scale * place.width / 2f), place.y + (scale * place.height));
            var assets = new ShippedContent().LoadCatalog().Assets;
            var appearance = assets.OfType<AppearanceAsset>().Single();
            var gear = assets.OfType<ClassAsset>().Where(asset => asset.IsStarter).SelectMany(asset => asset.StartingGear).Distinct().ToList();
            var sprites = appearance.MaleBody.Sets.Concat(appearance.FemaleBody.Sets).SelectMany(entry => entry.Look.Idle.Frames)
                .Concat(gear.SelectMany(item => item.Look.Worn.Sets.Concat(item.Look.Over.Sets)).SelectMany(entry => entry.Clips.Idle.Frames)).ToList();

            Assert.That(gear, Is.Not.Empty);
            foreach (var sprite in sprites)
            {
                var low = feet + (scale * PortraitUnits * new Vector2(sprite.bounds.min.x, -sprite.bounds.max.y));
                var high = feet + (scale * PortraitUnits * new Vector2(sprite.bounds.max.x, -sprite.bounds.min.y));
                Assert.That(Mathf.Min(low.x, low.y), Is.GreaterThanOrEqualTo(0f), sprite.name);
                Assert.That(high.x, Is.LessThanOrEqualTo(panel.x), sprite.name);
            }

            Assert.That(feet.y + (scale * DeepestSole()), Is.LessThanOrEqualTo(Place((RectTransform)view.Plate.transform.parent).y), "whole above the name");
            Assert.That(feet.x % 1f, Is.Zero, "the art's pixels on the canvas's");
        }

        /// <summary>The main menu's credits (manifest menu.credits): the scrolled list with its bar, and a row's texts and links.</summary>
        [Test]
        public void MenuCredits_IsShipped_PartsWhereManifestSays()
        {
            var view = Config().MenuPrefab.Credits;
            var credits = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["menu"]!["credits"]!;
            var row = credits["row"]!;
            var template = view.RowTemplate;

            Assert.That(view.Title.text, Is.EqualTo((string)credits["title"]!));
            Assert.That(Place((RectTransform)view.List.transform), Is.EqualTo(Block(credits["list"]!)));
            Assert.That(Place((RectTransform)view.List.verticalScrollbar.transform), Is.EqualTo(Block(credits["scrollBar"]!)));
            Assert.That((view.List.vertical, view.List.horizontal, view.List.verticalScrollbarVisibility), Is.EqualTo((true, false, ScrollRect.ScrollbarVisibility.AutoHide)));
            Assert.That(Place((RectTransform)view.Back.transform), Is.EqualTo(Block(credits["back"]!)));
            Assert.That(template.gameObject.activeSelf, Is.False);
            Assert.That(Place((RectTransform)template.transform), Is.EqualTo(new Rect(0f, 0f, (float)row["w"]!, (float)row["h"]!)));
            Assert.That((view.RowGap, template.ChangesBottom), Is.EqualTo(((float)row["gap"]!, (float)row["changes"]!["bottom"]!)));
            Assert.That(template.GetComponent<Image>().sprite.name, Is.EqualTo((string)row["sprite"]!));
            Assert.That(Place((RectTransform)template.Tip.transform).position, Is.EqualTo(Vector2.zero), "around the title and the author, in the row's own places");
            Assert.That((template.Title.transform.parent, template.Author.transform.parent), Is.EqualTo((template.Tip.transform, template.Tip.transform)));
            Assert.That(Place(template.Title.rectTransform), Is.EqualTo(Block(row["title"]!)));
            Assert.That(Place(template.Author.rectTransform), Is.EqualTo(Block(row["author"]!)));
            Assert.That(Place((RectTransform)template.License.transform), Is.EqualTo(Block(row["license"]!)));
            Assert.That(Place((RectTransform)template.Source.transform), Is.EqualTo(Block(row["source"]!)));
            Assert.That(template.Source.Label.text, Is.EqualTo((string)row["source"]!["label"]!));
            var changes = Place(template.Changes.rectTransform);
            Assert.That((changes.position, changes.width), Is.EqualTo((new Vector2((float)row["changes"]!["x"]!, (float)row["changes"]!["y"]!), (float)row["changes"]!["w"]!)));
        }

        /// <summary>
        /// The settings window (decisions 60 to 62): the manifest's size and title, its category row, the panel with its
        /// title, its scrolled lines and its scroll bar, Reset to defaults and the two ways out where the v18 settings block puts
        /// them; one inactive template per line kind and the section header's, each part of a line where the block's line
        /// says; the switch's six looks.
        /// </summary>
        [Test]
        public void SettingsWindow_IsShipped_PartsWhereManifestSays()
        {
            var config = Config();
            var prefab = config.WindowPrefabs.Single(window => window.Id == WindowId.Settings).Prefab;
            var view = prefab.GetComponent<SettingsView>();
            var settings = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["settings"]!;
            var colors = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["colors"]!["text"]!;

            Assert.That(view, Is.Not.Null);
            Assert.That(view.Frame, Is.SameAs(prefab));
            Assert.That(((RectTransform)prefab.transform).rect.size, Is.EqualTo(new Vector2((float)settings["w"]!, (float)settings["h"]!)));
            Assert.That(((RectTransform)prefab.transform).anchorMin, Is.EqualTo(new Vector2(0.5f, 0.5f)), "first in the middle of the screen");
            var chosen = colors["chosen"]!.Select(value => (int)value!).ToArray();
            Assert.That((Color32)config.ChosenColor, Is.EqualTo(new Color32((byte)chosen[0], (byte)chosen[1], (byte)chosen[2], 255)));
            var categories = settings["categories"]!;
            var panel = settings["panel"]!;
            var bottom = settings["bottom"]!;
            var content = (RectTransform)prefab.transform.Find("Content");
            float contentWidth = (float)settings["w"]! - 14f;
            AssertParts(content, new Dictionary<string, Rect>
            {
                ["Categories"] = new Rect((float)categories["x"]!, (float)categories["y"]!, (float)categories["w"]!, (float)panel["h"]!),
                ["Panel"] = Block(panel),
                ["Reset"] = new Rect((float)bottom["reset"]!["x"]!, (float)bottom["y"]!, (float)bottom["reset"]!["w"]!, (float)bottom["h"]!),
                ["Leave"] = new Rect((float)bottom["leave"]!["x"]!, (float)bottom["y"]!, (float)bottom["leave"]!["w"]!, (float)bottom["h"]!),
                ["Quit"] = new Rect(contentWidth - (float)bottom["quit"]!["right"]! - (float)bottom["quit"]!["w"]!, (float)bottom["y"]!, (float)bottom["quit"]!["w"]!, (float)bottom["h"]!),
            });
            Assert.That((view.Reset.Label.text, view.Leave.Label.text, view.Quit.Label.text), Is.EqualTo(((string)bottom["reset"]!["label"]!, (string)bottom["leave"]!["label"]!, (string)bottom["quit"]!["label"]!)));

            var title = panel["title"]!;
            AssertParts((RectTransform)content.Find("Panel"), new Dictionary<string, Rect>
            {
                ["Title"] = new Rect((float)title["x"]!, (float)title["y"]! - 2f, (float)panel["w"]! - 2f * (float)title["x"]!, (float)title["h"]! + 4f),
                ["Lines"] = Block(panel["lines"]!),
                ["Scrollbar"] = Block(panel["scrollBar"]!),
            });
            Assert.That(view.Title.transform.parent, Is.SameAs(content.Find("Panel")));
            Assert.That(view.Lines.verticalScrollbarVisibility, Is.EqualTo(ScrollRect.ScrollbarVisibility.AutoHide), "shown only while a category is taller");
            Assert.That((view.Lines.vertical, view.Lines.horizontal), Is.EqualTo((true, false)));

            var row = (RectTransform)view.CategoryTemplate.transform;
            Assert.That(row.gameObject.activeSelf, Is.False);
            Assert.That(Place(row), Is.EqualTo(new Rect(0f, 0f, (float)categories["w"]!, (float)categories["h"]!)));
            Assert.That(view.CategoryPitch, Is.EqualTo((float)categories["pitch"]!));
            Assert.That(new[] { view.CategoryTemplate.Plain.name, view.CategoryTemplate.spriteState.highlightedSprite.name, view.CategoryTemplate.Chosen.name }, Is.EqualTo(categories["sprites"]!.Select(name => (string)name!)));
            var rowLabel = view.CategoryTemplate.GetComponentInChildren<TMP_Text>(true);
            Assert.That(Place(rowLabel.rectTransform), Is.EqualTo(new Rect((float)categories["label"]!["x"]!, 0f, (float)categories["w"]! - (float)categories["label"]!["x"]!, (float)categories["label"]!["h"]!)));
            Assert.That(view.Pointer.sprite.name, Is.EqualTo((string)categories["pointer"]!["sprite"]!));
            Assert.That(Place(view.Pointer.rectTransform).position, Is.EqualTo(new Vector2((float)categories["pointer"]!["x"]!, (float)categories["pointer"]!["y"]!)));
            Assert.That(view.Pointer.raycastTarget, Is.False);

            var section = settings["section"]!;
            var header = section["header"]!;
            Assert.That(view.HeaderTemplate.gameObject.activeSelf, Is.False);
            Assert.That(Place(view.HeaderTemplate), Is.EqualTo(new Rect((float)header["x"]!, 0f, (float)header["w"]!, (float)header["h"]!)));
            Assert.That(view.HeaderTemplate.GetComponent<Image>().sprite.name, Is.EqualTo((string)header["sprite"]!));
            var headerLabel = view.HeaderTemplate.GetComponentInChildren<TMP_Text>(true);
            Assert.That(Place(headerLabel.rectTransform), Is.EqualTo(new Rect((float)header["label"]!["x"]!, (float)header["label"]!["y"]! - 2f, (float)header["w"]! - 2f * (float)header["label"]!["x"]!, (float)header["label"]!["h"]! + 4f)));
            Assert.That((view.SectionFirst, view.SectionGap), Is.EqualTo(((float)section["first"]!, (float)section["gap"]!)));

            var line = settings["line"]!;
            float lineWidth = (float)panel["lines"]!["w"]!;
            Assert.That(view.LinePitch, Is.EqualTo((float)line["pitch"]!));
            Assert.That(view.Lines.Step, Is.EqualTo(view.LinePitch), "scrolled by whole lines");
            foreach (var template in new[] { view.SwitchTemplate, view.ChoiceTemplate, view.StepperTemplate, view.NoteTemplate })
            {
                Assert.That(template.gameObject.activeSelf, Is.False, template.name);
                Assert.That(Place((RectTransform)template.transform), Is.EqualTo(new Rect(0f, 0f, lineWidth, (float)line["h"]!)), template.name);
                Assert.That(template.GetComponent<Image>().raycastTarget, Is.True, $"{template.name}: the row takes the pointer for its tooltip");
                Assert.That(template.Tip.gameObject, Is.SameAs(template.gameObject), template.name);
                Assert.That(template.Label.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis), template.name);
            }

            var box = line["switch"]!["box"]!;
            var toggle = view.SwitchTemplate.Switch!;
            Assert.That(Place((RectTransform)toggle.transform).position, Is.EqualTo(new Vector2((float)box["x"]!, 0f)));
            Assert.That(Place(toggle.image.rectTransform), Is.EqualTo(new Rect(0f, (float)box["y"]!, (float)box["w"]!, (float)box["h"]!)));
            Assert.That(view.SwitchTemplate.Label.transform.parent, Is.SameAs(toggle.transform), "the label is part of the switch");
            Assert.That(Place(view.SwitchTemplate.Label.rectTransform).x + (float)box["x"]!, Is.EqualTo((float)line["switch"]!["label"]!["x"]!));
            Assert.That(new[] { toggle.Off, toggle.OffHover, toggle.OffDisabled, toggle.On, toggle.OnHover, toggle.OnDisabled }.Select(sprite => sprite.name), Is.EqualTo(box["sprites"]!.Select(name => (string)name!)));
            Assert.That(toggle.transition, Is.EqualTo(Selectable.Transition.SpriteSwap));

            var choice = line["choice"]!;
            Assert.That(view.ChoiceTemplate.Choices.Count, Is.EqualTo((int)choice["max"]!));
            Assert.That((view.ChoiceWidth, view.ChoiceWideWidth, view.ChoiceGap), Is.EqualTo(((float)choice["w"]!, (float)choice["wideW"]!, (float)choice["gap"]!)));
            var last = (RectTransform)view.ChoiceTemplate.Choices[view.ChoiceTemplate.Choices.Count - 1].transform;
            Assert.That(Place(last), Is.EqualTo(new Rect(lineWidth - (float)choice["right"]! - (float)choice["w"]!, 0f, (float)choice["w"]!, (float)choice["h"]!)));
            Assert.That(view.ChoiceTemplate.Choices.Select(button => (button.Plain.name, button.Chosen.name)), Has.All.EqualTo(((string)choice["sprites"]![0]!, (string)choice["chosen"]!["sprite"]!)));
            Assert.That(Place(view.ChoiceTemplate.Label.rectTransform).x, Is.EqualTo((float)line["label"]!["x"]!));

            var stepper = line["stepper"]!;
            float stepperX = lineWidth - (float)stepper["right"]! - (float)stepper["w"]!;
            var stepperView = view.StepperTemplate;
            Assert.That(Place((RectTransform)stepperView.Left!.transform), Is.EqualTo(new Rect(stepperX + (float)stepper["left"]!["x"]!, 0f, (float)stepper["left"]!["w"]!, (float)stepper["h"]!)));
            Assert.That(Place((RectTransform)stepperView.Right!.transform), Is.EqualTo(new Rect(stepperX + (float)stepper["rightArrow"]!["x"]!, 0f, (float)stepper["rightArrow"]!["w"]!, (float)stepper["h"]!)));
            Assert.That(Place((RectTransform)stepperView.Value!.transform.parent), Is.EqualTo(new Rect(stepperX + (float)stepper["box"]!["x"]!, 0f, (float)stepper["box"]!["w"]!, (float)stepper["h"]!)));
            Assert.That(stepperView.Value.transform.parent.GetComponent<Image>().sprite.name, Is.EqualTo((string)stepper["box"]!["sprite"]!));
            Assert.That(stepperView.Value.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Center));
            Assert.That(new[] { stepperView.Left.image.sprite.name, stepperView.Right.image.sprite.name }, Is.EqualTo(new[] { (string)stepper["left"]!["sprite"]!, (string)stepper["rightArrow"]!["sprite"]! }));
            Assert.That(Place(view.NoteTemplate.Label.rectTransform).x, Is.EqualTo((float)line["note"]!["x"]!));
            Assert.That(prefab.GetComponentsInChildren<TMP_Text>(true).Select(text => text.richText), Has.All.False);
        }

        /// <summary>
        /// The dev tools' window, whose prefab only their config names: the left column's controls, the speeds and the
        /// rejected commands where the v19 debug block puts them, with its words.
        /// </summary>
        [Test]
        public void DebugWindow_PartsWhereManifestSays()
        {
            var prefab = DevTools().DebugWindowPrefab;
            var view = prefab.GetComponent<DebugView>();
            var debug = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["debug"]!;
            var left = debug["left"]!;
            var right = debug["right"]!;

            Assert.That(Config().WindowPrefabs.Select(window => window.Id), Has.No.Member(WindowId.Debug), "a release build doesn't have it");
            Assert.That(view, Is.Not.Null);
            Assert.That(view.Frame, Is.SameAs(prefab));
            Assert.That(prefab.Rect.rect.size, Is.EqualTo(new Vector2((float)debug["w"]!, (float)debug["h"]!)));
            Assert.That(prefab.Title.text, Is.EqualTo((string)debug["title"]!));
            var content = prefab.Content;
            Assert.That(content.rect.size, Is.EqualTo(new Vector2((float)right["x"]! + (float)right["w"]!, (float)left["h"]!)));
            AssertParts(content, new Dictionary<string, Rect> { ["World"] = Block(left), ["Character"] = Block(right) });
            Assert.That(view.Character, Is.SameAs(content.Find("Character")));

            var speed = left["speed"]!;
            var buttons = speed["buttons"]!;
            var gold = left["gold"]!;
            var rejections = left["rejections"]!;
            var column = (RectTransform)content.Find("World");
            var expected = new Dictionary<string, Rect>
            {
                ["Status"] = TextLine(left["status"]!),
                ["QuickStart"] = Block(left["quickStart"]!),
                ["Training"] = Block(left["training"]!),
                ["SpeedLabel"] = LabelOf(speed["label"]!, buttons),
                ["GoldLabel"] = LabelOf(gold["label"]!, gold["field"]!),
                ["Gold"] = Block(gold["field"]!),
                ["AddGold"] = Block(gold["button"]!),
                ["Kill"] = Block(left["kill"]!),
                ["Heal"] = Block(left["heal"]!),
                ["RejectionsHeader"] = Block(rejections["header"]!),
                ["Rejections"] = Block(rejections["panel"]!),
            };
            for (int i = 0; i < view.Speeds.Length; i++)
            {
                var place = Block(buttons);
                place.x += i * (float)buttons["pitch"]!;
                expected[view.Speeds[i].name] = place;
                Assert.That((view.Speeds[i].Plain.name, view.Speeds[i].Chosen.name), Is.EqualTo(((string)buttons["sprites"]![0]!, (string)buttons["chosen"]!["sprite"]!)));
                Assert.That(view.SpeedLabels[i].transform.parent, Is.SameAs(view.Speeds[i].transform));
            }

            AssertParts(column, expected);
            Assert.That(view.Speeds, Has.Length.EqualTo(DevTools().Speeds.Length), "a button for each shipped speed");
            Assert.That(new[] { view.QuickStart.Label.text, view.Training.Label.text, view.AddGold.Label.text, view.Kill.Label.text, view.Heal.Label.text }, Is.EqualTo(new[] { (string)left["quickStart"]!["label"]!, (string)left["training"]!["label"]!, (string)gold["button"]!["label"]!, (string)left["kill"]!["label"]!, (string)left["heal"]!["label"]! }));
            Assert.That((view.Gold.Plain.name, view.Gold.Focused.name), Is.EqualTo(((string)gold["field"]!["sprites"]![0]!, (string)gold["field"]!["sprites"]![1]!)));

            var header = column.Find("RejectionsHeader");
            Assert.That(header.GetComponent<Image>().sprite.name, Is.EqualTo((string)rejections["header"]!["sprite"]!));
            Assert.That(header.GetComponentInChildren<TMP_Text>().text, Is.EqualTo((string)rejections["header"]!["text"]!));
            Assert.That(header.GetComponentInChildren<TMP_Text>().color, Is.EqualTo(Config().HotkeyColor));
            var panel = (RectTransform)column.Find("Rejections");
            Assert.That(panel.GetComponent<Image>().sprite.name, Is.EqualTo((string)rejections["panel"]!["sprite"]!));
            Assert.That(view.Rejections, Has.Length.EqualTo((int)rejections["rows"]!));
            var rows = new Dictionary<string, Rect> { ["None"] = TextLine(rejections["empty"]!) };
            for (int i = 0; i < view.Rejections.Length; i++)
            {
                var row = rejections["row"]!;
                var place = TextLine(row);
                place.y += i * (float)row["pitch"]!;
                rows[view.Rejections[i].name] = place;
                Assert.That(view.Rejections[i].Text.raycastPadding, Is.EqualTo(new Vector4(0f, 2f, 0f, 2f)), "the pointer is over one line at a time");
                Assert.That(view.Rejections[i].Text.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            }

            AssertParts(panel, rows);
            Assert.That(view.NoRejections.text, Is.EqualTo((string)rejections["empty"]!["text"]!));
            Assert.That(view.NoRejections.color, Is.EqualTo(Config().DisabledTextColor));
            Assert.That(prefab.GetComponentsInChildren<Selectable>(true).Select(control => control.navigation.mode), Has.All.EqualTo(UnityEngine.UI.Navigation.Mode.None));
        }

        /// <summary>The Debug window's right column, the selected character's, as the v19 debug block lays it out: the shop's filter tabs and search, its slots and bars.</summary>
        [Test]
        public void DebugWindow_CharacterPartsWhereManifestSays()
        {
            var view = DevTools().DebugWindowPrefab.GetComponent<DebugView>();
            var config = Config();
            var manifest = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"));
            var right = manifest["debug"]!["right"]!;
            var xp = right["giveXp"]!;
            var count = right["count"]!;
            var grid = right["grid"]!;
            var bag = right["bag"]!;
            var tabs = manifest["shop"]!["filter"]!;
            var classLevel = right["classLevel"]!;
            float classWidth = (float)classLevel["w"]!;
            AssertParts(view.Character, new Dictionary<string, Rect>
            {
                ["Name"] = TextLine(right["name"]!),
                // The manifest measures it from the column's right edge.
                ["ClassLevel"] = new Rect((float)right["w"]! - (float)classLevel["right"]! - classWidth, (float)classLevel["y"]! - 2f, classWidth, (float)classLevel["h"]! + 4f),
                ["Xp"] = TextLine(right["xp"]!),
                ["Health"] = TextLine(right["hp"]!),
                ["Mana"] = TextLine(right["mp"]!),
                ["Nobody"] = TextLine(right["empty"]!),
                ["XpLabel"] = LabelOf(xp["label"]!, xp["field"]!),
                ["XpAmount"] = Block(xp["field"]!),
                ["AddXp"] = Block(xp["add"]!),
                ["NextLevel"] = Block(xp["next"]!),
                ["FilterRow"] = new Rect((float)right["filter"]!["x"]!, (float)right["filter"]!["y"]!, (tabs["categories"]!.Count() - 1) * (float)tabs["pitch"]! + (float)tabs["w"]!, (float)tabs["h"]!),
                ["Search"] = Block(right["search"]!),
                ["CountLabel"] = LabelOf(count["label"]!, count["field"]!),
                ["Count"] = Block(count["field"]!),
                ["Grid"] = Block(grid),
                ["BagHeader"] = Block(bag["header"]!),
                ["Bag"] = Block(bag["panel"]!),
            });
            Assert.That(new[] { view.AddXp.Label.text, view.NextLevel.Label.text, view.NoCharacter.text, view.Search.Hint.text }, Is.EqualTo(new[] { (string)xp["add"]!["label"]!, (string)xp["next"]!["label"]!, (string)right["empty"]!["text"]!, "Search" }));
            Assert.That(new[] { view.CharacterName.color, view.ClassLevel.color, view.Xp.color, view.Health.color, view.Mana.color, view.NoCharacter.color, view.NoItems.color, view.NoBag.color }, Is.EqualTo(new[] { config.TitleColor, config.HotkeyColor, config.DigitColor, config.DigitColor, config.DigitColor, config.DisabledTextColor, config.DisabledTextColor, config.DisabledTextColor }));
            Assert.That(view.ClassLevel.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Right));
            Assert.That(new[] { view.CharacterName.overflowMode, view.ClassLevel.overflowMode, view.BagTemplate.Text.overflowMode }, Has.All.EqualTo(TextOverflowModes.Ellipsis));

            var parts = new Dictionary<string, Rect>();
            for (int i = 0; i < view.Filters.Length; i++)
            {
                parts[view.Filters[i].name] = new Rect(i * (float)tabs["pitch"]!, 0f, (float)tabs["w"]!, (float)tabs["h"]!);
            }

            parts[view.FilterLabel.name] = TextLine(right["filter"]!["label"]!);
            AssertParts((RectTransform)view.Character.Find("FilterRow"), parts);
            Assert.That(view.FilterNames, Is.EqualTo(tabs["categories"]!.Select(category => (string)category["name"]!)));
            Assert.That(view.FilterGlyphs.Select(glyph => glyph.sprite.name), Is.EqualTo(tabs["categories"]!.Select(category => (string)category["sprite"]!)));

            float inset = (float)grid["slotInset"]!;
            var panel = (RectTransform)view.Character.Find("Grid");
            var back = panel.GetComponent<Image>();
            Assert.That((back.sprite.name, back.color), Is.EqualTo(((string)grid["sprite"]!, Color.white)));
            AssertParts(panel, new Dictionary<string, Rect>
            {
                ["Viewport"] = new Rect(inset, inset, (int)grid["columns"]! * (float)grid["pitch"]! - 2f, (int)grid["rows"]! * (float)grid["pitch"]! - 2f),
                ["Scrollbar"] = Block(grid["scrollBar"]!),
                ["Empty"] = TextLine(grid["empty"]!),
            });
            Assert.That((view.ItemScroll.transform, view.ItemScroll.Step), Is.EqualTo(((Transform)panel, (float)grid["pitch"]!)), "a notch is a row");

            var header = (RectTransform)view.Character.Find("BagHeader");
            Assert.That(header.GetComponent<Image>().sprite.name, Is.EqualTo((string)bag["header"]!["sprite"]!));
            var title = header.GetComponentInChildren<TMP_Text>();
            Assert.That((title.text, title.color), Is.EqualTo(((string)bag["header"]!["text"]!, config.HotkeyColor)));
            var lines = (RectTransform)view.Character.Find("Bag");
            var row = bag["row"]!;
            back = lines.GetComponent<Image>();
            Assert.That((back.sprite.name, back.color), Is.EqualTo(((string)bag["panel"]!["sprite"]!, Color.white)));
            AssertParts(lines, new Dictionary<string, Rect>
            {
                // From the panel's edge to the bar: at the lines' own edge it would shade their first letters.
                ["Viewport"] = new Rect(0f, (float)row["y"]!, (float)bag["scrollBar"]!["x"]!, (int)bag["rows"]! * (float)row["pitch"]!),
                ["Scrollbar"] = Block(bag["scrollBar"]!),
                ["Empty"] = TextLine(bag["empty"]!),
            });
            Assert.That((view.BagScroll.transform, view.BagScroll.Step), Is.EqualTo(((Transform)lines, (float)row["pitch"]!)));
            var line = (RectTransform)view.BagTemplate.transform;
            // The font's line is 14 high, so a row's rect stands 2 over and under its 12; the pointer is over one line at a time.
            Assert.That((line.anchoredPosition, line.rect.width), Is.EqualTo((new Vector2((float)row["x"]!, 0f), (float)row["w"]!)));
            Assert.That((line.rect.yMax, line.rect.yMin), Is.EqualTo((2f, -14f)));
            Assert.That(view.BagTemplate.Text.raycastPadding, Is.EqualTo(new Vector4(0f, 2f, 0f, 2f)));
        }

        /// <summary>The quest rows, the objective lines, the reward slots, the recipe rows and the ingredient boxes made at run time take no keyboard focus.</summary>
        [Test]
        public void RowsMadeAtRunTime_TakeNoKeyboardFocus()
        {
            using var stage = new InventoryStage(hasEnhancement: true);
            stage.Tick();
            stage.Sim.TakeQuest("rat_hunt");
            stage.Refresh();
            stage.Panel.Windows.Open(WindowId.Quests);
            stage.Refresh();
            var view = stage.Panel.Ui.Canvas.GetComponentsInChildren<QuestsView>().Single();

            Assert.That(view.Rows.Count(row => row.gameObject.activeSelf), Is.GreaterThan(0));
            Assert.That(view.Lines.Count(line => line.gameObject.activeSelf), Is.GreaterThan(0));
            Assert.That(view.Rewards.Count(reward => reward.gameObject.activeSelf), Is.GreaterThan(1), "the gold and an item");
            var controls = view.GetComponentsInChildren<Selectable>(true);
            Assert.That(controls.Select(control => control.navigation.mode), Has.All.EqualTo(UnityEngine.UI.Navigation.Mode.None));

            // The forge's recipe rows and ingredient boxes.
            stage.Panel.Windows.Open(WindowId.Forge);
            stage.Refresh();
            var forge = stage.Panel.Ui.Canvas.GetComponentsInChildren<ForgeView>().Single();
            Assert.That(forge.Rows.Count(row => row.gameObject.activeSelf), Is.GreaterThan(0));
            Assert.That(forge.Boxes.Count(box => !box.Item.IsNone), Is.GreaterThan(0));
            var forgeControls = forge.GetComponentsInChildren<Selectable>(true);
            Assert.That(forgeControls.Select(control => control.navigation.mode), Has.All.EqualTo(UnityEngine.UI.Navigation.Mode.None));
        }

        /// <summary>A second tooltip on an object is one no view attaches: hovering it throws.</summary>
        [Test]
        public void Prefabs_OneTooltipPerObject()
        {
            foreach (var prefab in Prefabs())
            {
                foreach (var child in prefab.GetComponentsInChildren<Transform>(true))
                {
                    Assert.That(child.GetComponents<PointerTip>(), Has.Length.LessThanOrEqualTo(1), $"{prefab.name}/{child.name}");
                }
            }
        }

        /// <summary>Every tooltip of every shipped window, made by its factory, and of the bars and the panel is attached: hovering it throws nothing.</summary>
        [Test]
        public void Windows_EveryTipHovered_ThrowsNothing()
        {
            using var stage = new InventoryStage(hasEnhancement: true);
            var windows = new (WindowId, Entity)[]
            {
                (WindowId.Inventory, stage.Hero), (WindowId.Skills, stage.Hero), (WindowId.Stats, stage.Hero), (WindowId.Enhancement, stage.Hero),
                (WindowId.Groups, Entity.Null), (WindowId.Stash, Entity.Null), (WindowId.Shop, Entity.Null), (WindowId.Quests, Entity.Null), (WindowId.Forge, Entity.Null),
                (WindowId.Tavern, Entity.Null), (WindowId.Settings, Entity.Null), (WindowId.Wiki, Entity.Null),
            };
            // The NPC's opens only on a talk: NpcWindowTests.EveryTipHovered_ThrowsNothing.
            Assert.That(windows.Select(window => window.Item1).Append(WindowId.Npc), Is.EquivalentTo(Config().WindowPrefabs.Select(window => window.Id)), "every shipped window");

            foreach (var (id, character) in windows)
            {
                stage.Panel.Windows.Open(id, character);
                stage.Refresh();
                foreach (var tip in stage.Panel.Ui.Canvas.GetComponentsInChildren<PointerTip>())
                {
                    Assert.DoesNotThrow(() => tip.OnPointerEnter(new PointerEventData(null)), $"{id}: {tip.transform.parent.name}/{tip.name}");
                    tip.Leave();
                }
            }
        }

        /// <summary>As the windows' layer: a nested canvas (a portrait, a scrolled content) doesn't take the root's Pixel Perfect back.</summary>
        [Test]
        public void Windows_NestedCanvasesOverridePixelPerfectOff()
        {
            // The dev tools' window stands in the same layer (WindowStack.Add).
            var windows = Config().WindowPrefabs.Select(window => window.Prefab).Append(DevTools().DebugWindowPrefab);
            var canvases = windows.SelectMany(window => window.GetComponentsInChildren<Canvas>(true)).ToList();
            Assert.That(canvases, Is.Not.Empty);
            foreach (var canvas in canvases)
            {
                Assert.That(canvas.overridePixelPerfect && !canvas.pixelPerfect, Is.True, $"{canvas.transform.root.name}/{canvas.name}");
            }
        }

        /// <summary>The title moves the window, and the close button doesn't.</summary>
        [Test]
        public void Windows_AreMovedByTheirTitle()
        {
            var windows = Config().WindowPrefabs;
            Assert.That(windows, Is.Not.Empty);
            foreach (var window in windows)
            {
                var view = window.Prefab;
                var graphic = view.TitleBand.GetComponent<Graphic>();
                Assert.That(graphic != null && graphic.raycastTarget, Is.True, $"{view.name}: the pointer finds the title");
                Assert.That(view.CloseButton.transform.IsChildOf(view.TitleBand), Is.False, view.name);
                var close = (RectTransform)view.CloseButton.transform;
                float handle = view.Rect.InverseTransformPoint(close.TransformPoint(close.rect.min)).x - view.Rect.InverseTransformPoint(view.TitleBand.TransformPoint(view.TitleBand.rect.min)).x;
                Assert.That(handle, Is.GreaterThan(Config().WindowHandleWidth), $"{view.name}: left of its close button there is a handle to keep on the screen");
            }
        }

        [Test]
        public void SlotsMadeAtRunTime_TakeNoKeyboardFocus()
        {
            using var stage = new BottomBarStage();

            var controls = stage.View.GetComponentsInChildren<Selectable>(true);

            Assert.That(controls.Length, Is.GreaterThan(stage.Ui.Config.SlotsPerPage));
            Assert.That(controls.Select(control => control.navigation.mode), Has.All.EqualTo(UnityEngine.UI.Navigation.Mode.None));
        }

        /// <summary>The bar is under the windows; what it says is not, but it is under what lies over them.</summary>
        [Test]
        public void RejectionAndCooldownLines_OverWindows()
        {
            using var stage = new BottomBarStage();
            var layer = stage.Ui.Canvas.transform.Find("Windows");
            var slot = stage.View.Slots[0];
            stage.Parts.Card.Open(new TestCardSlot(slot) { Item = new ShownItem(new ContentId("iron_sword")) });
            stage.Parts.Confirm.Ask(stage.View, "Title", "Question?", () => { });

            stage.Tooltip.Show(slot.Rect, slot.Rect, "Name", "Description");
            stage.View.ShowRejection("A refusal.");
            stage.View.ShowCooldown("Battle Cry: 12 s");

            foreach (var line in new[] { stage.View.Rejection, stage.View.CooldownLine })
            {
                Assert.That(line.transform.parent, Is.SameAs(layer.parent), line.name);
                Assert.That(line.transform.GetSiblingIndex(), Is.GreaterThan(layer.GetSiblingIndex()), line.name);
                foreach (var over in new Component[] { stage.Parts.Card, stage.Parts.Confirm, stage.Parts.Tooltip })
                {
                    Assert.That(line.transform.GetSiblingIndex(), Is.LessThan(over.transform.GetSiblingIndex()), $"{line.name} under {over.name}");
                }
            }
        }

        /// <summary>The window buttons and the autobattle switch say in a tooltip what they do and their keys.</summary>
        [Test]
        public void BottomBar_WindowButtonsAndSwitch_HaveTips()
        {
            var bar = Config().BottomBarPrefab;
            var tips = new (Component, HoverTip)[] { (bar.InventoryButton, bar.InventoryTip), (bar.SkillsButton, bar.SkillsTip), (bar.StatsButton, bar.StatsTip), (bar.Switch, bar.AutoTip) };

            foreach (var (control, tip) in tips)
            {
                Assert.That(tip != null && tip.gameObject == control.gameObject, Is.True, control.name);
            }
        }

        /// <summary>The top bar's frame is a raycast target, so a click on it doesn't reach the field.</summary>
        [Test]
        public void TopBar_FrameTakesThePointer()
        {
            var bar = Config().TopBarPrefab;
            var frame = bar.GetComponent<Image>();

            Assert.That(frame != null && frame.raycastTarget, Is.True);
            Assert.That(bar.GetComponentsInChildren<Selectable>(true), Is.EqualTo(new Selectable[] { bar.Gear }), "only the settings gear");
            Assert.That(bar.GearTip.gameObject, Is.SameAs(bar.Gear.gameObject), "the gear's tooltip on it");
            Assert.That(bar.GoldTip.name, Is.EqualTo("GoldHover"));
            Assert.That(bar.CharactersTip.name, Is.EqualTo("CharactersHover"));
        }

        private string[] PanelsOf(GameObject prefab)
        {
            if (prefab.GetComponent<BottomBarView>() != null)
            {
                return new[] { "LeftPanel", "RightPanel", "CenterPanel" };
            }

            if (prefab.GetComponent<ItemCard>() != null)
            {
                return new[] { prefab.name };
            }

            if (prefab.GetComponent<ConfirmDialog>() != null)
            {
                return new[] { "Shade", "Box" };
            }

            if (prefab.GetComponent<MenuView>() != null)
            {
                // The background, the pages' frames, the credits' list (the wheel) and its bar, and what has a tooltip: a slot's row, a credit's title and author.
                return new[] { "Menu", "Main", "Slots", "Row", "Credits", "List", "Title", "Author", "Scrollbar" };
            }

            if (prefab.GetComponent<NewGameView>() != null)
            {
                // The background and the frame; the beard's box and the line, which have tooltips.
                return new[] { "NewGame", "Frame", "BeardBox", "Message" };
            }

            if (prefab.GetComponent<MessageDialog>() != null)
            {
                // The shade and the box; the note and a warning's line, which have tooltips; the warnings' list (the wheel
                // scrolls it) and its scrollbar's track.
                return new[] { "Shade", "Box", "Note", "List", "Scrollbar", "Line" };
            }

            if (prefab.GetComponent<GroupsWindowView>() != null)
            {
                // The frame and its title, the tiles row and the five lists, with the six's scrollbars' tracks.
                return new[] { "GroupsWindow", "TitleBand", "Tiles", "Pool", "Candidates", "Members", "Members", "Locations", "Scrollbar", "Scrollbar", "Scrollbar", "Scrollbar", "Scrollbar", "Scrollbar" };
            }

            if (prefab.GetComponent<InventoryView>() != null)
            {
                // The frame and its title, the portrait's panel, the bag, its gaps too, and its scrollbar's track.
                return new[] { "InventoryWindow", "TitleBand", "Doll", "Bag", "Scrollbar" };
            }

            if (prefab.GetComponent<SkillsView>() != null)
            {
                // The frame and its title, the three tabs' lists (Learn's is List), their gaps too, and their scrollbars' tracks.
                return new[] { "SkillsWindow", "TitleBand", "List", "Scrollbar", "Active", "Scrollbar", "Passive", "Scrollbar" };
            }

            if (prefab.GetComponent<EnhancementView>() != null)
            {
                // The frame and its title, the scrolls' row, its gaps too, and its scrollbar's track.
                return new[] { "EnhancementWindow", "TitleBand", "Scrolls", "Scrollbar" };
            }

            if (prefab.GetComponent<StashView>() != null)
            {
                // The frame and its title, the grid, its gaps too (a drop target), and its scrollbar's track.
                return new[] { "StashWindow", "TitleBand", "Grid", "Scrollbar" };
            }

            if (prefab.GetComponent<ShopView>() != null)
            {
                // The frame and its title, the left grid and the list, their gaps too (the wheel scrolls them), and their scrollbars' tracks.
                return new[] { "ShopWindow", "TitleBand", "Grid", "Scrollbar", "List", "Scrollbar" };
            }

            if (prefab.GetComponent<QuestsView>() != null)
            {
                // The frame and its title, the list and the details' column (the wheel scrolls them), their scrollbars'
                // tracks; a row's name, an objective line, which have tooltips.
                return new[] { "QuestsWindow", "TitleBand", "List", "Scrollbar", "Name", "Scroll", "Scrollbar", "Line" };
            }

            if (prefab.GetComponent<WikiView>() != null)
            {
                // The frame and its title, both tabs' lists and the page's column (the wheel scrolls them), their scrollbars'
                // tracks; the box's label, which toggles it; the names that have tooltips or lead on, and the slots.
                return new[] { "Wiki", "TitleBand", "ShowAllLabel", "List", "Scrollbar", "Name", "List", "Scrollbar", "Name", "Frame", "Details", "Scrollbar", "LineName", "DropName", "ItemName", "Frame", "Frame" };
            }

            if (prefab.GetComponent<NpcView>() != null)
            {
                // The frame and its title, the column (the wheel scrolls it) and its scrollbar's track.
                return new[] { "NpcWindow", "TitleBand", "Scroll", "Scrollbar" };
            }

            if (prefab.GetComponent<ForgeView>() != null)
            {
                // The frame and its title, the recipe list (the wheel scrolls it) and its scrollbar's track, a row's name, which
                // has a tooltip; Dismantle's grid and list, their gaps too, and their scrollbars' tracks.
                return new[] { "ForgeWindow", "TitleBand", "List", "Scrollbar", "Name", "Grid", "Scrollbar", "List", "Scrollbar" };
            }

            if (prefab.GetComponent<TavernView>() != null)
            {
                // The frame and its title, the class list (the wheel scrolls it) and its scrollbar's track, a row's name, the
                // beard's box and the line, which have tooltips.
                // Looks' hub list and its scrollbar's track, a row's name and its class line, and the line below.
                return new[] { "TavernWindow", "TitleBand", "ClassList", "Scrollbar", "Name", "BeardBox", "Message", "HubList", "Scrollbar", "Name", "Class", "LooksMessage" };
            }

            if (prefab.GetComponent<SettingsView>() != null)
            {
                // The frame and its title, the panel's lines (the wheel scrolls them) and its scrollbar's track; each line
                // template's row, which has a tooltip, and the switch's label, which is part of the switch.
                return new[] { "SettingsWindow", "TitleBand", "Lines", "Scrollbar", "Switch", "Label", "Choice", "Stepper", "Note" };
            }

            if (prefab.GetComponent<DebugView>() != null)
            {
                // The frame and its title; the rejected commands' rows, the character's name and class and a bag's line, which
                // have tooltips; the items' grid and the bag (the wheel scrolls them) and their scrollbars' tracks.
                return new[] { "DebugWindow", "TitleBand", "Name", "ClassLevel", "Grid", "Scrollbar", "Bag", "Scrollbar", "Line" }.Concat(prefab.GetComponent<DebugView>().Rejections.Select(row => row.name)).ToArray();
            }

            if (prefab.GetComponent<StatsView>() != null)
            {
                // The frame and its title, a base stat's and a stat's number, as wide as its row, which has a tooltip, the sliders' tracks
                // and the check boxes' labels, which are part of them.
                return new[] { "StatsWindow", "TitleBand", "Value", "Value", "Track", "Track", "Track", "AutoAttackName", "AutoLootName" };
            }

            if (prefab.GetComponent<TopBarView>() != null)
            {
                // The bar, which keeps clicks off the field, and the places over the gold and the characters (icon and text), which have tooltips.
                return new[] { prefab.name, "GoldHover", "CharactersHover" };
            }

            // The list, its gaps too, the scrollbar's track, a group's name and an effect's icon, which have tooltips.
            return prefab.GetComponent<GroupPanelView>() != null ? new[] { "Content", "Scrollbar", "Name", "Back" } : new string[0];
        }

        /// <summary>Every child of a rect is one of the named parts, anchored at its top left, where the name says.</summary>
        private void AssertParts(RectTransform parent, Dictionary<string, Rect> expected)
        {
            var parts = parent.Cast<RectTransform>().ToList();
            Assert.That(parts.Select(part => part.name), Is.EquivalentTo(expected.Keys), $"{parent.name}: every part has its manifest block");
            foreach (var part in parts)
            {
                Assert.That((part.anchorMin, part.anchorMax, part.pivot), Is.EqualTo((new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f))), $"{parent.name}/{part.name}");
                Assert.That(Place(part), Is.EqualTo(expected[part.name]), $"{parent.name}/{part.name}");
            }
        }

        /// <summary>A part's rect in its parent's top-left space, y down, as the manifest writes it.</summary>
        private Rect Place(RectTransform part)
        {
            return new Rect(part.anchoredPosition.x, -part.anchoredPosition.y, part.rect.width, part.rect.height);
        }

        private Rect Moved(Rect place, Vector2 by)
        {
            return new Rect(place.position + by, place.size);
        }

        /// <summary>How far under the feet's point a standing body reaches, in a portrait's own canvas units.</summary>
        private float DeepestSole()
        {
            var appearance = new ShippedContent().LoadCatalog().Assets.OfType<AppearanceAsset>().Single();
            return appearance.MaleBody.Sets.Concat(appearance.FemaleBody.Sets).SelectMany(entry => entry.Look.Idle.Frames).Max(sprite => -sprite.bounds.min.y * PortraitUnits);
        }

        private Rect Block(JToken block)
        {
            return new Rect((float)block["x"]!, (float)block["y"]!, (float)block["w"]!, (float)block["h"]!);
        }

        private Rect Row(JToken block, int count, float pitch)
        {
            return new Rect((float)block["x"]!, (float)block["y"]!, (count - 1) * pitch + (float)block["w"]!, (float)block["h"]!);
        }

        private Rect TextLine(JToken block)
        {
            return new Rect((float)block["x"]!, (float)block["y"]! - 2f, (float)block["w"]!, (float)block["h"]! + 4f);
        }

        /// <summary>A control's label, from its place to the control's.</summary>
        private Rect LabelOf(JToken label, JToken control)
        {
            return new Rect((float)label["x"]!, (float)label["y"]!, (float)control["x"]! - (float)label["x"]!, (float)label["h"]!);
        }

        private UiConfig Config()
        {
            return AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);
        }

        private DevToolsConfig DevTools()
        {
            return AssetDatabase.LoadAssetAtPath<DevToolsConfig>(DebugStage.ConfigPath);
        }

        /// <summary>Into the hint, or as the player types it: the field owns its text component's text.</summary>
        private void Write(SearchField search, TMP_Text target, string words)
        {
            if (target == search.Hint)
            {
                target.text = words;
                return;
            }

            search.Field.text = words;
        }

        /// <summary>Where the text's glyphs are drawn, in the space of <paramref name="space"/>.</summary>
        private Rect GlyphBounds(TMP_Text text, RectTransform space)
        {
            // TextMeshPro draws a bitmap glyph one empty unit wider on every side.
            const float margin = 1f;
            text.ForceMeshUpdate(true);
            var mesh = text.textInfo.meshInfo[0];
            var bounds = new Bounds(space.InverseTransformPoint(text.transform.TransformPoint(mesh.vertices[0])), Vector3.zero);
            for (int i = 1; i < mesh.vertexCount; i++)
            {
                bounds.Encapsulate(space.InverseTransformPoint(text.transform.TransformPoint(mesh.vertices[i])));
            }

            return Rect.MinMaxRect(bounds.min.x + margin, bounds.min.y + margin, bounds.max.x - margin, bounds.max.y - margin);
        }

        /// <summary>What the mask lets through: its rect less its padding (left, bottom, right, top), in the space of <paramref name="space"/>.</summary>
        private Rect VisibleArea(RectMask2D mask, RectTransform space)
        {
            var rect = mask.rectTransform.rect;
            var min = space.InverseTransformPoint(mask.transform.TransformPoint(new Vector3(rect.xMin + mask.padding.x, rect.yMin + mask.padding.y)));
            var max = space.InverseTransformPoint(mask.transform.TransformPoint(new Vector3(rect.xMax - mask.padding.z, rect.yMax - mask.padding.w)));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private IEnumerable<GameObject> Prefabs()
        {
            var config = Config();
            yield return config.BottomBarPrefab.gameObject;
            yield return config.TooltipPrefab.gameObject;
            yield return config.GroupPanelPrefab.gameObject;
            yield return config.TopBarPrefab.gameObject;
            yield return config.StatisticsPrefab.gameObject;
            yield return config.QuestPlatePrefab.gameObject;
            yield return config.DragIconPrefab.gameObject;
            yield return config.ItemCardPrefab.gameObject;
            yield return config.ConfirmDialogPrefab.gameObject;
            yield return config.MessageDialogPrefab.gameObject;
            yield return config.MenuPrefab.gameObject;
            yield return config.NewGamePrefab.gameObject;
            foreach (var window in config.WindowPrefabs)
            {
                yield return window.Prefab.gameObject;
            }

            // The dev tools' own, which the game's config doesn't have.
            yield return DevTools().DebugWindowPrefab.gameObject;
            yield return DevTools().VersionPrefab.gameObject;
        }
    }
}
