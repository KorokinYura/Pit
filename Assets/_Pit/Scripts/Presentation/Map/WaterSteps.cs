using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation.Units;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Whoever is drawn on a shallow cell (<see cref="Standers"/>, <see cref="WaterSurface.TryGetShallow"/>) wades: its feet are under
    /// a patch of water with a ring of foam where the body meets it (<see cref="UnitWade"/>), it has no shadow, and at every
    /// <see cref="PresentationConfig.SplashStride"/> of its way a splash is left under one foot, then under the other. Whoever stands
    /// has the ring only. Where a unit is drawn decides, not the cell the simulation has it on. The water around the feet is drawn for
    /// the body's size (<see cref="Standers.BodyOf"/>): a small beast wades less deep than a human, a wide one a little deeper, and beasts splash less. On a bridge,
    /// ashore and for what lies nothing changes. Right under the far shore, where the patch would lie on the bank, a body has its shadow
    /// and no ring, and splashes all the same; the ring comes back only <see cref="PresentationConfig.WadeReturnSeconds"/> after the
    /// patch has room again. All on scaled time, so in a paused game the rings stand still and nothing splashes. The ring hangs on its
    /// unit's view and goes with it (<see cref="UnitViewFactory.ResetReaction"/>); the splashes are pooled and stay where they started, at most
    /// <see cref="PresentationConfig.SplashMax"/> at once, on the screen or not. Drawing only: no rule knows of it.
    /// </summary>
    public sealed class WaterSteps : IDisposable
    {
        private readonly PresentationConfig _config;
        private readonly PresentationScene _scene;
        private readonly WatchedLocation _watched;
        private readonly Standers _standers;
        private readonly WaterSurface _waters;
        private readonly IsoProjection _projection;
        private readonly UnitViewFactory _factory;
        private readonly SortedSpriteMaterial _sortedMaterial;
        private readonly ClipPlayer _player = default;
        private readonly ViewPool<SplashView> _pool;
        private readonly List<SplashView> _splashes = new List<SplashView>();
        // The views whose feet are in the water, or were until their view was given back.
        private readonly List<UnitView> _wading = new List<UnitView>();
        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.WaterSteps.Sync");
        // The config's clips, checked once; null when one isn't filled in.
        private readonly SpriteClip? _splash;
        private readonly SpriteClip? _smallSplash;
        // The same of the water around the feet: without it whoever is of that size keeps its shadow.
        private readonly WadeClips? _wade;
        private readonly WadeClips? _smallWade;
        private readonly WadeClips? _wideWade;
        // The number of the last sync, to tell who no longer wades.
        private uint _sync;

        public WaterSteps(PresentationConfig config, PresentationScene scene, WatchedLocation watched, Standers standers, WaterSurface waters, IsoProjection projection, UnitViewFactory factory, SortedSpriteMaterial sortedMaterial, ViewDestroyer destroyer)
        {
            _config = config;
            _scene = scene;
            _watched = watched;
            _standers = standers;
            _waters = waters;
            _projection = projection;
            _factory = factory;
            _sortedMaterial = sortedMaterial;
            _pool = new ViewPool<SplashView>(Create, destroyer);
            _splash = Filled(config.Splash);
            _smallSplash = Filled(config.SmallSplash);
            _wade = Filled(config.Wade);
            _smallWade = Filled(config.SmallWade);
            _wideWade = Filled(config.WideWade);
        }

        /// <summary>How many are in the shallows now, each with its ring or right under the far shore without (for tests).</summary>
        public int WadingCount => _wading.Count;

        /// <summary>The splashes drawn now, on the screen or not (for tests).</summary>
        public int SplashCount => _splashes.Count;

        /// <summary>Call after <see cref="Standers.Sync"/> of the same frame, on scaled time. Allocates nothing once warm.</summary>
        public void Sync(float now)
        {
            using var marker = _syncMarker.Auto();
            if (_watched.Changed)
            {
                ReleaseSplashes();
            }

            // First, so a splash that is over takes no place of a new one.
            Animate(now);
            if (!_waters.HasShallow && _wading.Count == 0)
            {
                return;
            }

            _sync++;
            var axes = _projection.Axes();
            float leastStep = _config.MoveThreshold * axes.ScreenTile;
            var standers = _standers.All;
            for (int i = 0; i < standers.Count; i++)
            {
                var view = standers[i].View;
                var place = axes.ToLocal(view.Position);
                if (_waters.TryGetShallow(place, out var look))
                {
                    // Whoever is stunned or pushed keeps the clip it had, frozen: only its way tells.
                    bool isWalking = view.Clip == UnitClip.Walk && !view.FrozenAt.HasValue;
                    bool isStepping = isWalking || axes.ToView((view.Current - view.Previous) / view.StepTicks).sqrMagnitude >= leastStep * leastStep;
                    Wade(view, place, look, axes, isStepping, now);
                }
            }

            DryTheRest();
        }

        /// <summary>Destroys every splash's object; the container calls it when the scope goes. The rings go with their units' views.</summary>
        public void Dispose()
        {
            _splashes.Clear();
            _wading.Clear();
            _pool.Dispose();
        }

        /// <param name="isStepping">Whether it walks, or is carried as far in a tick as a step: what a crowd jostles stands.</param>
        private void Wade(UnitView view, float2 place, WaterLook look, in ViewAxes axes, bool isStepping, float now)
        {
            var (halfWidth, isTall, soles) = _standers.BodyOf(view.Look!);
            var clips = isTall ? _wade : halfWidth >= _config.WideWadeFrom ? _wideWade : _smallWade;
            if (clips == null)
            {
                return;
            }

            var wade = _factory.WadeOf(view);
            wade.SeenIn = _sync;
            // A jump is no way: it comes here anew.
            if (!wade.IsInShallows || math.distance(place, wade.Place) >= _config.SnapDistance)
            {
                wade.IsInShallows = true;
                wade.Place = place;
                wade.Way = 0f;
                wade.ShownFrom = float.NegativeInfinity;
            }

            if (!wade.IsListed)
            {
                wade.IsListed = true;
                _wading.Add(view);
            }

            if (!IsPatchInWater(view.Position + new Vector3(0f, -soles, 0f), halfWidth, clips.Height, axes))
            {
                // Once it has had the patch, it waits for it: the frayed shore would switch it on and off.
                if (wade.IsShown || !float.IsNegativeInfinity(wade.ShownFrom))
                {
                    wade.ShownFrom = now + _config.WadeReturnSeconds;
                }

                _factory.HideWade(view);
            }
            else if (now >= wade.ShownFrom)
            {
                _factory.ShowWade(view);
                Lower(wade, soles);
                Draw(wade, clips, look, view.Phase, now);
            }

            if (IsSplashDue(wade, place, isStepping))
            {
                Splash(wade, view.Position, look, isTall ? _splash : _smallSplash, now);
            }
        }

        /// <summary>
        /// Whether water is drawn as far over the soles as the patch's top row, at the body's middle and both its sides: under the far
        /// shore the patch would lie on the bank and the grass, by a bridge on its planks. The soles are mostly in drawn water there all
        /// the same, so the splashes don't ask.
        /// </summary>
        private bool IsPatchInWater(Vector3 soles, float halfWidth, float height, in ViewAxes axes)
        {
            var top = soles + new Vector3(0f, height, 0f);
            var aside = new Vector3(halfWidth, 0f, 0f);
            return _waters.IsDrawnAt(axes.ToLocal(top))
                && _waters.IsDrawnAt(axes.ToLocal(top - aside))
                && _waters.IsDrawnAt(axes.ToLocal(top + aside));
        }

        /// <summary>Puts the patch and the ring at the lowest sole, whose sheet may reach under the unit's own point.</summary>
        private void Lower(UnitWade wade, float soles)
        {
            if (wade.Soles != soles)
            {
                wade.Soles = soles;
                wade.Root.transform.localPosition = new Vector3(0f, -soles, 0f);
            }
        }

        /// <summary>The patch and the ring in the water's colors, at their frame of now; written only when it changes.</summary>
        /// <param name="phase">0..1 of a loop, so the rings of a crowd don't move in step.</param>
        private void Draw(UnitWade wade, WadeClips clips, WaterLook look, float phase, float now)
        {
            if (!ReferenceEquals(wade.Look, look))
            {
                wade.Look = look;
                wade.Ring.color = look.Foam;
                // The patch is drawn in grays about this one: so it vanishes in the water around it.
                var water = _waters.ColorOfShallows(look) / _config.WadeGray;
                water.a = _config.WadeCover;
                wade.Patch.color = water;
            }

            // The view may have waded as a body of another size.
            if (!ReferenceEquals(wade.Clips, clips))
            {
                wade.Clips = clips;
                wade.Frame = -1;
            }

            var ring = clips.Ring;
            int count = ring.Frames.Length;
            int frame = _player.LoopFrame(count, ring.FramesPerSecond, now + phase * count / ring.FramesPerSecond);
            if (wade.Frame != frame)
            {
                wade.Frame = frame;
                wade.Patch.sprite = clips.Patch.Frames[frame];
                wade.Ring.sprite = ring.Frames[frame];
            }
        }

        /// <summary>Adds the way since the last frame; true when it makes a stride full.</summary>
        private bool IsSplashDue(UnitWade wade, float2 place, bool isStepping)
        {
            float way = math.distance(place, wade.Place);
            wade.Place = place;
            if (!isStepping)
            {
                return false;
            }

            wade.Way += way;
            if (wade.Way < _config.SplashStride)
            {
                return false;
            }

            // One for a frame, however long it was.
            wade.Way %= _config.SplashStride;
            return true;
        }

        private void Splash(UnitWade wade, Vector3 feet, WaterLook look, SpriteClip? clip, float now)
        {
            if (clip == null || _splashes.Count >= _config.SplashMax)
            {
                return;
            }

            wade.IsRightFoot = !wade.IsRightFoot;
            var splash = _pool.Get();
            splash.Clip = clip;
            splash.StartTime = now;
            splash.Frame = 0;
            // The art has its pivot at the soles; a pixel nearer to the viewer only so that it is sorted over who makes it.
            splash.Root.transform.localPosition = feet + new Vector3(wade.IsRightFoot ? _config.SplashAside : -_config.SplashAside, -1f / _config.ArtPixelsPerUnit, 0f);
            splash.Renderer.sprite = clip.Frames[0];
            splash.Renderer.color = look.Foam;
            _splashes.Add(splash);
        }

        /// <summary>Whoever was not seen wading in this sync has its shadow back: ashore, gone, or on a map that isn't drawn.</summary>
        private void DryTheRest()
        {
            for (int i = _wading.Count - 1; i >= 0; i--)
            {
                var view = _wading[i];
                var wade = view.Wade!;
                if (wade.SeenIn == _sync)
                {
                    continue;
                }

                _factory.LeaveWater(view);
                wade.IsListed = false;
                int last = _wading.Count - 1;
                _wading[i] = _wading[last];
                _wading.RemoveAt(last);
            }
        }

        /// <summary>Shows each splash's frame of now and releases the ones that are over.</summary>
        private void Animate(float now)
        {
            for (int i = _splashes.Count - 1; i >= 0; i--)
            {
                var splash = _splashes[i];
                var clip = splash.Clip!;
                int frame = _player.PassingFrame(clip.Frames.Length, clip.FramesPerSecond, now - splash.StartTime);
                if (frame < 0)
                {
                    _pool.Release(splash);
                    int last = _splashes.Count - 1;
                    _splashes[i] = _splashes[last];
                    _splashes.RemoveAt(last);
                }
                else if (frame != splash.Frame)
                {
                    splash.Renderer.sprite = clip.Frames[frame];
                    splash.Frame = frame;
                }
            }
        }

        private void ReleaseSplashes()
        {
            foreach (var splash in _splashes)
            {
                _pool.Release(splash);
            }

            _splashes.Clear();
        }

        private SpriteClip? Filled(SpriteClip clip)
        {
            return clip.IsComplete ? clip : null;
        }

        private WadeClips? Filled(WadeClips clips)
        {
            return clips.IsComplete ? clips : null;
        }

        /// <summary>Among the units, by its foot, with their material: a renderer starts a new batch wherever the shader changes.</summary>
        private SplashView Create()
        {
            var root = new GameObject("Splash");
            root.transform.SetParent(_scene.ViewRoot, false);
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sortingLayerName = _config.UnitLayer;
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;
            renderer.sharedMaterial = _sortedMaterial.Material;
            return new SplashView(root, renderer);
        }
    }
}
