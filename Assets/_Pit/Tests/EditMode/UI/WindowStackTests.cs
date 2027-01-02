using System;
using System.Linq;
using NUnit.Framework;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Stats;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    public sealed class WindowStackTests
    {
        private UiStage _stage = null!;
        private WindowId _global;
        private WindowId _otherGlobal;
        private WindowId _inventory;
        private WindowId _skills;
        private WindowStack _stack = null!;
        private Entity _hero;
        private Entity _other;

        [SetUp]
        public void SetUp()
        {
            _stage = new UiStage();
            _global = _stage.Add(1010, WindowKind.Global);
            _otherGlobal = _stage.Add(1020, WindowKind.Global);
            _inventory = _stage.Add(1030, WindowKind.Character);
            _skills = _stage.Add(1040, WindowKind.Character);
            _stack = _stage.CreateStack();
            _hero = _stage.World.EntityManager.CreateEntity();
            _other = _stage.World.EntityManager.CreateEntity();
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        /// <summary>The windows are batched apart from the bar and the group panel, which change every tick; they still take the pointer.</summary>
        [Test]
        public void WindowsLayer_IsNestedCanvas()
        {
            Open(_inventory, _hero);

            var layer = Views()[0].transform.parent;
            Assert.That(layer.GetComponent<Canvas>(), Is.Not.Null);
            Assert.That(layer.GetComponent<Canvas>().overrideSorting, Is.False, "drawn in its place among the canvas's children");
            Assert.That(layer.GetComponent<UnityEngine.UI.GraphicRaycaster>(), Is.Not.Null);
        }

        /// <summary>Review fixes Task 2: the root canvas's Pixel Perfect would snap every graphic of every window again at each batching.</summary>
        [Test]
        public void WindowsLayer_OverridesPixelPerfectOff()
        {
            _stage.Canvas.pixelPerfect = true;

            var layer = _stack.Layer.GetComponent<Canvas>();

            Assert.That(layer.overridePixelPerfect, Is.True);
            Assert.That(layer.pixelPerfect, Is.False);
        }

        [Test]
        public void OpenGlobal_ClosesOtherGlobal()
        {
            var inventory = Open(_inventory, _hero);
            var first = Open(_global);

            Open(_otherGlobal);

            Assert.That(_stack.IsOpen(_global), Is.False);
            Assert.That(first.Closes, Is.EqualTo(1));
            Assert.That(first.View.gameObject.activeSelf, Is.False, "its view is hidden in the pool");
            Assert.That(_stack.IsOpen(_otherGlobal), Is.True);
            Assert.That(inventory.Closes, Is.Zero, "character windows stay open beside a global one");
        }

        /// <summary>A window closed by its id, wherever it is in the focus order; one that isn't open is left alone.</summary>
        [Test]
        public void CloseById_ClosesOnlyThatWindow_AnyPlace()
        {
            var inventory = Open(_inventory, _hero);
            var global = Open(_global);
            var skills = Open(_skills, _hero);

            _stack.Close(_global);
            _stack.Close(_inventory, _other);

            Assert.That((global.Closes, inventory.Closes, skills.Closes), Is.EqualTo((1, 0, 0)));
            Assert.That((_stack.IsOpen(_global), _stack.IsOpen(_inventory, _hero), _stack.IsOpen(_skills, _hero)), Is.EqualTo((false, true, true)));
        }

        /// <summary>Decision 32: a free window stays open beside any global one and closes none.</summary>
        [Test]
        public void FreeWindow_OpeningAGlobalWindow_KeepsIt_AndItClosesNone()
        {
            var free = _stage.Add(1050, WindowKind.Free);
            var stack = Restack();
            var global = (TestWindow)stack.Open(_global);

            var window = (TestWindow)stack.Open(free);
            Assert.That(stack.IsOpen(_global), Is.True, "opening it closes no global window");
            stack.Open(_otherGlobal);

            Assert.That(stack.IsOpen(free), Is.True, "a global window keeps it");
            Assert.That(window.Closes, Is.Zero);
            Assert.That((stack.IsOpen(_global), stack.IsOpen(_otherGlobal), global.Closes), Is.EqualTo((false, true, 1)), "globals still close each other");
        }

        /// <summary>
        /// The quests window's first place: the screen's right edge, its top UiConfig.FreeWindowFirstPlace under the
        /// screen's (under the top bar), so at 1920x1080 (960x540 canvas units) it stands clear of the stash at its own.
        /// </summary>
        [Test]
        public void FreeWindow_FirstPlace_RightEdgeUnderTopBar_ClearOfTheStashAt1920()
        {
            var free = _stage.Add(1050, WindowKind.Free);
            var stashId = _stage.Add((int)WindowId.Stash, WindowKind.Global);
            var stack = Restack();
            var canvas = new Vector2(960f, 540f);
            ((RectTransform)_stage.Canvas.transform).sizeDelta = canvas;
            SizePrefab(free, new Vector2(436f, 286f));
            SizePrefab(stashId, new Vector2(376f, 411f));
            Assert.That(_stage.Config.FreeWindowFirstPlace, Is.EqualTo(new Vector2(0f, 22f)), "the manifest's quests.firstPlace");

            var stash = ((TestWindow)stack.Open(stashId)).View.Rect;
            var window = ((TestWindow)stack.Open(free)).View.Rect;

            var corner = TopOf(window);
            Assert.That(corner.x + window.rect.width, Is.EqualTo(canvas.x / 2f), "at the right edge");
            Assert.That(corner.y, Is.EqualTo(canvas.y / 2f - 22f), "its top under the top bar");
            AssertAboveBar(window, canvas.x, canvas.y, "the free window");
            float stashRight = TopOf(stash).x + stash.rect.width;
            Assert.That(corner.x, Is.GreaterThanOrEqualTo(stashRight), "clear of the stash");
        }

        /// <summary>
        /// While the training lasts, a character's window beside the stash opens under the quest plate and the stash stays where it is; the
        /// stash's own window keeps in line with it, and one the player has put somewhere opens there.
        /// </summary>
        [Test]
        public void CharacterWindowBesideStash_UnderThePlateWhileItIsThere_ElseInLine()
        {
            var stashId = _stage.Add((int)WindowId.Stash, WindowKind.Global);
            var stack = Restack();
            var owner = _stage.World.EntityManager.CreateEntity(typeof(Pit.Sim.Items.SharedStash));
            float screenTop = _stage.ScreenSize.y / 2f;
            var stash = ((TestWindow)stack.Open(stashId)).View.Rect;
            var stashCorner = TopOf(stash);

            var after = (TestWindow)stack.Open(_inventory, _hero);
            Assert.That(TopOf(after.View.Rect), Is.EqualTo(stashCorner + new Vector2(stash.rect.width, 0f)), "after the training");
            stack.Close(after);

            _stage.Training.HasPlate = true;
            var bag = (TestWindow)stack.Open(_inventory, _hero);
            Assert.That(TopOf(bag.View.Rect), Is.EqualTo(new Vector2(stashCorner.x + stash.rect.width, screenTop - _stage.Config.TrainingWindowFirstPlace.y)));
            Assert.That(TopOf(stash), Is.EqualTo(stashCorner));

            var own = (TestWindow)stack.Open(_skills, owner);
            Assert.That(TopOf(own.View.Rect).y, Is.EqualTo(stashCorner.y), "the stash's own");

            _stage.DragTitle(bag.View, new Vector2(-40f, 60f));
            var put = TopOf(bag.View.Rect);
            stack.Close(bag);
            Assert.That(TopOf(((TestWindow)stack.Open(_inventory, _hero)).View.Rect), Is.EqualTo(put), "where it was put");

            stack.Close(_inventory, _hero);
            stack.Close(own);
            _stage.DragTitle(((TestWindow)stack.Open(stashId)).View, new Vector2(0f, -UiStage.Scale * 2f * _stage.Config.TrainingWindowFirstPlace.y));
            Assert.That(TopOf(stash).y, Is.LessThan(screenTop - _stage.Config.TrainingWindowFirstPlace.y), "precondition: the stash is under the plate");
            Assert.That(TopOf(((TestWindow)stack.Open(_inventory, _other)).View.Rect).y, Is.EqualTo(TopOf(stash).y), "in line with a stash put lower");
        }

        /// <summary>
        /// On a narrow screen a building's window in the middle would cover the quest plate: it first opens left of it, on the screen though
        /// too wide for that. After the training, and where the player has put it, it stays.
        /// </summary>
        [TestCase(520f, 23f)]
        [TestCase(600f, 0f)]
        public void GlobalWindow_FirstPlace_LeftOfThePlateWhileItIsThere(float width, float left)
        {
            var canvas = new Vector2(720f, 540f);
            ((RectTransform)_stage.Canvas.transform).sizeDelta = canvas;
            SizePrefab(_global, new Vector2(width, 409f));
            var view = ((TestWindow)_stack.Open(_global)).View;
            var middle = TopOf(view.Rect);
            Assert.That(middle.x, Is.EqualTo(-width / 2f), "after the training");
            _stack.Close(_global);

            _stage.Training.HasPlate = true;
            view = ((TestWindow)_stack.Open(_global)).View;
            Assert.That(TopOf(view.Rect), Is.EqualTo(new Vector2(left - (canvas.x / 2f), middle.y)));

            _stage.DragTitle(view, new Vector2(UiStage.Scale * 50f, 0f));
            var put = TopOf(view.Rect);
            Assert.That(put.x + width, Is.GreaterThan((canvas.x / 2f) - _stage.Training.PlateReach), "precondition: over the plate");
            _stack.Close(_global);
            Assert.That(TopOf(((TestWindow)_stack.Open(_global)).View.Rect), Is.EqualTo(put), "where it was put");
        }

        /// <summary>One low enough to stand under the plate stays in the middle.</summary>
        [Test]
        public void GlobalWindow_UnderThePlate_StaysInTheMiddle()
        {
            ((RectTransform)_stage.Canvas.transform).sizeDelta = new Vector2(720f, 540f);
            SizePrefab(_global, new Vector2(520f, 200f));
            _stage.Training.HasPlate = true;

            Assert.That(TopOf(((TestWindow)_stack.Open(_global)).View.Rect), Is.EqualTo(new Vector2(-260f, 100f)));
        }

        /// <summary>
        /// The wiki's first place is the middle of the screen, though it is a free window; on a screen too narrow for it beside the quest
        /// plate, left of the plate. Another free window keeps its own place under the plate.
        /// </summary>
        [TestCase(960f, -260f)]
        [TestCase(720f, -337f)]
        public void FirstPlace_WithTheQuestPlate_IsClearOfIt(float canvasWidth, float left)
        {
            ((RectTransform)_stage.Canvas.transform).sizeDelta = new Vector2(canvasWidth, 540f);
            var wiki = _stage.Add((int)WindowId.Wiki, WindowKind.Free);
            SizePrefab(wiki, new Vector2(520f, 409f));
            var other = _stage.Add(1050, WindowKind.Free);
            var stack = Restack();
            var middle = TopOf(((TestWindow)stack.Open(wiki)).View.Rect);
            Assert.That(middle.x, Is.EqualTo(-260f), "after the training");
            stack.Close(wiki);

            _stage.Training.HasPlate = true;
            var view = ((TestWindow)stack.Open(wiki)).View.Rect;
            Assert.That(TopOf(view), Is.EqualTo(new Vector2(left, middle.y)));
            Assert.That(TopOf(view).x + view.rect.width, Is.LessThanOrEqualTo((canvasWidth / 2f) - _stage.Training.PlateReach));

            var free = ((TestWindow)stack.Open(other)).View.Rect;
            Assert.That(TopOf(free), Is.EqualTo(new Vector2((canvasWidth / 2f) - free.rect.width, 270f - _stage.Config.TrainingWindowFirstPlace.y)));
        }

        /// <summary>Esc closes the one in front first; a character window never cascades from it nor opens beside it.</summary>
        [Test]
        public void FreeWindow_EscClosesFocusedFirst_NoCharacterWindowCascadesFromIt()
        {
            var free = _stage.Add(1050, WindowKind.Free);
            var stack = Restack();
            stack.Open(_global);
            stack.Open(free);

            stack.TryCloseFocused();
            Assert.That((stack.IsOpen(free), stack.IsOpen(_global)), Is.EqualTo((false, true)), "the free window was in front");
            stack.Open(free);
            stack.Focus(((TestWindow)stack.Open(_global)).View);
            stack.TryCloseFocused();
            Assert.That((stack.IsOpen(free), stack.IsOpen(_global)), Is.EqualTo((true, false)), "the global window was in front");

            var inventory = ((TestWindow)stack.Open(_inventory, _hero)).View.Rect;
            Assert.That(inventory.anchoredPosition, Is.EqualTo(Vector2.zero), "in the middle, as with nothing open");
            var skills = ((TestWindow)stack.Open(_skills, _hero)).View.Rect;
            Assert.That(TopOf(skills), Is.EqualTo(TopOf(inventory) + new Vector2(_stage.Config.WindowCascade, -_stage.Config.WindowCascade)), "cascaded from the character window");
        }

        [Test]
        public void OpenCharacterWindow_TwoCharacters_BothOpen()
        {
            Open(_inventory, _hero);
            Open(_inventory, _other);
            Open(_skills, _hero);

            Assert.That(_stack.IsOpen(_inventory, _hero), Is.True);
            Assert.That(_stack.IsOpen(_inventory, _other), Is.True);
            Assert.That(_stack.IsOpen(_skills, _hero), Is.True);
            Assert.That(_stack.IsOpen(_skills, _other), Is.False);
        }

        [Test]
        public void Toggle_FrontCloses_BehindFocuses_ClosedOpens()
        {
            _stack.Toggle(_inventory, _hero);
            _stack.Toggle(_inventory, _other);
            Assert.That(_stack.IsOpen(_inventory, _hero) && _stack.IsOpen(_inventory, _other), Is.True, "closed ones open");
            var hers = Open(_inventory, _hero);
            var theirs = Open(_inventory, _other);

            _stack.Toggle(_inventory, _hero);
            Assert.That(_stack.IsFocused(hers), Is.True, "one behind comes to the front");
            Assert.That(_stack.IsFocused(theirs), Is.False);
            Assert.That(hers.Closes + theirs.Closes, Is.Zero);

            _stack.Toggle(_inventory, _hero);
            Assert.That(hers.Closes, Is.EqualTo(1), "the front one closes");
            Assert.That(_stack.IsFocused(hers), Is.False);
            Assert.That(_stack.IsFocused(theirs), Is.True);

            _stack.Toggle(_global);
            _stack.Toggle(_global);
            Assert.That(_stack.IsOpen(_global), Is.False);
        }

        /// <summary>A window the training has not come to opens by no way that asks; one that is open still closes.</summary>
        [Test]
        public void NotShownYet_NeitherToggleNorTryOpenOpensIt_AnOpenOneCloses()
        {
            _stage.Training.Hidden.Add(_inventory);

            _stack.Toggle(_inventory, _hero);
            Assert.That((_stack.CanOpen(_inventory), _stack.TryOpen(_inventory, _hero), _stack.IsOpen(_inventory, _hero)), Is.EqualTo((false, false, false)));
            Assert.That(_stack.CanOpen(_skills), Is.True, "another one");

            _stage.Training.Hidden.Clear();
            _stack.Toggle(_inventory, _hero);
            _stage.Training.Hidden.Add(_inventory);
            _stack.Toggle(_inventory, _hero);
            Assert.That(_stack.IsOpen(_inventory, _hero), Is.False);
        }

        [Test]
        public void SecondCharacterWindow_OpensCascaded_OnScreen()
        {
            var step = new Vector2(_stage.Config.WindowCascade, -_stage.Config.WindowCascade);
            Open(_global).View.Rect.anchoredPosition = new Vector2(50f, 50f);
            var first = Open(_inventory, _hero).View.Rect;
            Assert.That(first.anchoredPosition, Is.EqualTo(Vector2.zero), "a global window doesn't count");
            var second = Open(_skills, _hero).View.Rect;
            Assert.That(second.anchoredPosition, Is.EqualTo(step));

            // Focused, the first one still isn't the newest.
            Open(_inventory, _hero);
            second.anchoredPosition = new Vector2(395f, -245f);
            var third = Open(_inventory, _other).View.Rect;
            var corner = (_stage.ScreenSize - third.rect.size) / 2f;
            Assert.That(third.anchoredPosition, Is.EqualTo(new Vector2(corner.x, -corner.y + BarHeight())), "wholly on the screen, above the bar");
        }

        [Test]
        public void PlacedWindow_OpensWherePut_OverCascade()
        {
            var first = Open(_inventory, _hero);
            _stage.DragTitle(first.View, new Vector2(100f, 60f));
            var place = first.View.Rect.anchoredPosition;
            _stack.Close(first);
            Open(_skills, _hero);

            Assert.That(Open(_inventory, _hero).View.Rect.anchoredPosition, Is.EqualTo(place));
        }

        /// <summary>A window that grows from its bottom (the enhancement window with many bonuses), put while grown, reopens with its title where it was put.</summary>
        [Test]
        public void GrownWindow_Put_ReopensWithTitleWherePut()
        {
            var first = Open(_inventory, _hero);
            Grow(first.View.Rect);
            _stage.DragTitle(first.View, new Vector2(100f, 60f));
            var top = TopOf(first.View.Rect);
            _stack.Close(first);

            var again = Open(_inventory, _hero);
            Grow(again.View.Rect);

            Assert.That(TopOf(again.View.Rect), Is.EqualTo(top));
        }

        [Test]
        public void OpenSameCharacterWindow_BringsToFront_NoSecondInstance()
        {
            var first = Open(_inventory, _hero);
            Open(_inventory, _other);

            var again = Open(_inventory, _hero);

            Assert.That(again, Is.SameAs(first));
            Assert.That(Views().Length, Is.EqualTo(2));
            Assert.That(Views().Last(), Is.SameAs(first.View), "drawn last, so in front");
            _stack.TryCloseFocused();
            Assert.That(_stack.IsOpen(_inventory, _hero), Is.False, "the one just opened again closes first");
            Assert.That(_stack.IsOpen(_inventory, _other), Is.True);
        }

        [Test]
        public void Focus_BringsWindowToFront_OverEarlierOnes()
        {
            var first = Open(_inventory, _hero);
            var second = Open(_skills, _hero);
            var third = Open(_global);

            _stack.Focus(first.View);
            Assert.That(Views(), Is.EqualTo(new[] { second.View, third.View, first.View }));

            _stack.Focus(second.View);
            Assert.That(Views(), Is.EqualTo(new[] { third.View, first.View, second.View }));
        }

        [Test]
        public void Esc_ClosesInFocusOrder()
        {
            var first = Open(_inventory, _hero);
            Open(_skills, _hero);
            Open(_global);
            _stack.Focus(first.View);

            _stack.TryCloseFocused();
            Assert.That(_stack.IsOpen(_inventory, _hero), Is.False, "the focused one");
            _stack.TryCloseFocused();
            Assert.That(_stack.IsOpen(_global), Is.False, "then the one focused before: the last opened");
            Assert.That(_stack.IsOpen(_skills, _hero), Is.True);
        }

        [Test]
        public void Focus_OfNoOpenWindow_KeepsOrder()
        {
            var first = Open(_inventory, _hero);
            var second = Open(_skills, _hero);
            var stranger = Object.Instantiate(first.View);
            try
            {
                _stack.Focus(stranger);

                Assert.That(Views(), Is.EqualTo(new[] { first.View, second.View }));
            }
            finally
            {
                Object.DestroyImmediate(stranger.gameObject);
            }
        }

        /// <summary>The tooltip and the dragged icon put themselves last on the canvas; the bar and the group panel first.</summary>
        [Test]
        public void Windows_StayOverTheBar_UnderTheTooltip()
        {
            var bar = AddToCanvas("Bar");
            bar.SetAsFirstSibling();
            var tooltip = AddToCanvas("Tooltip");

            var first = Open(_inventory, _hero);
            Open(_skills, _hero);
            _stack.Focus(first.View);
            Open(_skills, _hero);

            foreach (var view in Views())
            {
                var onCanvas = view.transform;
                while (onCanvas.parent != _stage.Canvas.transform)
                {
                    onCanvas = onCanvas.parent;
                }

                Assert.That(onCanvas.GetSiblingIndex(), Is.GreaterThan(bar.GetSiblingIndex()).And.LessThan(tooltip.GetSiblingIndex()));
            }
        }

        [Test]
        public void CloseFocused_ClosesLastOpened_ThenNext()
        {
            Open(_inventory, _hero);
            Open(_global);

            _stack.TryCloseFocused();
            Assert.That(_stack.IsOpen(_global), Is.False);
            Assert.That(_stack.IsOpen(_inventory, _hero), Is.True);

            _stack.TryCloseFocused();
            Assert.That(_stack.IsOpen(_inventory, _hero), Is.False);
            Assert.That(Views(), Is.Empty);

            Assert.That(() => _stack.TryCloseFocused(), Throws.Nothing, "with none open it does nothing");
        }

        /// <summary>Review Focus 3: a closed window's Refresh is never called again.</summary>
        [Test]
        public void ClosedWindow_DoesNotRead()
        {
            var closed = Open(_inventory, _hero);
            var open = Open(_skills, _hero);
            _stack.Refresh(0f);
            Assert.That(closed.Refreshes, Is.EqualTo(1), "precondition: an open window reads");

            _stack.Close(closed);
            _stack.Refresh(0f);

            Assert.That(closed.Refreshes, Is.EqualTo(1));
            Assert.That(closed.Closes, Is.EqualTo(1));
            Assert.That(open.Refreshes, Is.EqualTo(2));
        }

        [Test]
        public void Close_Twice_ClosesOnce()
        {
            var window = Open(_inventory, _hero);

            _stack.Close(window);
            _stack.Close(window);

            Assert.That(window.Closes, Is.EqualTo(1));
        }

        [Test]
        public void CloseButton_ClosesItsWindow()
        {
            var window = Open(_inventory, _hero);
            Open(_skills, _hero);

            window.View.CloseButton.onClick.Invoke();

            Assert.That(_stack.IsOpen(_inventory, _hero), Is.False);
            Assert.That(_stack.IsOpen(_skills, _hero), Is.True);
        }

        /// <summary>Its entity no longer exists: closed on the next refresh, without reading.</summary>
        [Test]
        public void CharacterWindow_CharacterGone_Closes()
        {
            var gone = Open(_inventory, _hero);
            var kept = Open(_inventory, _other);

            _stage.World.EntityManager.DestroyEntity(_hero);
            _stack.Refresh(0f);

            Assert.That(_stack.IsOpen(_inventory, _hero), Is.False);
            Assert.That(gone.Closes, Is.EqualTo(1));
            Assert.That(gone.Refreshes, Is.Zero);
            Assert.That(kept.Refreshes, Is.EqualTo(1));
        }

        /// <summary>Only of a character that no longer exists: a window merely closed keeps its place for the next opening.</summary>
        [Test]
        public void Positions_CharacterGone_EntryDropped()
        {
            foreach (var (id, character) in new[] { (_inventory, _hero), (_skills, _hero), (_inventory, _other) })
            {
                _stage.DragTitle(Open(id, character).View, new Vector2(40f, -20f));
            }

            _stack.Close(_inventory, _hero);
            _stack.Close(_inventory, _other);
            _stack.Refresh(0f);
            Assert.That(_stack.PositionCount, Is.EqualTo(3), "closed windows keep their places");

            _stage.World.EntityManager.DestroyEntity(_hero);
            _stack.Refresh(1f);

            Assert.That(_stack.IsOpen(_skills, _hero), Is.False);
            Assert.That(_stack.PositionCount, Is.EqualTo(1), "both of the gone character's places, the other's kept");
        }

        /// <summary>A character dismissed with its windows closed: its places go when the next one is stored.</summary>
        [Test]
        public void Positions_CharacterGoneWithNoWindowOpen_DroppedAtTheNextPlace()
        {
            foreach (var id in new[] { _inventory, _skills })
            {
                _stage.DragTitle(Open(id, _hero).View, new Vector2(40f, -20f));
                _stack.Close(id, _hero);
            }

            _stage.DragTitle(Open(_global).View, new Vector2(40f, -20f));
            _stage.World.EntityManager.DestroyEntity(_hero);
            _stack.Refresh(0f);

            _stage.DragTitle(Open(_inventory, _other).View, new Vector2(40f, -20f));

            Assert.That(_stack.PositionCount, Is.EqualTo(2), "the global window's and the other's");
        }

        [Test]
        public void Open_IdWithoutFactory_Throws()
        {
            Assert.That(() => _stack.Open((WindowId)9990), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("factory"));
        }

        [Test]
        public void Open_IdWithoutPrefab_Throws()
        {
            var id = _stage.AddFactory(1050, WindowKind.Global).Id;
            _stack = _stage.CreateStack();

            Assert.That(() => _stack.Open(id), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("prefab"));
        }

        [Test]
        public void Open_FactoryThrows_LeavesNoView()
        {
            var open = Open(_global);
            _stage.Factories[1].Failure = new NotSupportedException();

            Assert.That(() => _stack.Open(_otherGlobal), Throws.TypeOf<NotSupportedException>());

            Assert.That(Views(), Is.EqualTo(new[] { open.View }));
            Assert.That(_stack.IsOpen(_otherGlobal), Is.False);
        }

        /// <summary>A controller reaches the stack through the opener its factory was given.</summary>
        [Test]
        public void Window_OpensAndClosesAnother()
        {
            var first = Open(_inventory, _hero);

            var second = (TestWindow)first.Windows.Open(_skills, _hero);
            Assert.That(_stack.IsOpen(_skills, _hero), Is.True);
            Assert.That(first.Windows.IsOpen(_skills, _hero), Is.True);

            first.Windows.Close(second);
            Assert.That(_stack.IsOpen(_skills, _hero), Is.False);
            Assert.That(second.Closes, Is.EqualTo(1));
        }

        [Test]
        public void Refresh_WindowClosesItself()
        {
            var before = Open(_inventory, _hero);
            var closing = Open(_skills, _hero);
            var after = Open(_inventory, _other);
            closing.Refreshed = () => _stack.Close(closing);

            _stack.Refresh(0f);
            _stack.Refresh(0f);

            Assert.That(closing.Refreshes, Is.EqualTo(1));
            Assert.That(before.Refreshes, Is.EqualTo(2));
            Assert.That(after.Refreshes, Is.EqualTo(2));
        }

        /// <summary>Whichever is refreshed first closes all; none of the others is refreshed after it was closed.</summary>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void Refresh_WindowClosesAll(int closer)
        {
            var windows = new[] { Open(_inventory, _hero), Open(_skills, _hero), Open(_inventory, _other) };
            int refreshesWhenClosed = 0;
            windows[closer].Refreshed = () =>
            {
                foreach (var window in windows)
                {
                    _stack.Close(window);
                }

                refreshesWhenClosed = windows.Sum(window => window.Refreshes);
            };

            _stack.Refresh(0f);
            _stack.Refresh(0f);

            Assert.That(windows.Sum(window => window.Refreshes), Is.EqualTo(refreshesWhenClosed));
            Assert.That(windows.Select(window => window.Refreshes), Has.All.LessThanOrEqualTo(1));
            Assert.That(Views(), Is.Empty);
        }

        /// <summary>Opening brings an open window to the list's end: it is still refreshed once, and so are the others.</summary>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void Refresh_WindowReopensAnother_EachOnce(int opener)
        {
            var windows = new[] { Open(_inventory, _hero), Open(_skills, _hero), Open(_inventory, _other) };
            windows[opener].Refreshed = () =>
            {
                _stack.Open(_inventory, _hero);
                _stack.Open(_skills, _hero);
            };

            _stack.Refresh(0f);

            Assert.That(windows.Select(window => window.Refreshes), Has.All.EqualTo(1));
        }

        [Test]
        public void Refresh_WindowOpensNewOne_RefreshedFromTheNextFrame()
        {
            var window = Open(_inventory, _hero);
            TestWindow? opened = null;
            window.Refreshed = () => opened ??= Open(_skills, _hero);

            _stack.Refresh(0f);
            Assert.That(opened!.Refreshes, Is.Zero);
            _stack.Refresh(0f);

            Assert.That(opened.Refreshes, Is.EqualTo(1));
            Assert.That(window.Refreshes, Is.EqualTo(2));
        }

        [Test]
        public void Refresh_AllocatesNothing()
        {
            Open(_inventory, _hero);
            Open(_skills, _hero);
            Open(_global);
            _stack.Refresh(0f);

            Assert.That(() => _stack.Refresh(0f), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Dispose_ClosesEveryWindow()
        {
            var first = Open(_inventory, _hero);
            var second = Open(_global);

            _stack.Dispose();

            Assert.That(first.Closes, Is.EqualTo(1));
            Assert.That(second.Closes, Is.EqualTo(1));
            Assert.That(Views(), Is.Empty);
        }

        /// <summary>At scene unload the canvas goes before the scope is disposed.</summary>
        [Test]
        public void Dispose_CanvasGone_StillCloses()
        {
            _stack.Prewarm();
            var first = Open(_inventory, _hero);
            var second = Open(_global);
            _stack.Close(Open(_skills, _hero));
            Object.DestroyImmediate(_stage.Canvas.gameObject);

            Assert.That(() => _stack.Dispose(), Throws.Nothing, "the pooled views went with the scene");

            Assert.That(first.Closes, Is.EqualTo(1));
            Assert.That(second.Closes, Is.EqualTo(1));
        }

        [Test]
        public void Prewarm_BuildsOneHiddenViewPerWindowIdWithFactory_Prepared()
        {
            _stack.Prewarm();

            var views = AllViews();
            Assert.That(views.Length, Is.EqualTo(4), "one per id");
            Assert.That(views.Select(view => view.gameObject.activeSelf), Has.All.False);
            Assert.That(_stage.Factories.Select(factory => factory.Prepares), Has.All.EqualTo(1));
            Assert.That(views.Select(view => view.TitleBand.GetComponents<WindowDrag>().Length), Has.All.EqualTo(1), "movable once made");
            Assert.That(_stack.IsOpen(_global) || _stack.IsOpen(_inventory, _hero), Is.False);
        }

        [Test]
        public void Open_AfterPrewarm_InstantiatesNothing()
        {
            _stack.Prewarm();
            var pooled = AllViews();

            var opened = new[] { Open(_inventory, _hero), Open(_skills, _hero), Open(_global), Open(_otherGlobal) };

            Assert.That(AllViews(), Is.EquivalentTo(pooled));
            Assert.That(opened.Select(window => window.View), Is.SubsetOf(pooled));
            Assert.That(_stage.Factories.Select(factory => factory.Prepares), Has.All.EqualTo(1));
        }

        [Test]
        public void Close_HidesViewInPool_ReopenTakesSameView()
        {
            var first = Open(_inventory, _hero);
            var view = first.View;

            _stack.Close(first);
            Assert.That(view != null, Is.True, "not destroyed");
            Assert.That(view!.gameObject.activeSelf, Is.False);

            var again = Open(_inventory, _other);
            Assert.That(again.View, Is.SameAs(view));
            Assert.That(view.gameObject.activeSelf, Is.True);
            Assert.That(_stage.Factories[2].Prepares, Is.EqualTo(1), "prepared once");
            Assert.That(Views().Last(), Is.SameAs(view), "in front");
        }

        [Test]
        public void TwoOpenOfOneId_SecondMade_BothPooledOnClose()
        {
            _stack.Prewarm();
            var hers = Open(_inventory, _hero);
            var theirs = Open(_inventory, _other);
            Assert.That(theirs.View, Is.Not.SameAs(hers.View));
            Assert.That(_stage.Factories[2].Prepares, Is.EqualTo(2), "the second one made");

            _stack.Close(hers);
            _stack.Close(theirs);
            Assert.That(new[] { hers.View, theirs.View }.Select(view => view.gameObject.activeSelf), Has.All.False);

            var views = new[] { Open(_inventory, _hero).View, Open(_inventory, _other).View };
            Assert.That(views, Is.EquivalentTo(new[] { hers.View, theirs.View }));
            Assert.That(_stage.Factories[2].Prepares, Is.EqualTo(2));
        }

        [Test]
        public void Reopen_PlacedAtItsWindowsPosition_NotPooledViewsLast()
        {
            var first = Open(_inventory, _hero);
            _stage.DragTitle(first.View, new Vector2(100f, 60f));
            var place = first.View.Rect.anchoredPosition;
            _stack.Close(first);

            var others = Open(_inventory, _other);
            Assert.That(others.View, Is.SameAs(first.View));
            Assert.That(others.View.Rect.anchoredPosition, Is.EqualTo(Vector2.zero), "centered, as never placed");
            _stack.Close(others);

            Assert.That(Open(_inventory, _hero).View.Rect.anchoredPosition, Is.EqualTo(place));
        }

        /// <summary>
        /// The shipped inventory's and skills window's sizes on the canvases of 1366x768 (scale 1) and 1920x1080 (scale 2):
        /// the first opens in the middle and the second cascaded from it, each wholly on the screen and above the bottom bar.
        /// </summary>
        [TestCase(1366f, 768f)]
        [TestCase(960f, 540f)]
        public void FirstPlace_CenteredAndCascaded_StaysAboveBottomBar(float width, float height)
        {
            ((RectTransform)_stage.Canvas.transform).sizeDelta = new Vector2(width, height);
            SizePrefab(_inventory, new Vector2(424f, 266f));
            SizePrefab(_skills, new Vector2(380f, 401f));

            var skillsAlone = Open(_skills, _hero).View.Rect;
            AssertAboveBar(skillsAlone, width, height, "centered");
            Assert.That(skillsAlone.anchoredPosition.x, Is.Zero, "still in the middle across");
            _stack.Close(_stack.Open(_skills, _hero));

            var inventory = Open(_inventory, _other).View.Rect;
            var skills = Open(_skills, _other).View.Rect;

            AssertAboveBar(inventory, width, height, "the inventory");
            AssertAboveBar(skills, width, height, "the skills window cascaded from it");
        }

        /// <summary>A window taller than the room over the bar still opens wholly on the screen, its top at the screen's.</summary>
        [Test]
        public void FirstPlace_TallerThanRoomOverBar_WhollyOnScreen()
        {
            SizePrefab(_inventory, new Vector2(200f, _stage.ScreenSize.y - BarHeight() + 10f));

            var window = Open(_inventory, _hero).View.Rect;

            var (bottom, top) = Span(window);
            Assert.That(bottom, Is.GreaterThanOrEqualTo(-_stage.ScreenSize.y / 2f - 0.01f));
            Assert.That(top, Is.LessThanOrEqualTo(_stage.ScreenSize.y / 2f + 0.01f));
        }

        /// <summary>Its size comes back too: a window grown on its last opening starts from the prefab's.</summary>
        [Test]
        public void Reopen_ForCharacterNeverPlaced_NothingElseOpen_OpensCentered()
        {
            var first = Open(_inventory, _hero);
            var size = first.View.Rect.sizeDelta;
            Grow(first.View.Rect);
            _stage.DragTitle(first.View, new Vector2(100f, 60f));
            _stack.Close(first);

            var again = Open(_inventory, _other).View.Rect;

            Assert.That(again.sizeDelta, Is.EqualTo(size));
            Assert.That(again.anchoredPosition, Is.EqualTo(Vector2.zero));
        }

        /// <summary>One drag on the title: the last opening's would put its character's window where this one is dragged.</summary>
        [Test]
        public void Reopen_DragTitleOnce_MovesByPointerOnly()
        {
            _stack.Close(Open(_inventory, _hero));
            var others = Open(_inventory, _other);

            _stage.DragTitle(others.View, new Vector2(100f, 60f));

            Assert.That(others.View.TitleBand.GetComponents<WindowDrag>().Length, Is.EqualTo(1));
            Assert.That(others.View.Rect.anchoredPosition, Is.EqualTo(new Vector2(50f, 30f)), "by the pointer over the scale");
            _stack.Close(others);
            Assert.That(Open(_inventory, _hero).View.Rect.anchoredPosition, Is.EqualTo(Vector2.zero), "the hero's window was never put");
        }

        [Test]
        public void CreateThrows_ViewBackInPool_NothingOpen()
        {
            _stack.Prewarm();
            var pooled = AllViews();
            _stage.Factories[2].Failure = new NotSupportedException();

            Assert.That(() => _stack.Open(_inventory, _hero), Throws.TypeOf<NotSupportedException>());

            Assert.That(_stack.IsOpen(_inventory, _hero), Is.False);
            Assert.That(Views(), Is.Empty);
            Assert.That(AllViews(), Is.EquivalentTo(pooled));
            _stage.Factories[2].Failure = null;
            Assert.That(pooled, Does.Contain(Open(_inventory, _hero).View));
            Assert.That(AllViews(), Is.EquivalentTo(pooled), "the view went back and is taken again");
        }

        [Test]
        public void ForgetThrows_ViewBackInPool_NothingOpen()
        {
            _stack.Prewarm();
            var pooled = AllViews();
            var view = _stage.Factories[2].Prepared!;
            // A part whose Forget throws: a stats view none of whose parts were set (an editor-only test assembly can't
            // add a MonoBehaviour of its own). Added before the view's first opening, which collects its parts.
            var part = view.gameObject.AddComponent<StatsView>();

            Assert.That(() => _stack.Open(_inventory, _hero), Throws.Exception);

            Assert.That(_stack.IsOpen(_inventory, _hero), Is.False);
            Assert.That(Views(), Is.Empty);
            Assert.That(AllViews(), Is.EquivalentTo(pooled));
            Assert.That(view.gameObject.activeSelf, Is.False, "hidden in its pool");
            part.Heal = view.Content.gameObject.AddComponent<PixelSlider>();
            part.Mana = part.Heal;
            part.Search = part.Heal;
            Assert.That(Open(_inventory, _hero).View, Is.SameAs(view), "the view went back and is taken again");
            Assert.That(AllViews(), Is.EquivalentTo(pooled));
        }

        [Test]
        public void PrepareThrows_InstanceDestroyed_NothingLeaks()
        {
            _stage.Factories[2].PrepareFailure = new NotSupportedException();

            Assert.That(() => _stack.Open(_inventory, _hero), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => _stack.Prewarm(), Throws.TypeOf<NotSupportedException>());

            Assert.That(AllViews().Length, Is.EqualTo(2), "only the ids prepared before it in the prewarm");
            Assert.That(_stack.IsOpen(_inventory, _hero), Is.False);
            _stage.Factories[2].PrepareFailure = null;
            Assert.That(Open(_inventory, _hero).View.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void Dispose_DestroysPooledViews()
        {
            _stack.Prewarm();
            _stack.Close(Open(_inventory, _hero));
            Open(_skills, _hero);
            var views = AllViews();

            _stack.Dispose();

            Assert.That(views.Select(view => view == null), Has.All.True);
        }

        [Test]
        public void ClosedPooledView_NotRefreshed_DoesNotBlockPointer()
        {
            var closed = Open(_inventory, _hero);
            _stack.Refresh(0f);
            _stack.Close(closed);

            _stack.Refresh(0f);

            Assert.That(closed.Refreshes, Is.EqualTo(1));
            Assert.That(closed.View.gameObject.activeInHierarchy, Is.False, "a hidden view takes no raycast");
            Assert.That(closed.View.GetComponentsInChildren<Graphic>(true).Select(graphic => graphic.isActiveAndEnabled), Has.All.False, "nothing of it is drawn");
        }

        [Test]
        public void SetClose_ReplacesWhatTheButtonDoes()
        {
            var view = Open(_inventory, _hero).View;
            int presses = 0;

            view.SetClose(() => presses++);
            view.CloseButton.onClick.Invoke();

            Assert.That(presses, Is.EqualTo(1));
            Assert.That(_stack.IsOpen(_inventory, _hero), Is.True);
        }

        private Transform AddToCanvas(string name)
        {
            var added = new GameObject(name, typeof(RectTransform)).transform;
            added.SetParent(_stage.Canvas.transform, false);
            return added;
        }

        private TestWindow Open(WindowId id, Entity character = default)
        {
            return (TestWindow)_stack.Open(id, character);
        }

        /// <summary>A child scope's window (the dev tools'): its prefab comes with it, not from the config, and its view is made at once.</summary>
        [Test]
        public void Add_RegistersPrefabAndPrewarms_SecondAddOfIdThrows()
        {
            var factory = new TestWindowFactory((WindowId)1050, WindowKind.Free);
            var prefab = _stage.Config.WindowPrefabs.Single(window => window.Id == _global).Prefab;
            Assert.That(_stack.CanOpen(factory.Id), Is.False, "precondition");

            _stack.Add(factory, prefab);

            Assert.That(_stack.CanOpen(factory.Id), Is.True);
            Assert.That(factory.Prepares, Is.EqualTo(1), "made and prepared now");
            Assert.That(AllViews(), Is.EqualTo(new[] { factory.Prepared }), "one view, under the windows' layer");
            Assert.That(factory.Prepared!.gameObject.activeSelf, Is.False, "hidden in its pool");
            var window = (TestWindow)_stack.Open(factory.Id);
            Assert.That(window.View, Is.SameAs(factory.Prepared), "the opening takes it");
            Assert.That(factory.Prepares, Is.EqualTo(1));

            Assert.That(() => _stack.Add(new TestWindowFactory(factory.Id, WindowKind.Free), prefab), Throws.InvalidOperationException.With.Message.Contains("1050"));
            Assert.That(() => _stack.Add(new TestWindowFactory(_global, WindowKind.Global), prefab), Throws.InvalidOperationException, "the game's own window");
            Assert.That(_stack.IsOpen(factory.Id), Is.True, "the first one's window is left alone");
        }

        [Test]
        public void Add_PrepareThrows_NothingRegistered()
        {
            var factory = new TestWindowFactory((WindowId)1050, WindowKind.Free) { PrepareFailure = new InvalidOperationException("broken") };

            Assert.That(() => _stack.Add(factory, _stage.Config.WindowPrefabs[0].Prefab), Throws.InvalidOperationException.With.Message.EqualTo("broken"));

            Assert.That(_stack.CanOpen(factory.Id), Is.False);
            Assert.That(AllViews(), Is.Empty);
        }

        [Test]
        public void Remove_ClosesOpenWindow_DestroysViews()
        {
            var factory = new TestWindowFactory((WindowId)1050, WindowKind.Free);
            _stack.Add(factory, _stage.Config.WindowPrefabs[0].Prefab);
            var other = Open(_inventory, _hero);
            var window = (TestWindow)_stack.Open(factory.Id);

            _stack.Remove(factory.Id);

            Assert.That(window.Closes, Is.EqualTo(1));
            Assert.That(window.View == null, Is.True, "its view is destroyed");
            Assert.That(_stack.CanOpen(factory.Id), Is.False);
            Assert.That(AllViews(), Is.EqualTo(new[] { other.View }), "the other window stays");
            Assert.That(_stack.IsOpen(_inventory, _hero), Is.True);
            Assert.DoesNotThrow(() => _stack.Remove(factory.Id), "an id it doesn't have is left alone");
            Assert.DoesNotThrow(() => _stack.Prewarm(), "the removed id is prewarmed no more");
            Assert.That(factory.Prepares, Is.EqualTo(1));

            _stack.Add(factory, _stage.Config.WindowPrefabs[0].Prefab);
            _stack.Dispose();
            Assert.DoesNotThrow(() => _stack.Remove(factory.Id), "a child scope gone after the stack's own");
        }

        private float BarHeight()
        {
            return ((RectTransform)_stage.Config.BottomBarPrefab.transform).rect.height;
        }

        /// <summary>The stack again, over the windows added since the set up.</summary>
        private WindowStack Restack()
        {
            _stack.Dispose();
            _stack = _stage.CreateStack();
            return _stack;
        }

        private void SizePrefab(WindowId id, Vector2 size)
        {
            _stage.Config.WindowPrefabs.Single(window => window.Id == id).Prefab.Rect.sizeDelta = size;
        }

        /// <summary>A window's bottom and top in the windows' layer, whose middle is the screen's.</summary>
        private (float Bottom, float Top) Span(RectTransform window)
        {
            float y = window.localPosition.y;
            return (y + window.rect.yMin, y + window.rect.yMax);
        }

        private void AssertAboveBar(RectTransform window, float width, float height, string what)
        {
            var (bottom, top) = Span(window);
            float left = window.localPosition.x + window.rect.xMin;
            Assert.That(bottom, Is.GreaterThanOrEqualTo(-height / 2f + BarHeight() - 0.01f), $"{what}: above the bar");
            Assert.That(top, Is.LessThanOrEqualTo(height / 2f + 0.01f), $"{what}: under the screen's top");
            Assert.That(left >= -width / 2f - 0.01f && left + window.rect.width <= width / 2f + 0.01f, Is.True, $"{what}: wholly across");
        }

        /// <summary>Taller by its bottom, as a window that grows keeps its title in place.</summary>
        private void Grow(RectTransform window)
        {
            window.sizeDelta += new Vector2(0f, 40f);
            window.anchoredPosition -= new Vector2(0f, 40f * (1f - window.pivot.y));
        }

        private Vector2 TopOf(RectTransform window)
        {
            var rect = window.rect;
            return (Vector2)window.localPosition + new Vector2(rect.xMin, rect.yMax);
        }

        /// <summary>Every view in the windows' layer, the pooled ones too.</summary>
        private WindowView[] AllViews()
        {
            return _stack.Layer.GetComponentsInChildren<WindowView>(true);
        }

        /// <summary>The open windows' views in drawing order.</summary>
        private WindowView[] Views()
        {
            return _stage.Canvas.GetComponentsInChildren<WindowView>();
        }
    }
}
