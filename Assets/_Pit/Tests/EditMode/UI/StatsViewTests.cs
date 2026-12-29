using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Stats;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>The shipped stats window.</summary>
    public sealed class StatsViewTests
    {
        private const string LongName = "A hero with a name far too long for any title it is in";

        private readonly Vector2 _smallestCanvas = new Vector2(960f, 540f);
        private GroupPanelStage _stage = null!;
        private UiLayout _layout = null!;
        private Entity _hero;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void SetUp()
        {
            _stage = new GroupPanelStage(hasWindows: true);
            _layout = new UiLayout(_stage.Ui.Canvas);
            _hero = Sim.Hire("Bran", "warrior");
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void Slider_ThumbOnWholeArtPixels()
        {
            var view = Open();
            _layout.LayOut();
            float before = float.NegativeInfinity;

            for (int percent = 0; percent <= 100; percent += 5)
            {
                view.Heal.value = percent;
                AssertThumb(view.Heal, $"{percent}%");
                float place = _layout.BoundsOf(view.Heal.handleRect).x;
                Assert.That(place, Is.GreaterThan(before), "it goes on");
                before = place;
            }

            // Not by the player's doing: to a value between two steps and in another range.
            view.Search.Show(6.7f, 3f, 20f);
            AssertThumb(view.Search, "6.7 of 3 to 20");
            view.Search.Show(6.7f, 3f, 33f);
            AssertThumb(view.Search, "6.7 of 3 to 33");
        }

        [Test]
        public void Sliders_StepsFromConfig()
        {
            _stage.Ui.Config.ThresholdStep = 10;
            _stage.Ui.Config.SearchRadiusStep = 0.5f;

            var view = Open();

            Assert.That((view.Heal.Step, view.Mana.Step, view.Search.Step), Is.EqualTo((10f, 10f, 0.5f)));
        }

        [Test]
        public void Slider_ReleasedDeselected_MoveKeysIgnored()
        {
            using var input = new EditModeInput();
            var slider = Open().Heal;
            var events = EventSystem.current;

            events.SetSelectedGameObject(slider.gameObject);
            ExecuteEvents.Execute(slider.gameObject, new AxisEventData(events) { moveDir = MoveDirection.Right, moveVector = Vector2.right }, ExecuteEvents.moveHandler);
            Assert.That(slider.value, Is.EqualTo(50f));
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(slider.gameObject), "precondition");

            ExecuteEvents.Execute(slider.gameObject, new PointerEventData(events), ExecuteEvents.pointerUpHandler);

            Assert.That(events.currentSelectedGameObject == null, Is.True);
            _stage.Refresh();
            Assert.That(_stage.CharacterOrders.HealThresholds, Is.Empty);
        }

        /// <summary>A thumb held through the window's close and its pooled view's next opening moves nothing and sends nothing.</summary>
        [Test]
        public void ThumbHeldThroughCloseAndReopen_DragMovesNothing()
        {
            var view = Open();
            var slider = view.Heal;
            var held = Press(slider);
            _stage.Windows.TryCloseFocused();
            Assert.That(Open(), Is.SameAs(view), "precondition: the pooled view");
            _stage.Refresh();
            float value = slider.value;
            int sent = _stage.CharacterOrders.HealThresholds.Count;

            held.position = PointOn(slider, 1f);
            slider.OnDrag(held);
            _stage.Refresh();

            Assert.That(slider.value, Is.EqualTo(value));
            Assert.That(_stage.CharacterOrders.HealThresholds.Count, Is.EqualTo(sent));
            var pressed = Press(slider);
            pressed.position = PointOn(slider, 1f);
            slider.OnDrag(pressed);
            Assert.That(slider.value, Is.Not.EqualTo(value), "a drag begun after the opening moves it");
        }

        [Test]
        public void UnchangedSnapshot_WritesNothing()
        {
            var view = Open();
            view.Frame.SetTitle("?");
            view.Level.SetText("?");
            view.Xp.SetText("?");
            view.Rows[0].Value.SetText("?");
            view.Heal.Readout.SetText("?");

            _stage.Refresh();
            // One stat's change writes that stat.
            var stats = Sim.EntityManager.GetComponentData<FinalStats>(_hero).Value;
            stats.Attack = PointReads.Hundredths(99);
            Sim.EntityManager.SetComponentData(_hero, new FinalStats { Value = stats });
            _stage.Refresh();

            Assert.That(ValueOf(view, "Physical attack"), Is.EqualTo("99"));
            Assert.That(view.Frame.Title.text, Is.EqualTo("?"));
            Assert.That(view.Level.text, Is.EqualTo("?"));
            Assert.That(view.Xp.text, Is.EqualTo("?"));
            Assert.That(view.Rows[0].Value.text, Is.EqualTo("?"));
            Assert.That(view.Heal.Readout.text, Is.EqualTo("?"));
        }

        /// <summary>
        /// A regeneration has no row: the tooltip of its maximum says it, in points per regeneration step, in seconds, and follows it
        /// under a still pointer.
        /// </summary>
        [TestCase(StatType.MaxHp, "Health regeneration")]
        [TestCase(StatType.MaxMana, "Mana regeneration")]
        public void MaximumTooltip_SaysItsRegeneration_Live(StatType maximum, string regeneration)
        {
            var stats = Sim.EntityManager.GetComponentData<FinalStats>(_hero).Value;
            stats.HpRegen = 1450;
            stats.ManaRegen = 1450;
            Sim.EntityManager.SetComponentData(_hero, new FinalStats { Value = stats });
            var view = Open();
            string description = _stage.Ui.Config.StatLines.Single(line => line.Stat == maximum).Description;

            _stage.Hover(view.Rows.Single(row => row.Stat == maximum));
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo($"{description}\n{regeneration} 14.5 / 5 s"));

            stats.HpRegen = 100;
            stats.ManaRegen = 100;
            Sim.EntityManager.SetComponentData(_hero, new FinalStats { Value = stats });
            _stage.Refresh();
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo($"{description}\n{regeneration} 1.0 / 5 s"));
        }

        /// <summary>The same gap above every group's first row, the base stats' columns above the first; the rows of one group touch.</summary>
        [Test]
        public void Rows_InGroups_TheSameGapBetween()
        {
            var view = Open();
            _layout.LayOut();
            float gap = (float)JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["stats"]!["list"]!["groupGap"]!;
            Assert.That(gap, Is.GreaterThan(0f));
            var starts = _stage.Ui.Config.StatLines.Where(line => line.StartsGroup).Select(line => line.Stat).ToArray();
            Assert.That(starts, Has.Length.EqualTo(5), "precondition");

            float bottom = _layout.BoundsOf(view.Rows[2]).yMin;
            foreach (var row in view.Rows.Skip(6))
            {
                var place = _layout.BoundsOf(row);
                Assert.That(bottom - place.yMax, Is.EqualTo(starts.Contains(row.Stat) ? gap : 0f).Within(0.01f), row.Name.text);
                bottom = place.yMin;
            }
        }

        [Test]
        public void FitsAtSmallestCanvas()
        {
            Sim.EntityManager.SetComponentData(_hero, new CharacterName { Value = LongName });
            ((RectTransform)_stage.Ui.Canvas.transform).sizeDelta = _smallestCanvas;
            var view = Open();
            view.Search.Show(1000f, 3f, 1000f);
            var stats = Sim.EntityManager.GetComponentData<FinalStats>(_hero).Value;
            stats.MaxMana = 99_999;
            Sim.EntityManager.SetComponentData(_hero, new FinalStats { Value = stats });
            _stage.Refresh();
            _layout.LayOut();

            Assert.That(_layout.IsInside(_stage.Ui.Canvas, view), Is.True, "on the screen");
            float barTop = _layout.BoundsOf(_stage.Ui.Canvas).yMin + ((RectTransform)_stage.Ui.Config.BottomBarPrefab.transform).rect.height;
            Assert.That(_layout.BoundsOf(view).yMin, Is.GreaterThanOrEqualTo(barTop - 0.01f), "above the bottom bar");
            float topBarBottom = _layout.BoundsOf(_stage.Ui.Canvas).yMax - ((RectTransform)_stage.Ui.Config.TopBarPrefab.transform).rect.height;
            Assert.That(_layout.BoundsOf(view).yMax, Is.LessThanOrEqualTo(topBarBottom + 0.01f), "under the top bar");
            Assert.That(_layout.BoundsOf(view.Frame.Title).xMax, Is.LessThan(_layout.BoundsOf(view.Frame.CloseButton).xMin));
            var parts = view.Rows.Cast<Component>().Concat(new Component[] { view.Level, view.Xp, view.Health, view.Heal, view.Mana, view.Search, view.HealName, view.ManaName, view.SearchName, view.AutoAttack, view.AutoAttackName }).ToArray();
            Assert.That(view.Rows, Has.Count.EqualTo(22), "precondition");
            foreach (var part in parts)
            {
                Assert.That(_layout.IsInside(view, part), Is.True, part.name);
            }

            var sliders = new[] { view.Heal, view.Mana, view.Search };
            foreach (var slider in sliders)
            {
                Assert.That(view.Rows.Any(row => _layout.BoundsOf(row).Overlaps(_layout.BoundsOf(slider))), Is.False);
                Assert.That(sliders.Count(other => _layout.BoundsOf(other).Overlaps(_layout.BoundsOf(slider))), Is.EqualTo(1), "no two overlap");
            }

            Assert.That(sliders.Any(slider => _layout.BoundsOf(slider).Overlaps(_layout.BoundsOf(view.AutoAttack))), Is.False, "the check box under the sliders");
            Assert.That(view.AutoAttackName.preferredWidth, Is.LessThan(view.AutoAttackName.rectTransform.rect.width));
            foreach (var (name, slider) in new[] { (view.HealName, view.Heal), (view.ManaName, view.Mana) })
            {
                slider.value = slider.maxValue;
                Assert.That(name.preferredWidth + slider.Readout.preferredWidth, Is.LessThan(slider.Readout.rectTransform.rect.width), name.text);
            }

            foreach (var bar in new[] { view.Xp, view.Health })
            {
                bar.SetText("9999999/9999999");
                Assert.That(bar.preferredWidth, Is.LessThan(bar.rectTransform.rect.width), bar.name);
            }

            Assert.That(sliders.Select(slider => _layout.BoundsOf(slider).y), Is.Ordered.Descending, "heal and mana, search distance under them");
            foreach (var row in view.Rows)
            {
                Assert.That(_layout.IsInside(row.transform.parent, row), Is.True, $"{row.Name.text} in the list's panel");

                // Its tooltip is of its own line, and of all of it.
                var taken = _layout.BoundsOf(row.Value);
                var padding = row.Value.raycastPadding;
                taken.min += new Vector2(padding.x, padding.y);
                taken.max -= new Vector2(padding.z, padding.w);
                Assert.That(taken, Is.EqualTo(_layout.BoundsOf(row)), row.Name.text);
                Assert.That(view.Rows.Count(other => _layout.BoundsOf(other).Overlaps(_layout.BoundsOf(row))), Is.EqualTo(1), "no two overlap");
                Assert.That(row.Name.preferredWidth + row.Value.preferredWidth, Is.LessThan(row.Value.rectTransform.rect.width), row.Name.text);
            }

            Assert.That(view.SearchName.preferredWidth + view.Search.Readout.preferredWidth, Is.LessThan(view.Search.Readout.rectTransform.rect.width));
        }

        /// <summary>The bars and the first two sliders stand in the base stats' columns, far enough apart that a press past one's end misses the other.</summary>
        [Test]
        public void BarsAndSliders_InTheBaseStatsColumns()
        {
            var view = Open();
            _layout.LayOut();
            float right = _layout.BoundsOf(view.Rows.Single(row => row.Stat == StatType.Intelligence)).xMin;

            foreach (var (first, second) in new (Component, Component)[]
            {
                (view.Heal, view.Mana),
                (view.HealName, view.ManaName),
                (view.Heal.Readout, view.Mana.Readout),
                (view.XpFill.transform.parent, view.HealthFill.transform.parent),
            })
            {
                Assert.That(_layout.BoundsOf(second).xMin, Is.EqualTo(right).Within(0.01f), second.name);
                Assert.That(_layout.BoundsOf(first).xMax, Is.EqualTo(right - 12f).Within(0.01f), first.name);
            }

            Assert.That(_layout.BoundsOf(view.Mana).xMax, Is.EqualTo(_layout.BoundsOf(view.Search).xMax).Within(0.01f));
        }

        /// <summary>Which bar is the experience: its name stands left of the longest value.</summary>
        [Test]
        public void XpBar_NamedInside_ClearOfTheLongestValue()
        {
            var view = Open();
            view.Xp.SetText("9999999/9999999");
            _layout.LayOut();

            Assert.That(view.XpName.text, Is.EqualTo("XP"));
            Assert.That(view.XpName.color, Is.EqualTo(_stage.Ui.Config.DigitColor));
            var name = _layout.BoundsOf(view.XpName);
            Assert.That(name.xMin, Is.GreaterThan(_layout.BoundsOf(view.XpFill).xMin), "in the bar");
            Assert.That(name.xMin + view.XpName.preferredWidth, Is.LessThan(_layout.BoundsOf(view.Xp).center.x - view.Xp.preferredWidth / 2f - 2f));
        }

        /// <summary>They lie on the experience's gold, as the bottom bar's.</summary>
        [Test]
        public void XpAndItsName_RingedInTheShadowColor()
        {
            var view = Open();
            Canvas.ForceUpdateCanvases();
            foreach (var text in new[] { view.Xp, view.XpName })
            {
                text.SetText("12");
                text.ForceMeshUpdate();
                Assert.That(text.mesh.colors32, Does.Contain((Color32)_stage.Ui.Config.TextShadowColor), text.name);
            }
        }

        /// <summary>The window is taller than its content by the room under the check box; the content stays where it was.</summary>
        [Test]
        public void Stats_CheckBoxHasRoomAboveFrame()
        {
            var manifest = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"));
            var stats = manifest["stats"]!;
            var slider = stats["sliders"]!["slider"]!;
            float sliderTop = (float)stats["sliders"]!["y"]!.Last! + (float)slider["dy"]!;
            var view = Open();
            _layout.LayOut();

            var window = _layout.BoundsOf(view);
            var content = _layout.BoundsOf(view.Frame.Content);
            Assert.That(window.height, Is.EqualTo((float)stats["h"]!).Within(0.01f));
            Assert.That(window.yMax - content.yMax, Is.EqualTo((float)manifest["window"]!["content"]!["top"]!).Within(0.01f), "the content's top unmoved");
            Assert.That(content.yMax - _layout.BoundsOf(view.Search).yMax, Is.EqualTo(sliderTop).Within(0.01f), "the slider where it was");
            var box = _layout.BoundsOf(view.AutoAttack.image);
            Assert.That(content.yMax - box.yMax, Is.EqualTo((float)stats["autoAttack"]!["y"]!).Within(0.01f), "the check box under it");
            Assert.That(box.yMin - content.yMin, Is.EqualTo(8f).Within(0.01f), "its bottom 8 px above the window's inner edge");
        }

        /// <summary>The two check boxes stand in one row, in the base stats' columns, each label whole in its own.</summary>
        [Test]
        public void CheckBoxes_SideBySide_InTheColumns()
        {
            var stats = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["stats"]!;
            var view = Open();
            _layout.LayOut();

            var content = _layout.BoundsOf(view.Frame.Content);
            foreach (var (box, label, block) in new[] { (view.AutoAttack, view.AutoAttackName, "autoAttack"), (view.AutoLoot, view.AutoLootName, "autoLoot") })
            {
                var row = _layout.BoundsOf(box);
                Assert.That(row.xMin - content.xMin, Is.EqualTo((float)stats[block]!["x"]!).Within(0.01f), block);
                Assert.That(row.width, Is.EqualTo((float)stats[block]!["w"]!).Within(0.01f), block);
                Assert.That(content.yMax - _layout.BoundsOf(box.image).yMax, Is.EqualTo((float)stats[block]!["y"]!).Within(0.01f), block);
                Assert.That(_layout.IsInside(box, label), Is.True, block);
                Assert.That(label.preferredWidth, Is.LessThan(label.rectTransform.rect.width), block);
            }

            Assert.That(_layout.BoundsOf(view.AutoLoot).xMin, Is.EqualTo(_layout.BoundsOf(view.Mana).xMin).Within(0.01f));
            Assert.That(_layout.BoundsOf(view.AutoAttack).Overlaps(_layout.BoundsOf(view.AutoLoot)), Is.False);
        }

        [Test]
        public void StatsWindow_NoAllocationSteadyState()
        {
            var view = Open();
            var window = _stage.Windows.Open(WindowId.Stats, _hero);
            RefreshFrames(window, 10);
            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());

            // Sliders the player moved, held until a tick.
            view.Heal.value = 80f;
            view.Mana.value = 60f;
            RefreshFrames(window, 1);
            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());
            Assert.That((view.Heal.value, view.Mana.value), Is.EqualTo((80f, 60f)), "precondition");

            Sim.SetHealThreshold(_hero, 20);
            _stage.Refresh();
            Sim.Tick();
            _stage.Refresh();
            Assert.That(view.Heal.value, Is.EqualTo(20f), "the frames read");
        }

        private void RefreshFrames(IWindow window, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _stage.HealEdits.Send(_stage.Clock.Tick);
                _stage.ManaEdits.Send(_stage.Clock.Tick);
                window.Refresh(i);
            }
        }

        private string ValueOf(StatsView view, string stat)
        {
            return view.Rows.Single(row => row.Name.text == stat).Value.text;
        }

        private StatsView Open()
        {
            return _stage.Open<StatsView>(WindowId.Stats, _hero);
        }

        /// <summary>The left button pressed on the thumb, where it is.</summary>
        private PointerEventData Press(PixelSlider slider)
        {
            var pointer = new PointerEventData(null) { button = PointerEventData.InputButton.Left, position = slider.handleRect.position };
            pointer.pressPosition = pointer.position;
            slider.OnPointerDown(pointer);
            return pointer;
        }

        /// <summary>A point on the thumb's track, at a share of its width (the world canvas draws with no camera, so screen = world).</summary>
        private Vector2 PointOn(PixelSlider slider, float share)
        {
            var corners = new Vector3[4];
            ((RectTransform)slider.handleRect.parent).GetWorldCorners(corners);
            return Vector2.Lerp((corners[0] + corners[1]) / 2f, (corners[2] + corners[3]) / 2f, share);
        }

        private void AssertThumb(PixelSlider slider, string at)
        {
            var thumb = _layout.BoundsIn(slider, slider.handleRect);
            Assert.That(thumb.x, Is.EqualTo(Mathf.Round(thumb.x)).Within(0.001f), at);
            Assert.That(_layout.IsInside(slider, slider.handleRect), Is.True, at);
            Assert.That(thumb.size, Is.EqualTo(new Vector2(7f, 12f)), at);
        }
    }
}
