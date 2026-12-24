using System;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;

namespace Pit.UI.Statistics
{
    /// <summary>
    /// The frame rate and the statistics in the corner, as <see cref="GameSettings.Statistics"/> asks. Off costs one compare
    /// a frame: no frame is kept, no counter of the engine runs and nothing is drawn. The numbers are written at a refresh
    /// (<see cref="UiConfig.StatisticsRefreshSeconds"/>), the graph every frame. A load and the way back to the window start
    /// the count anew, so their frames are never the worst.
    /// </summary>
    public sealed class StatisticsController : IDisposable
    {
        // Three seconds at more than a thousand frames a second.
        private const int FramesKept = 4096;
        // The engine's times come four frames late (IGameCounters), and as many again to be sure.
        private const int LateFrames = 8;

        private readonly StatisticsView _view;
        private readonly GameSettings _settings;
        private readonly IGameCounters _counters;
        private readonly WatchedLocation _watched;
        private readonly UnitViews _units;
        private readonly IScreen _screen;
        private readonly LoadStatus _load;
        private readonly FrameTimes _frames;
        private readonly FrameGraph _graph;
        private KnownMean _processor;
        private KnownMean _graphicsCard;
        private int _lateFrames;
        private StatisticsDisplay _shown = StatisticsDisplay.Off;
        private bool _wasFocused;
        private bool _wasLoaded;

        public StatisticsController(StatisticsView view, UiConfig config, GameSettings settings, IGameCounters counters, WatchedLocation watched, UnitViews units, IScreen screen, LoadStatus load, ViewDestroyer destroyer)
        {
            _view = view;
            _settings = settings;
            _counters = counters;
            _watched = watched;
            _units = units;
            _screen = screen;
            _load = load;
            _frames = new FrameTimes(FramesKept, config.StatisticsRefreshSeconds, config.StatisticsWorstSeconds);
            _graph = new FrameGraph(view.Graph, config, destroyer);
        }

        /// <summary>Every frame, after the presentation, with the last frame's real time, whatever the game's speed.</summary>
        public void Refresh(float frameSeconds)
        {
            var display = _settings.Statistics;
            if (display != _shown)
            {
                Switch(display);
                return;
            }

            if (display == StatisticsDisplay.Off)
            {
                return;
            }

            if (IsInterrupted())
            {
                Restart();
                return;
            }

            if (!_frames.TryAdd(frameSeconds))
            {
                return;
            }

            bool hasDetails = display == StatisticsDisplay.Details;
            if (hasDetails)
            {
                _graph.Add(_frames.Newest);
                AddTimes();
            }

            if (_frames.IsRefreshed)
            {
                _view.DrawFps(_frames.Mean);
                if (hasDetails)
                {
                    DrawDetails();
                }
            }
        }

        public void Dispose()
        {
            _counters.Stop();
            _graph.Dispose();
        }

        private void Switch(StatisticsDisplay display)
        {
            _shown = display;
            _counters.Stop();
            if (display == StatisticsDisplay.Off)
            {
                _view.Hide();
                return;
            }

            bool hasDetails = display == StatisticsDisplay.Details;
            if (hasDetails)
            {
                _counters.Start();
            }

            _wasFocused = _screen.IsFocused;
            _wasLoaded = _load.IsDone;
            Restart();
            _view.Show(hasDetails);
        }

        /// <summary>The save was loaded, or the player came back to the window, since the last frame.</summary>
        private bool IsInterrupted()
        {
            bool isFocused = _screen.IsFocused;
            bool isLoaded = _load.IsDone;
            bool isInterrupted = (isFocused && !_wasFocused) || (isLoaded && !_wasLoaded);
            _wasFocused = isFocused;
            _wasLoaded = isLoaded;
            return isInterrupted;
        }

        private void Restart()
        {
            _frames.Restart();
            _processor.Take();
            _graphicsCard.Take();
            _lateFrames = LateFrames;
            if (_shown == StatisticsDisplay.Details)
            {
                _graph.Clear();
            }
        }

        /// <summary>The engine's times of a frame some frames ago: the first after a restart are still those of what it is about.</summary>
        private void AddTimes()
        {
            if (_lateFrames > 0)
            {
                _lateFrames--;
                return;
            }

            _processor.Add(_counters.ProcessorMs);
            _graphicsCard.Add(_counters.GraphicsCardMs);
        }

        private void DrawDetails()
        {
            _view.DrawFrame(_frames.Mean, _frames.Worst);
            _view.DrawTimes(_processor.Take(), _graphicsCard.Take());
            _view.DrawMemory(_counters.MemoryBytes);
            if (!_watched.IsLocation)
            {
                _view.HideUnits();
                return;
            }

            // What the presentation of this frame already collected.
            var units = _units.Visible;
            int characters = 0;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].IsCharacter)
                {
                    characters++;
                }
            }

            _view.DrawUnits(characters, units.Count - characters);
        }
    }
}
