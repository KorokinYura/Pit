using Pit.Commands;
using Pit.Sim.Core;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Darkens the field when the watch goes to another place, a location or the village, and lights it again there. Everything
    /// else is at the new place at once: the selection, the camera, the pointer, the units. Only what is seen lags behind: the last
    /// place's picture gets dark, one frame is black, and in the next one, still black, the new map is built and drawn for the first time
    /// (<see cref="HoldsMap"/>), so its long frame falls into the dark; then the new place comes out of it. A switch during a fade goes on
    /// from the darkness there is and ends on the newest place. Another group in the same place and the content read again are no
    /// switch. It stays black while there is no place to show, and at the game's start until the save is loaded: the first tick watches the
    /// village, whatever the save watches. With both times 0 (<see cref="FadeTimes.IsCut"/>) it does nothing.
    /// </summary>
    public sealed class SwitchFade
    {
        private readonly WatchedLocation _watched;
        private readonly FieldCurtain _curtain;
        private readonly PresentationConfig _config;
        private readonly EntityQuery _hold;
        private readonly EntityQuery _clock;
        private Phase _phase;
        private FadeTimes _times;
        // The place watched as of the last frame: the hub, a location's index, or neither (false and -1).
        private bool _wasHub;
        private int _lastIndex = -1;
        private Loading _loading;
        // The newest tick when the save was first seen loaded.
        private uint _loadedTick;

        public SwitchFade(World world, WatchedLocation watched, FieldCurtain curtain, PresentationConfig config)
        {
            _watched = watched;
            _curtain = curtain;
            _config = config;
            // Owned by the world and disposed with it.
            _hold = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandHold>());
            _clock = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
        }

        private enum Phase
        {
            None = 0,
            // The last place's picture on its way to black.
            Darkening = 10,
            // The first black frame, which has to reach the screen before the long one; more of them while nothing can be shown.
            Black = 20,
            // Still black: the new map is built and drawn in this frame.
            Opening = 30,
            Lighting = 40,
        }

        private enum Loading
        {
            // No save session has held the commands: nothing to wait for.
            None = 0,
            Held = 10,
            // Loaded, but the place it watches is asked for with a request, which the next tick takes.
            Asked = 20,
            Done = 30,
        }

        /// <summary>0 with the field as it is, 1 with it black.</summary>
        public float Darkness { get; private set; }

        public bool IsRunning => _phase != Phase.None;

        /// <summary>The new map is not to be built yet: the last place's picture, or black before the new place is ready, is on the screen.</summary>
        public bool HoldsMap => _phase is Phase.Darkening or Phase.Black;

        /// <summary>
        /// Call after <see cref="WatchedLocation.Refresh"/> and before anything is drawn from it, in every frame: in the frame
        /// of a switch the last place is still there to be pictured.
        /// </summary>
        /// <param name="deltaTime">
        /// The frame's unscaled seconds, of which at most <see cref="PresentationConfig.MaxFadeStep"/> count: a long frame doesn't jump
        /// over the fade.
        /// </param>
        public void Sync(float deltaTime)
        {
            bool isLoading = ReadLoading();
            // Neither: only until the content, gone for a while in the editor, is back.
            bool isWaiting = isLoading || (!_watched.IsHub && !_watched.IsLocation);
            if (!TryBegin(isWaiting))
            {
                _phase = _phase switch
                {
                    Phase.Black when !isWaiting => Phase.Opening,
                    Phase.Opening => Phase.Lighting,
                    _ => _phase,
                };
            }

            float step = Mathf.Min(deltaTime, _config.MaxFadeStep);
            switch (_phase)
            {
                case Phase.Darkening:
                    Move(1f, step, _times.OutSeconds);
                    _phase = Darkness >= 1f ? Phase.Black : Phase.Darkening;
                    _curtain.ShowPicture(Darkness);
                    break;
                case Phase.Black:
                    _curtain.ShowPicture(Darkness);
                    break;
                case Phase.Opening:
                    _curtain.ShowField(Darkness);
                    break;
                case Phase.Lighting:
                    Move(0f, step, _times.InSeconds);
                    if (Darkness <= 0f)
                    {
                        End();
                    }
                    else
                    {
                        _curtain.ShowField(Darkness);
                    }

                    break;
            }
        }

        /// <summary>Whether the watch went to another place in this frame; the fade then starts, or goes on from its darkness.</summary>
        private bool TryBegin(bool isWaiting)
        {
            bool wasHub = _wasHub;
            int lastIndex = _lastIndex;
            _wasHub = _watched.IsHub;
            _lastIndex = _watched.Index;
            if (_wasHub == wasHub && _lastIndex == lastIndex)
            {
                return false;
            }

            _times = wasHub || _wasHub ? _config.VillageFade : _config.LocationFade;
            if (_times.IsCut)
            {
                End();
                return true;
            }

            if (!IsRunning && !wasHub && lastIndex < 0)
            {
                // Nothing was drawn, as before the game's first tick: the screen is black already.
                Darkness = 1f;
            }

            if (Darkness >= 1f)
            {
                // Black is on the screen since the last frame.
                _phase = isWaiting ? Phase.Black : Phase.Opening;
                return true;
            }

            // While a picture still darkens it stays: the place between was never seen. Black at once needs none.
            if (_phase != Phase.Darkening && _times.OutSeconds > 0f)
            {
                _curtain.TakePicture();
            }

            _phase = Phase.Darkening;
            return true;
        }

        /// <summary>
        /// Whether the game still starts: the save session holds the commands until the save is loaded, and one tick later the place it
        /// watches is watched. Read after the frame's ticks, so a tick newer than the one seen here has taken the request.
        /// </summary>
        private bool ReadLoading()
        {
            if (_loading == Loading.Done)
            {
                return false;
            }

            if (!_hold.IsEmpty)
            {
                _loading = Loading.Held;
                return true;
            }

            if (_loading == Loading.None)
            {
                return false;
            }

            uint tick = _clock.TryGetSingleton<SimClock>(out var clock) ? clock.Tick : 0;
            if (_loading == Loading.Held)
            {
                _loading = Loading.Asked;
                _loadedTick = tick;
                return true;
            }

            if (tick == _loadedTick)
            {
                return true;
            }

            _loading = Loading.Done;
            return false;
        }

        private void Move(float target, float step, float seconds)
        {
            Darkness = Mathf.MoveTowards(Darkness, target, seconds > 0f ? step / seconds : 1f);
        }

        private void End()
        {
            _phase = Phase.None;
            Darkness = 0f;
            _curtain.Hide();
        }
    }
}
