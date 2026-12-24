using Pit.Presentation.Units;

namespace Pit.Presentation.Map
{
    /// <summary>Somebody drawn on its feet in this frame.</summary>
    internal readonly struct Stander
    {
        public Stander(StampKey key, UnitView view)
        {
            Key = key;
            View = view;
        }

        /// <summary>The same from frame to frame.</summary>
        public StampKey Key { get; }

        /// <summary>A styled view: it has a look.</summary>
        public UnitView View { get; }
    }
}
