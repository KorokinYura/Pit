using System;
using Pit.Presentation.Units;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The tall grass and the wheat give way under who stands, walks and lies in them (<see cref="GrassPressers"/>, less those who
    /// reach none: <see cref="DropStampsOffGrass"/>) and rise again (<see cref="AgeStamps"/>). There is no picture of it: the vertex
    /// shader gets a list of stamps, sorted into bins over the screen (<see cref="BinStamps"/>, <see cref="PressBuffers"/>), and
    /// each clump takes the strongest one at its root.
    /// </summary>
    public sealed class GrassPress : IDisposable
    {
        // How far the window goes past the screen (units): a patch at its edge, and what the camera moves in a frame besides
        // the way to its target.
        private const float Around = 1f;

        private readonly PresentationConfig _config;
        private readonly PresentationScene _scene;
        private readonly WatchedLocation _watched;
        private readonly TickClock _clock;
        private readonly MeadowStrips _meadows;
        private readonly GrassPressers _pressers;
        private readonly PressBuffers _buffers;
        // Instance fields (static is kept for const); a profiler recorder finds the markers by their names.
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.GrassPress.Sync");
        private readonly ProfilerMarker _jobMarker = new ProfilerMarker("Pit.GrassPress.Job");
        private readonly ProfilerMarker _uploadMarker = new ProfilerMarker("Pit.GrassPress.Upload");
        private NativeList<PressStamp> _pressing;
        private NativeList<MeadowArea> _areas;
        private NativeHashMap<StampKey, LiveStamp> _live;
        private NativeList<PressedStamp> _trail;
        private NativeList<PressedStamp> _stamps;
        private NativeList<uint> _numbers;
        private float _waiting;
        private bool _hasRested;

        public GrassPress(PresentationConfig config, PresentationScene scene, WatchedLocation watched, TickClock clock, MeadowStrips meadows, GrassPressers pressers)
        {
            _config = config;
            _scene = scene;
            _watched = watched;
            _clock = clock;
            _meadows = meadows;
            _pressers = pressers;
            // First what may fail: nobody would free the memory below.
            _buffers = new PressBuffers(config);
            _pressing = new NativeList<PressStamp>(512, Allocator.Persistent);
            _areas = new NativeList<MeadowArea>(16, Allocator.Persistent);
            _live = new NativeHashMap<StampKey, LiveStamp>(512, Allocator.Persistent);
            _trail = new NativeList<PressedStamp>(2048, Allocator.Persistent);
            _stamps = new NativeList<PressedStamp>(2048, Allocator.Persistent);
            _numbers = new NativeList<uint>(PressBuffers.MostNumbers, Allocator.Persistent);
            _numbers.Resize(BinStamps.HeaderNumbers, NativeArrayOptions.ClearMemory);
        }

        /// <summary>How many syncs worked the stamps out anew (for tests).</summary>
        public int Steps { get; private set; }

        /// <summary>Where grass is pressed; empty while there is none on the screen.</summary>
        internal PressWindow Window { get; private set; }

        /// <summary>What the shader has now; a header of zeros while all grass stands.</summary>
        internal NativeArray<uint> Numbers => _numbers.AsArray();

        /// <summary>
        /// Call every frame when all that presses is drawn in its place and the camera's target has moved. In a frame the simulation
        /// ticked in, the longest ones, it rests and the grass stays as it is, never twice in a row; the next one makes up for the time.
        /// Without a meadow on the screen it does nothing. Allocates nothing.
        /// </summary>
        /// <param name="deltaTime">The frame's unscaled seconds, of which at most <see cref="PresentationConfig.MaxWindStep"/> count: the grass rises in a paused game too.</param>
        public void Sync(float deltaTime)
        {
            using var scope = _syncMarker.Auto();
            _buffers.Bind();
            if (_watched.Changed)
            {
                // Another map: its views stand on other places of the same space.
                Forget();
            }

            var screen = NextScreen();
            float highest = _meadows.HighestIn(screen);
            if (highest <= 0f)
            {
                Forget();
                return;
            }

            _waiting = math.min(_waiting + deltaTime, _config.MaxWindStep);
            _hasRested = _clock.IsNewTick && !_hasRested && Window.Contains(screen.min) && Window.Contains(screen.max);
            if (_hasRested)
            {
                return;
            }

            // Blades that root below the screen reach into it.
            Step(new PressWindow((float2)screen.min - new float2(Around, Around + highest), (float2)screen.max + Around), screen.center, highest);
        }

        /// <summary>Frees the jobs' memory and the buffers; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _buffers.Dispose();
            _pressing.Dispose();
            _areas.Dispose();
            _live.Dispose();
            _trail.Dispose();
            _stamps.Dispose();
            _numbers.Dispose();
        }

        private void Step(PressWindow window, float2 middle, float highest)
        {
            Steps++;
            _pressing.Clear();
            _pressers.Gather(window, _pressing);
            _meadows.ListAreas(_areas);
            using (_jobMarker.Auto())
            {
                new DropStampsOffGrass { Meadows = _areas.AsArray(), Pressing = _pressing }.Run();
                new AgeStamps
                {
                    Pressing = _pressing.AsArray(),
                    Live = _live,
                    Trail = _trail,
                    Stamps = _stamps,
                    Before = Window,
                    Window = window,
                    Step = (uint)Steps,
                    Seconds = _waiting,
                    Speed = _config.GrassPressSpeed,
                    HoldSeconds = _config.GrassHoldSeconds,
                    RiseSeconds = _config.GrassRiseSeconds,
                }.Run();
                new BinStamps
                {
                    Stamps = _stamps.AsArray(),
                    Window = window,
                    Root = ((float3)_scene.ViewRoot.position).xy,
                    Middle = middle,
                    Highest = highest,
                    PixelsPerUnit = _config.ArtPixelsPerUnit,
                    MostNumbers = PressBuffers.MostNumbers,
                    Numbers = _numbers,
                }.Run();
            }

            Window = window;
            _waiting = 0f;
            using (_uploadMarker.Auto())
            {
                _buffers.Upload(_numbers.AsArray());
            }
        }

        /// <summary>
        /// What the camera will show at the end of this frame, or more: it moves only then, from where it is some of the way to its
        /// target, or all of it, and takes its new zoom. On a new map it jumps to the target.
        /// </summary>
        private Rect NextScreen()
        {
            var screen = _scene.ScreenRect();
            float zoomOut = _scene.FollowCamera.Lens.OrthographicSize / _scene.Camera.orthographicSize;
            if (zoomOut > 1f)
            {
                var center = screen.center;
                screen.size *= zoomOut;
                screen.center = center;
            }

            Vector2 target = _scene.ViewRoot.InverseTransformPoint(_scene.CameraTarget.position);
            if (_watched.Changed)
            {
                screen.center = target;
                return screen;
            }

            // Never more than half a screen in one frame.
            var most = screen.size * 0.5f;
            var way = Vector2.Max(Vector2.Min(target - screen.center, most), -most);
            return Rect.MinMaxRect(screen.xMin + Mathf.Min(way.x, 0f), screen.yMin + Mathf.Min(way.y, 0f), screen.xMax + Mathf.Max(way.x, 0f), screen.yMax + Mathf.Max(way.y, 0f));
        }

        /// <summary>All grass stands, and who is there when there is a meadow again has pressed it at once.</summary>
        private void Forget()
        {
            _waiting = 0f;
            _hasRested = false;
            if (Window.IsEmpty)
            {
                return;
            }

            _live.Clear();
            _trail.Clear();
            Window = default;
            _numbers.Clear();
            _numbers.Resize(BinStamps.HeaderNumbers, NativeArrayOptions.ClearMemory);
            _buffers.Upload(_numbers.AsArray());
        }
    }
}
