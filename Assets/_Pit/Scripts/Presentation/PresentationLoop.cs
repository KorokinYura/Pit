using Pit.Presentation.Map;
using VContainer.Unity;

namespace Pit.Presentation
{
    /// <summary>
    /// Drives the presentation once per frame, after the simulation's ticks of that frame (PreLateUpdate), in a fixed
    /// order: what is watched first, then what is drawn from it.
    /// </summary>
    public sealed class PresentationLoop : ILateTickable
    {
        private readonly WatchedLocation _watched;
        private readonly MapView _map;

        public PresentationLoop(WatchedLocation watched, MapView map)
        {
            _watched = watched;
            _map = map;
        }

        public void LateTick()
        {
            _watched.Refresh();
            _map.Sync();
        }
    }
}
