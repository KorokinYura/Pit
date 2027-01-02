using Pit.Presentation.Hits;
using Pit.Presentation.Map;
using Pit.Presentation.PixelFont;
using Pit.Presentation.Settings;
using Pit.Sim.Combat;
using Pit.Sim.Physics;
using UnityEngine;

namespace Pit.Presentation.Follow
{
    /// <summary>
    /// Shakes the view a little when one of the player's characters lands a crit in the watched location, with
    /// <see cref="GameSettings.ShakeOnCrit"/> on. It writes only the follow camera's offset
    /// (<see cref="PresentationScene.CameraOffset"/>), which Cinemachine adds to the drawn picture and never feeds back into
    /// following: after a shake the camera is exactly where it would be without it. A crit during a shake starts it again,
    /// no stronger; a change of the watched location ends it. The offset is whole screen pixels, so what is settled on them
    /// (<see cref="ScreenPixels"/>) stays so; far zoomed out in a small window the whole shake is less than one, and nothing
    /// moves. While it shakes, the pointer's place on the ground is off by as much.
    /// </summary>
    public sealed class CameraShake
    {
        private readonly CombatEvents _events;
        private readonly WatchedLocation _watched;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly GameSettings _settings;
        private bool _isShaking;
        private float _start;

        public CameraShake(CombatEvents events, WatchedLocation watched, PresentationScene scene, PresentationConfig config, GameSettings settings)
        {
            _events = events;
            _watched = watched;
            _scene = scene;
            _config = config;
            _settings = settings;
        }

        /// <summary>Call after <see cref="CombatEvents.Sync"/> of the same frame, on unscaled time: a shake ends in a paused game too.</summary>
        public void Sync(float unscaledNow)
        {
            if (!_settings.ShakeOnCrit)
            {
                Stop();
                return;
            }

            if (_watched.Changed)
            {
                Stop();
            }

            if (HasCrit())
            {
                _isShaking = true;
                _start = unscaledNow;
            }

            if (!_isShaking)
            {
                return;
            }

            float progress = (unscaledNow - _start) / _config.ShakeSeconds;
            // Not a number too: a shake of no length is over at once.
            if (!(progress < 1f))
            {
                Stop();
                return;
            }

            _scene.CameraOffset.Offset = OffsetAt(progress);
        }

        /// <summary>A crit on an enemy is a character's: units hurt only the other team, and the attacker itself may be gone by now.</summary>
        private bool HasCrit()
        {
            var hits = _events.Hits;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                if (hit.IsCritical && !hit.IsOverTime && hit.TargetTeam == TeamKind.Enemies)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Round and round, ever closer to rest; each axis rounded toward rest, so never farther than the config's.</summary>
        private Vector3 OffsetAt(float progress)
        {
            var screen = new ScreenPixels(_scene.Camera, _scene.ViewRoot);
            float farthest = _config.ShakePixels / _config.ArtPixelsPerUnit;
            float pixels = screen.Count(farthest) * (1f - progress);
            float angle = progress * _config.ShakeTurns * 2f * Mathf.PI;
            return new Vector3(screen.Length((int)(Mathf.Cos(angle) * pixels)), screen.Length((int)(Mathf.Sin(angle) * pixels)), 0f);
        }

        private void Stop()
        {
            if (_isShaking)
            {
                _isShaking = false;
                _scene.CameraOffset.Offset = Vector3.zero;
            }
        }
    }
}
