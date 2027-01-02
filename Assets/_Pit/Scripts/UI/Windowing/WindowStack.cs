using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Items;
using Pit.UI.Training;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Pit.UI.Windowing
{
    /// <summary>
    /// The open windows, the focused one (opened or pressed last) last and in front, and the only place that opens or
    /// closes one. A global window closes the open global one; a character window opens once per character; a free window
    /// (<see cref="WindowKind.Free"/>) stands beside any of them, closing none and closed by none. Every window
    /// is moved by its title and opens where it was put in this session; else in the middle of the screen, or a step right
    /// of and below the newest open window of a character; the enhancement window beside its character's inventory; the
    /// stash window at its first place (UiConfig.StashFirstPlace); a free window at the screen's right edge under the top
    /// bar (under the quest plate during the training, ITrainingWindows), but the settings and the wiki window in the middle; the stash's own windows (keyed by the stash's entity:
    /// its enhancement window) beside it, and a character's window beside it too while no other character's window is
    /// open (its top under the quest plate during the training); during the training a character window, a global one or the wiki at a first
    /// place that is too tall to stand under the plate stands left of it; a first place keeps the window wholly on the screen, above the bottom bar when it fits there. The stash's
    /// own windows close with the stash window.
    /// A closed window's view goes back, hidden, to its id's pool, and the next opening of the id takes it: it is made and
    /// prepared once (<see cref="IWindowFactory.Prepare"/>) and forgets each opening before the next (<see cref="IViewReset"/>).
    /// </summary>
    public sealed class WindowStack : IWindowOpener, IDisposable
    {
        private readonly World _world;
        private readonly UiConfig _config;
        private readonly Canvas _canvas;
        private readonly RectTransform _canvasRect;
        // All windows are in it, so one brought to the front stays under the tooltip and what is dragged.
        private readonly RectTransform _layer;
        private readonly ViewDestroyer _destroyer;
        private readonly ITrainingWindows _training;
        private readonly Dictionary<WindowId, IWindowFactory> _factories = new Dictionary<WindowId, IWindowFactory>();
        // By id, in the factories' order.
        private readonly Dictionary<WindowId, ViewPool<WindowView>> _pools = new Dictionary<WindowId, ViewPool<WindowView>>();
        private readonly List<WindowId> _ids = new List<WindowId>();
        private readonly Dictionary<(Entity Character, WindowId Id), Vector2> _positions = new Dictionary<(Entity Character, WindowId Id), Vector2>();
        // The places ForgetGonePlaces is about to drop.
        private readonly List<(Entity Character, WindowId Id)> _gone = new List<(Entity Character, WindowId Id)>();
        private readonly List<OpenWindow> _open = new List<OpenWindow>();
        // The windows a refresh goes through: they may open and close windows meanwhile.
        private readonly List<IWindow> _refreshing = new List<IWindow>();
        // The canvas size last frame, and the one the windows were last brought back onto.
        private Vector2 _lastCanvasSize;
        private Vector2 _fittedCanvasSize;
        private int _opened;

        public WindowStack(World world, UiConfig config, Canvas canvas, ViewDestroyer destroyer, ITrainingWindows training, IEnumerable<IWindowFactory> factories)
        {
            _world = world;
            _config = config;
            _canvas = canvas;
            _canvasRect = (RectTransform)canvas.transform;
            _layer = CreateLayer();
            _destroyer = destroyer;
            _training = training;
            foreach (var factory in factories)
            {
                Register(factory, new ViewPool<WindowView>(() => Make(factory, PrefabOf(factory.Id)), destroyer));
            }
        }

        /// <summary>How many windows' places it keeps (a window id of a character, or a global one), for tests.</summary>
        public int PositionCount => _positions.Count;

        /// <summary>The canvas's child all windows are in.</summary>
        public Transform Layer => _layer;

        /// <summary>
        /// A window of a child scope (the dev tools'), whose prefab comes with it instead of from UiConfig: from now on it
        /// opens as any other. Its one view is made and prepared now, so no opening makes it; one that throws registers
        /// nothing. Throws for an id that has a factory. The scope takes it back with <see cref="Remove"/>.
        /// </summary>
        public void Add(IWindowFactory factory, WindowView prefab)
        {
            if (_factories.ContainsKey(factory.Id))
            {
                throw new InvalidOperationException($"There is already a window factory for {factory.Id}.");
            }

            var pool = new ViewPool<WindowView>(() => Make(factory, prefab), _destroyer);
            pool.Release(pool.Get());
            Register(factory, pool);
        }

        /// <summary>Closes an id's windows, destroys its views and forgets its factory; an id the game doesn't have (the stack disposed before the child scope) is left alone.</summary>
        public void Remove(WindowId id)
        {
            if (!_pools.TryGetValue(id, out var pool))
            {
                return;
            }

            for (int i = _open.Count - 1; i >= 0; i--)
            {
                // A close may close other windows too.
                if (i < _open.Count && _open[i].Window.Id == id)
                {
                    CloseAt(i);
                }
            }

            pool.Dispose();
            _pools.Remove(id);
            _factories.Remove(id);
            _ids.Remove(id);
        }

        /// <summary>Opens a window, or focuses the open one.</summary>
        public IWindow Open(WindowId id, Entity character = default)
        {
            int index = IndexOf(id, character);
            if (index >= 0)
            {
                return FocusAt(index);
            }

            if (!_factories.TryGetValue(id, out var factory))
            {
                throw new InvalidOperationException($"No window factory for {id}; register one in UiInstaller, or add it with Add from a child scope.");
            }

            var pool = _pools[id];
            var view = pool.Get();
            IWindow window;
            try
            {
                view.Forget();
                window = factory.Create(view, character, this);
            }
            catch
            {
                pool.Release(view);
                throw;
            }

            if (window.Kind == WindowKind.Global)
            {
                CloseGlobal();
            }

            view.BringToFront();
            var drag = Place(view, window);
            view.SetClose(() => Close(window));
            _open.Add(new OpenWindow(window, view, drag, _opened++));
            return window;
        }

        /// <summary>Once the factories' dependencies exist: one prepared view per window id, hidden in its pool, so no opening makes one.</summary>
        public void Prewarm()
        {
            foreach (var id in _ids)
            {
                var pool = _pools[id];
                pool.Release(pool.Get());
            }
        }

        public bool TryOpen(WindowId id, Entity character = default)
        {
            if (!CanOpen(id))
            {
                return false;
            }

            Open(id, character);
            return true;
        }

        /// <summary>Closes the focused window, focuses another open one, opens a closed one that can be opened.</summary>
        public void Toggle(WindowId id, Entity character = default)
        {
            int index = IndexOf(id, character);
            if (index >= 0 && index == _open.Count - 1)
            {
                CloseAt(index);
            }
            else if (index >= 0 || CanOpen(id))
            {
                Open(id, character);
            }
        }

        public bool IsFocused(IWindow window)
        {
            return _open.Count > 0 && _open[_open.Count - 1].Window == window;
        }

        /// <summary>Brings an open window to the front, as a press on it does; a view of no open window changes nothing.</summary>
        public void Focus(WindowView view)
        {
            for (int i = 0; i < _open.Count; i++)
            {
                if (_open[i].View == view)
                {
                    FocusAt(i);
                    return;
                }
            }
        }

        /// <summary>Closes the window of an id (and character), wherever it is in the focus order; one that isn't open is left alone.</summary>
        public void Close(WindowId id, Entity character = default)
        {
            int index = IndexOf(id, character);
            if (index >= 0)
            {
                CloseAt(index);
            }
        }

        /// <summary>Closes a window; one that isn't open is left alone.</summary>
        public void Close(IWindow window)
        {
            int index = IndexOf(window);
            if (index >= 0)
            {
                CloseAt(index);
            }
        }

        /// <summary>Closes the focused window, a free one too, if any is open; the one focused before it is focused next. False when none was open.</summary>
        public bool TryCloseFocused()
        {
            if (_open.Count == 0)
            {
                return false;
            }

            CloseAt(_open.Count - 1);
            return true;
        }

        /// <summary>Whether the game has this window, its factory registered, and the training has come to it.</summary>
        public bool CanOpen(WindowId id)
        {
            return _factories.ContainsKey(id) && _training.IsShown(id);
        }

        public bool IsOpen(WindowId id, Entity character = default)
        {
            return IndexOf(id, character) >= 0;
        }

        /// <summary>
        /// Every frame: closes the windows whose character is gone and refreshes the others, once each. A window opened
        /// meanwhile waits for the next frame; one closed meanwhile is not refreshed.
        /// </summary>
        public void Refresh(float now)
        {
            KeepOnScreen();
            _refreshing.Clear();
            foreach (var open in _open)
            {
                _refreshing.Add(open.Window);
            }

            foreach (var window in _refreshing)
            {
                int index = IndexOf(window);
                if (index < 0)
                {
                    continue;
                }

                if (window.Character != Entity.Null && !_world.EntityManager.Exists(window.Character))
                {
                    CloseAt(index);
                    ForgetGonePlaces();
                    continue;
                }

                window.Refresh(now);
            }
        }

        /// <summary>No window of a character that no longer exists opens again: the places its windows were put in would only pile up.</summary>
        private void ForgetGonePlaces()
        {
            foreach (var key in _positions.Keys)
            {
                if (key.Character != Entity.Null && !_world.EntityManager.Exists(key.Character))
                {
                    _gone.Add(key);
                }
            }

            foreach (var key in _gone)
            {
                _positions.Remove(key);
            }

            _gone.Clear();
        }

        /// <summary>Keeps where the player put a window; a character may have gone with none of its windows open.</summary>
        private void KeepPlace((Entity Character, WindowId Id) key, Vector2 corner)
        {
            _positions[key] = corner;
            ForgetGonePlaces();
        }

        /// <summary>With the scope: closes every window and destroys the views, the pooled ones too.</summary>
        public void Dispose()
        {
            while (_open.Count > 0)
            {
                CloseAt(_open.Count - 1);
            }

            foreach (var pool in _pools.Values)
            {
                pool.Dispose();
            }

            _pools.Clear();
            _factories.Clear();
            _ids.Clear();
            if (_layer != null)
            {
                _destroyer.Destroy(_layer.gameObject);
            }
        }

        /// <summary>
        /// A nested canvas: the windows are batched apart from the bar and the group panel, which change every tick. It keeps
        /// its place among the canvas's children (no sorting of its own) and has its own raycaster, so its windows take the pointer.
        /// </summary>
        private RectTransform CreateLayer()
        {
            var layer = (RectTransform)new GameObject("Windows", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster)).transform;
            layer.gameObject.layer = _canvas.gameObject.layer;
            layer.SetParent(_canvasRect, false);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.sizeDelta = Vector2.zero;
            // The root canvas is Pixel Perfect, which snaps every graphic again at each batching; the windows stand on whole
            // units already (WindowDrag).
            var canvas = layer.GetComponent<Canvas>();
            canvas.overridePixelPerfect = true;
            canvas.pixelPerfect = false;
            return layer;
        }

        private void Register(IWindowFactory factory, ViewPool<WindowView> pool)
        {
            _factories.Add(factory.Id, factory);
            _ids.Add(factory.Id);
            _pools.Add(factory.Id, pool);
        }

        private IWindow FocusAt(int index)
        {
            var focused = _open[index];
            _open.RemoveAt(index);
            _open.Add(focused);
            focused.View.BringToFront();
            return focused.Window;
        }

        /// <summary>A view of the window's prefab, active, prepared and movable; one whose preparation throws is destroyed.</summary>
        private WindowView Make(IWindowFactory factory, WindowView prefab)
        {
            var view = Object.Instantiate(prefab, _layer, false);
            try
            {
                view.Title.color = _config.TitleColor;
                factory.Prepare(view);
                view.TitleBand.gameObject.AddComponent<WindowDrag>();
            }
            catch
            {
                _destroyer.Destroy(view.gameObject);
                throw;
            }

            return view;
        }

        /// <summary>Where it was put for its character, else its first place; the title's drag now moves it for them.</summary>
        private WindowDrag Place(WindowView view, IWindow window)
        {
            var key = (window.Character, window.Id);
            var drag = view.TitleBand.GetComponent<WindowDrag>();
            // Its top left corner: a window that grows from its bottom keeps its title there.
            drag.Attach(view, _canvas, _config.WindowHandleWidth, () => KeepPlace(key, TopLeftOf(view.Rect)));
            if (_positions.TryGetValue(key, out var lastCorner))
            {
                view.Rect.anchoredPosition += lastCorner - TopLeftOf(view.Rect);
                drag.KeepOnScreen();
            }
            else
            {
                int beside = BesideOf(window);
                if (beside >= 0)
                {
                    PutBeside(view.Rect, _open[beside].View.Rect);
                    if (_training.HasPlate && _open[beside].Window.Id == WindowId.Stash && !IsStash(window.Character))
                    {
                        view.Rect.anchoredPosition += new Vector2(0f, Mathf.Min(0f, UnderPlate() - TopLeftOf(view.Rect).y));
                    }
                }
                else if (window.Id == WindowId.Stash)
                {
                    PutAt(view.Rect, _config.StashFirstPlace);
                }
                else if (window.Kind == WindowKind.Free && window.Id != WindowId.Settings && window.Id != WindowId.Wiki)
                {
                    PutAtRight(view.Rect, _training.FreeWindowFirstPlace);
                }
                else if (window.Kind == WindowKind.Character)
                {
                    Cascade(view.Rect);
                }

                drag.KeepWhole(BarHeight());
                if (window.Kind != WindowKind.Free || window.Id == WindowId.Wiki)
                {
                    KeepOffPlate(view.Rect);
                }
            }

            return drag;
        }

        /// <summary>
        /// The open window a new one opens beside: an enhancement window's character's inventory; the stash window for the
        /// stash's own window, and for a character's window while no other character's window is open. -1 for none.
        /// </summary>
        private int BesideOf(IWindow window)
        {
            int inventory = window.Id == WindowId.Enhancement ? IndexOf(WindowId.Inventory, window.Character) : -1;
            if (inventory >= 0 || window.Kind != WindowKind.Character)
            {
                return inventory;
            }

            int stash = IndexOf(WindowId.Stash, Entity.Null);
            if (stash < 0 || IsStash(window.Character))
            {
                return stash;
            }

            foreach (var open in _open)
            {
                if (open.Window.Kind == WindowKind.Character && !IsStash(open.Window.Character))
                {
                    return -1;
                }
            }

            return stash;
        }

        /// <summary>Whether a window's key is the stash's entity: the window belongs to the stash window.</summary>
        private bool IsStash(Entity owner)
        {
            var entityManager = _world.EntityManager;
            return owner != Entity.Null && entityManager.Exists(owner) && entityManager.HasComponent<SharedStash>(owner);
        }

        /// <summary>Puts a window's top left corner this far right of and below the screen's top left corner.</summary>
        private void PutAt(RectTransform window, Vector2 place)
        {
            var screen = _layer.rect;
            window.anchoredPosition += new Vector2(screen.xMin + place.x, screen.yMax - place.y) - TopLeftOf(window);
        }

        /// <summary>Puts a window's top right corner this far left of and below the screen's top right corner.</summary>
        private void PutAtRight(RectTransform window, Vector2 place)
        {
            var screen = _layer.rect;
            var corner = new Vector2(screen.xMax - place.x - window.rect.width, screen.yMax - place.y);
            window.anchoredPosition += corner - TopLeftOf(window);
        }

        /// <summary>The highest top of a window that stands under the quest plate, in the windows' layer.</summary>
        private float UnderPlate()
        {
            return _layer.rect.yMax - _training.FreeWindowFirstPlace.y;
        }

        /// <summary>
        /// Moves a new window too tall to stand under the quest plate left of it, by whole units, and on by the cascade's step
        /// while it would hide an open one, never off the screen; none after the training.
        /// </summary>
        private void KeepOffPlate(RectTransform window)
        {
            // One put on whole units may end up to half a unit above its place under the plate.
            if (!_training.HasPlate || TopLeftOf(window).y < UnderPlate() + 1f)
            {
                return;
            }

            float over = TopLeftOf(window).x + window.rect.width - (_layer.rect.xMax - _training.PlateReach);
            float room = Mathf.Floor(TopLeftOf(window).x - _layer.rect.xMin);
            window.anchoredPosition -= new Vector2(Mathf.Max(0f, Mathf.Min(Mathf.Ceil(over), room)), 0f);
            // As many steps as open windows are enough to pass them all; the step may be 0.
            for (int i = 0; i < _open.Count && IsCornerTaken(TopLeftOf(window)) && TopLeftOf(window).x - _config.WindowCascade >= _layer.rect.xMin; i++)
            {
                window.anchoredPosition -= new Vector2(_config.WindowCascade, 0f);
            }
        }

        /// <summary>Whether an open window's top left corner is there, to a unit.</summary>
        private bool IsCornerTaken(Vector2 corner)
        {
            foreach (var open in _open)
            {
                var other = TopLeftOf(open.View.Rect) - corner;
                if (Mathf.Abs(other.x) < 1f && Mathf.Abs(other.y) < 1f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The bottom bar's height: the top of the strip along the screen's bottom that a first place keeps clear.</summary>
        private float BarHeight()
        {
            return ((RectTransform)_config.BottomBarPrefab.transform).rect.height;
        }

        /// <summary>
        /// Puts a new window a step right of and below the top left corner of the character window opened last, if any is
        /// open; a window of the stash's is no character's and is skipped.
        /// </summary>
        private void Cascade(RectTransform window)
        {
            int newest = -1;
            for (int i = 0; i < _open.Count; i++)
            {
                if (_open[i].Window.Kind == WindowKind.Character && !IsStash(_open[i].Window.Character) && (newest < 0 || _open[i].Order > _open[newest].Order))
                {
                    newest = i;
                }
            }

            if (newest >= 0)
            {
                var step = new Vector2(_config.WindowCascade, -_config.WindowCascade);
                window.anchoredPosition += TopLeftOf(_open[newest].View.Rect) + step - TopLeftOf(window);
            }
        }

        /// <summary>Puts a new window right of another, their tops in line; left of it when only there is room for all of it.</summary>
        private void PutBeside(RectTransform window, RectTransform other)
        {
            var corner = TopLeftOf(other);
            float right = corner.x + other.rect.width;
            float left = corner.x - window.rect.width;
            var screen = _layer.rect;
            bool isLeft = right + window.rect.width > screen.xMax && left >= screen.xMin;
            window.anchoredPosition += new Vector2(isLeft ? left : right, corner.y) - TopLeftOf(window);
        }

        /// <summary>A window's top left corner, in the windows' layer.</summary>
        private Vector2 TopLeftOf(RectTransform window)
        {
            var rect = window.rect;
            return (Vector2)window.localPosition + new Vector2(rect.xMin, rect.yMax);
        }

        /// <summary>
        /// When the canvas changed size (the screen or the scale did), brings the windows back onto it, once the
        /// size has held for a frame: the scaler applies a new scale only when the canvas renders, so a resize across a
        /// scale step passes through a canvas of the wrong size that would pull the windows in for good.
        /// </summary>
        private void KeepOnScreen()
        {
            var size = _canvasRect.rect.size;
            bool hasSettled = size == _lastCanvasSize;
            _lastCanvasSize = size;
            if (!hasSettled || size == _fittedCanvasSize)
            {
                return;
            }

            _fittedCanvasSize = size;
            foreach (var open in _open)
            {
                open.Drag.KeepOnScreen();
            }
        }

        private void CloseGlobal()
        {
            for (int i = 0; i < _open.Count; i++)
            {
                if (_open[i].Window.Kind == WindowKind.Global)
                {
                    CloseAt(i);
                    return;
                }
            }
        }

        private void CloseAt(int index)
        {
            var closed = _open[index];
            _open.RemoveAt(index);
            closed.Window.Close();
            // Already gone when the scene was unloaded first: its pool skips it when it is disposed.
            if (closed.View != null)
            {
                _pools[closed.Window.Id].Release(closed.View);
            }

            if (closed.Window.Id == WindowId.Stash)
            {
                CloseStashOwn();
            }
        }

        /// <summary>The stash's own windows go with it; out of the list first, so a close from inside a close finds each once.</summary>
        private void CloseStashOwn()
        {
            for (int i = _open.Count - 1; i >= 0; i--)
            {
                if (i < _open.Count && IsStash(_open[i].Window.Character))
                {
                    CloseAt(i);
                }
            }
        }

        private int IndexOf(IWindow window)
        {
            for (int i = 0; i < _open.Count; i++)
            {
                if (_open[i].Window == window)
                {
                    return i;
                }
            }

            return -1;
        }

        private int IndexOf(WindowId id, Entity character)
        {
            for (int i = 0; i < _open.Count; i++)
            {
                if (_open[i].Window.Id == id && _open[i].Window.Character == character)
                {
                    return i;
                }
            }

            return -1;
        }

        private WindowView PrefabOf(WindowId id)
        {
            foreach (var window in _config.WindowPrefabs)
            {
                if (window.Id == id)
                {
                    return window.Prefab;
                }
            }

            throw new InvalidOperationException($"No window prefab for {id}; add it to UiConfig.");
        }

        private readonly struct OpenWindow
        {
            public OpenWindow(IWindow window, WindowView view, WindowDrag drag, int order)
            {
                Window = window;
                View = view;
                Drag = drag;
                Order = order;
            }

            public IWindow Window { get; }

            public WindowView View { get; }

            public WindowDrag Drag { get; }

            /// <summary>When it was opened: more than any opened before it.</summary>
            public int Order { get; }
        }
    }
}
