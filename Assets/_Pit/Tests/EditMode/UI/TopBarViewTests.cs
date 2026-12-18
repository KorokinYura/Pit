using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Presentation.Settings;
using Pit.Tests.Support;
using Pit.UI.TopBar;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Pit.Tests.UI
{
    /// <summary>The top bar: the gold and the characters at the top center, as manifest v11's topBar block (Yura's variant c) places them.</summary>
    public sealed class TopBarViewTests
    {
        private GroupPanelStage _stage = null!;

        private JToken Layout => JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["topBar"]!;

        [SetUp]
        public void CreateStage()
        {
            _stage = new GroupPanelStage();
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        /// <summary>The gold as the manifest places it; a frame without a new amount writes nothing.</summary>
        [Test]
        public void TopBar_ShowsGold_UpdatesOnlyWhenChanged()
        {
            var layout = Layout["gold"]!;
            _stage.Sim.Gold = 1234;
            var group = _stage.CreateGroup(1, "arena");
            _stage.Refresh();
            Canvas.ForceUpdateCanvases();
            var bar = _stage.TopBar;
            var gold = bar.Gold;

            Assert.That(gold.text, Is.EqualTo("1,234"));
            Assert.That(gold.color, Is.EqualTo(_stage.Ui.Config.DigitColor));
            Assert.That(gold.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Right));
            Assert.That(Place(bar, gold), Is.EqualTo(PlaceOf(layout["text"]!)));
            Assert.That(Bounds(gold).size, Is.EqualTo(SizeOf(layout["text"]!)));
            var icon = IconOf(bar, "icon_gold");
            Assert.That(Place(bar, icon), Is.EqualTo(PlaceOf(layout["icon"]!)));
            Assert.That(icon.raycastTarget, Is.False);

            gold.SetText("mark");
            _stage.Refresh();
            _stage.Sim.RequestDamage(_stage.Member(group, 0), 7);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(gold.text, Is.EqualTo("mark"), "the same gold isn't written again");

            _stage.Sim.Gold = 5;
            _stage.Refresh();
            Assert.That(gold.text, Is.EqualTo("5"));
        }

        [TestCase(99_999_999L, "99,999,999")]
        [TestCase(100_000_000L, "100M")]
        [TestCase(123_456_789L, "123M")]
        [TestCase(999_999_999_999L, "999,999M")]
        public void TopBar_Gold_99999999Fits_100000000InMillions_TooltipFull(long amount, string shown)
        {
            _stage.Sim.Gold = amount;
            _stage.Refresh();
            var gold = _stage.TopBar.Gold;

            Assert.That(gold.text, Is.EqualTo(shown));
            Assert.That(gold.preferredWidth, Is.LessThanOrEqualTo(gold.rectTransform.rect.width), "it fits");
            gold.ForceMeshUpdate();
            Assert.That(gold.textInfo.characterCount, Is.EqualTo(shown.Length));
            Assert.That(Enumerable.Range(0, shown.Length).Select(i => gold.textInfo.characterInfo[i].isVisible), Has.All.True, "all of it drawn");
            // Ringed, as a slot's digits: each glyph's quad and its eight copies in the shadow color.
            Assert.That(gold.textInfo.meshInfo[0].vertexCount, Is.EqualTo(shown.Length * 4 * 9), "ringed");
            Assert.That(gold.textInfo.meshInfo[0].colors32[0], Is.EqualTo((Color32)_stage.Ui.Config.TextShadowColor), "the ring's color");
            _stage.Hover(_stage.TopBar.GoldTip);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Gold"));
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo(amount.ToString("N0", CultureInfo.InvariantCulture)));

            _stage.Sim.Gold = amount + 1;
            _stage.Refresh();
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo((amount + 1).ToString("N0", CultureInfo.InvariantCulture)), "follows while hovered");
        }

        [Test]
        public void TopBar_Characters_ActiveOfLimit_WarningAtLimit()
        {
            var layout = Layout["characters"]!;
            _stage.Sim.ActiveCharacterLimit = 4;
            _stage.CreateGroup(3);
            _stage.Refresh();
            Canvas.ForceUpdateCanvases();
            var bar = _stage.TopBar;
            var characters = bar.Characters;

            Assert.That(characters.text, Is.EqualTo("3/4"));
            Assert.That(characters.color, Is.EqualTo(_stage.Ui.Config.DigitColor));
            Assert.That(characters.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Left));
            Assert.That(Place(bar, characters), Is.EqualTo(PlaceOf(layout["text"]!)));
            Assert.That(Bounds(characters).height, Is.EqualTo(SizeOf(layout["text"]!).y));
            Assert.That(Bounds(characters).xMax - Bounds(bar).xMin, Is.LessThanOrEqualTo((float)Layout["groove"]!["x"]!), "left of the groove before the gear");
            var icon = IconOf(bar, "icon_characters");
            Assert.That(Place(bar, icon), Is.EqualTo(PlaceOf(layout["icon"]!)));
            Assert.That(icon.raycastTarget, Is.False);
            _stage.Hover(bar.CharactersTip);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Characters"));
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("In groups: 3 of 4."));

            _stage.CreateGroup(1);
            _stage.Refresh();
            Assert.That(characters.text, Is.EqualTo("4/4"));
            Assert.That(characters.color, Is.EqualTo(_stage.Ui.Config.WarningColor), "the limit is reached");
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("In groups: 4 of 4."), "follows while hovered");

            characters.SetText("mark");
            _stage.Refresh();
            Assert.That(characters.text, Is.EqualTo("mark"), "the same counts aren't written again");

            _stage.Sim.ActiveCharacterLimit = 5;
            _stage.Refresh();
            Assert.That(characters.text, Is.EqualTo("4/5"));
            Assert.That(characters.color, Is.EqualTo(_stage.Ui.Config.DigitColor));
        }

        /// <summary>The canvases of 1366x768 (scale 1), 1920x1080 and 2560x1080 (scale 2): the strip at the top center, whole.</summary>
        [TestCase(1366f, 768f)]
        [TestCase(960f, 540f)]
        [TestCase(1280f, 540f)]
        public void TopBar_PickedVariantFits_At1366And1920And2560(float width, float height)
        {
            var canvas = (RectTransform)_stage.Ui.Canvas.transform;
            canvas.sizeDelta = new Vector2(width, height);
            _stage.Refresh();
            Canvas.ForceUpdateCanvases();
            var bar = Bounds(_stage.TopBar);
            var screen = Bounds(canvas);

            Assert.That(bar.size, Is.EqualTo(new Vector2((float)Layout["w"]!, (float)Layout["h"]!)));
            Assert.That(screen.yMax - bar.yMax, Is.EqualTo((float)Layout["y"]!).Within(0.01f), "at the top");
            Assert.That(bar.center.x - screen.center.x, Is.EqualTo((float)Layout["x"]!).Within(0.01f), "centered");
            Assert.That(bar.xMin, Is.EqualTo(Mathf.Round(bar.xMin)).Within(0.01f), "on whole units");
            Assert.That(bar.xMin >= screen.xMin && bar.xMax <= screen.xMax, Is.True, "whole on the screen");
            var frame = _stage.TopBar.GetComponent<Image>();
            Assert.That(frame.sprite.name, Is.EqualTo((string)Layout["sprite"]!));
            Assert.That(frame.type, Is.EqualTo(Image.Type.Sliced));
            foreach (var text in new[] { _stage.TopBar.Gold, _stage.TopBar.Characters })
            {
                Assert.That(bar.Contains(Bounds(text).min) && bar.Contains(Bounds(text).max), Is.True, text.name);
            }
        }

        /// <summary>Made by the game's installer under the windows, it takes the pointer, so a click on it doesn't reach the field.</summary>
        [Test]
        public void TopBar_UnderWindows_BlocksClicksToField()
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var ui = new UiStage();
            var builder = new GameContainer(sim, rig, ui).Builder;
            using var container = builder.Build();

            var bar = container.Resolve<TopBarView>();
            var layer = container.Resolve<WindowStack>().Layer;

            Assert.That(bar.transform.parent, Is.SameAs(layer.parent));
            Assert.That(bar.transform.GetSiblingIndex(), Is.LessThan(layer.GetSiblingIndex()), "under the windows");
            var frame = bar.GetComponent<Image>();
            Assert.That(frame.raycastTarget, Is.True, "the pointer finds it, not the field under it");
            Assert.That(bar.GetComponentsInChildren<Graphic>(true).Where(graphic => graphic.raycastTarget).Select(graphic => graphic.name), Is.EquivalentTo(new[] { bar.name, "GoldHover", "CharactersHover", "Gear" }), "the frame, the tooltips' places and the gear");
        }

        /// <summary>
        /// The gear at the strip's right end, behind its groove, toggles the settings window as a window's key does: it opens
        /// a closed one, brings one open behind another to the front and closes the one in front; its tooltip names the key
        /// that opens it too.
        /// </summary>
        [Test]
        public void Gear_TogglesSettings_FrontBehindClosed_TooltipNamesKey()
        {
            using var stage = new GroupPanelStage(hasWindows: true);
            stage.Controls.Start();
            stage.TopBarController.NameKeys();
            stage.Refresh();
            Canvas.ForceUpdateCanvases();
            var bar = stage.TopBar;
            var gear = bar.Gear;
            var layout = Layout["gear"]!;
            Assert.That(Place(bar, gear), Is.EqualTo(PlaceOf(layout)));
            Assert.That(Bounds(gear).size, Is.EqualTo(SizeOf(layout)));
            Assert.That(gear.image.sprite.name, Is.EqualTo((string)layout["sprites"]![0]!));
            Assert.That(new[] { gear.spriteState.highlightedSprite.name, gear.spriteState.pressedSprite.name }, Is.EqualTo(layout["sprites"]!.Skip(1).Select(name => (string)name!)));
            Assert.That(gear.navigation.mode, Is.EqualTo(UnityEngine.UI.Navigation.Mode.None));
            var groove = Layout["groove"]!;
            var grooves = bar.GetComponentsInChildren<Image>().Where(image => image.name.StartsWith("Groove")).Select(image => Place(bar, image)).OrderBy(place => place.x);
            Assert.That(grooves, Is.EqualTo(new[] { PlaceOf(groove), PlaceOf(groove) + Vector2.right }));
            var windows = stage.Windows;

            stage.Click(gear);
            Assert.That(windows.IsOpen(WindowId.Settings), Is.True, "closed: opens");
            windows.Open(WindowId.Quests);
            stage.Click(gear);
            var settings = stage.Ui.Canvas.GetComponentsInChildren<Pit.UI.Settings.SettingsView>().Single();
            Assert.That(settings.transform.GetSiblingIndex(), Is.EqualTo(settings.transform.parent.childCount - 1), "behind: comes to the front");
            Assert.That(windows.IsOpen(WindowId.Quests), Is.True, "and closes nothing");
            stage.Click(gear);
            Assert.That(windows.IsOpen(WindowId.Settings), Is.False, "in front: closes");

            stage.Hover(bar.GearTip);
            Assert.That(stage.Tooltip.Name.text, Is.EqualTo($"Settings ({stage.Keys.Of(stage.Controls.Actions!.Ui.CloseWindow)})"));
            Assert.That(stage.Tooltip.Name.text, Does.Contain("Esc"));
        }

        /// <summary>Hung from the bar's bottom, not stood over the hovered text (clamped back over it at the screen's top).</summary>
        [Test]
        public void TopBar_GoldTip_HangsBelowBar_NotOverText()
        {
            _stage.Sim.Gold = 1234;
            _stage.CreateGroup(1);
            _stage.Refresh();
            Canvas.ForceUpdateCanvases();
            foreach (var (tip, text) in new[] { (_stage.TopBar.GoldTip, _stage.TopBar.Gold), (_stage.TopBar.CharactersTip, _stage.TopBar.Characters) })
            {
                _stage.Hover(tip);
                var tooltip = Bounds(_stage.Tooltip);
                var bar = Bounds(_stage.TopBar);

                Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True, text.name);
                Assert.That(bar.yMin - tooltip.yMax, Is.EqualTo(_stage.Ui.Config.TooltipGap).Within(0.51f), $"{text.name}: under the bar");
                Assert.That(tooltip.Overlaps(Bounds(text)), Is.False, text.name);
                Assert.That(tooltip.xMin, Is.EqualTo(Bounds(tip).xMin).Within(0.51f), $"{text.name}: from the icon's left");
                _stage.Leave(tip);
                Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, text.name);
            }
        }

        /// <summary>The coin or the people icon shows the same tooltip as its amount: one place to hover covers both.</summary>
        [Test]
        public void TopBar_IconAndText_OneTipCoversBoth()
        {
            _stage.Refresh();
            Canvas.ForceUpdateCanvases();
            var bar = _stage.TopBar;
            foreach (var (tip, text, icon) in new[] { (bar.GoldTip, bar.Gold, "icon_gold"), (bar.CharactersTip, bar.Characters, "icon_characters") })
            {
                var place = Bounds(tip);
                foreach (var part in new[] { Bounds(text), Bounds(IconOf(bar, icon)) })
                {
                    Assert.That(part.xMin >= place.xMin - 0.01f && part.xMax <= place.xMax + 0.01f && part.yMin >= place.yMin - 0.01f && part.yMax <= place.yMax + 0.01f, Is.True, $"{text.name}: {part} in {place}");
                }

                Assert.That(tip.GetComponent<Graphic>().raycastTarget, Is.True, text.name);
                Assert.That(text.raycastTarget, Is.False, $"{text.name}: the place takes the pointer");
            }
        }

        /// <summary>The most characters it shows whole: "100/100" (a limit of a hundred), as the gold has its own.</summary>
        [Test]
        public void TopBar_Characters_100Of100Fits()
        {
            _stage.Refresh();
            var characters = _stage.TopBar.Characters;

            _stage.TopBar.DrawCharacters(100, 100);

            Assert.That(characters.text, Is.EqualTo("100/100"));
            Assert.That(characters.preferredWidth, Is.LessThanOrEqualTo(characters.rectTransform.rect.width), "it fits");
            characters.ForceMeshUpdate();
            Assert.That(Enumerable.Range(0, characters.text.Length).Select(i => characters.textInfo.characterInfo[i].isVisible), Has.All.True, "all of it drawn");
        }

        [TestCase(1366f, 768f)]
        [TestCase(960f, 540f)]
        public void GroupPanel_DoesNotOverlapTopBar_At1366And1920(float width, float height)
        {
            ((RectTransform)_stage.Ui.Canvas.transform).sizeDelta = new Vector2(width, height);
            for (int i = 0; i < 3; i++)
            {
                _stage.CreateGroup(4, "arena");
            }

            _stage.Refresh();
            Canvas.ForceUpdateCanvases();
            var bar = Bounds(_stage.TopBar);

            Assert.That(Bounds(_stage.View).Overlaps(bar), Is.False, "the panel");
            Assert.That(bar.xMin - Bounds(_stage.View).xMax, Is.GreaterThan(_stage.Ui.Config.GroupEffectsWidth), "and the effects right of it");
        }

        private Image IconOf(Component owner, string sprite)
        {
            return owner.GetComponentsInChildren<Image>(true).Single(image => image.sprite != null && image.sprite.name == sprite);
        }

        private Vector2 Place(Component owner, Component part)
        {
            var from = Bounds(owner);
            var to = Bounds(part);
            return new Vector2(Mathf.Round(to.xMin - from.xMin), Mathf.Round(from.yMax - to.yMax));
        }

        private Vector2 PlaceOf(JToken layout)
        {
            return new Vector2((float)layout["x"]!, (float)layout["y"]!);
        }

        private Vector2 SizeOf(JToken layout)
        {
            return new Vector2((float)layout["w"]!, (float)layout["h"]!);
        }

        private Rect Bounds(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
