using Pit.ContentAssets;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>A group of touching cells of one look, at any depth, on the drawn map.</summary>
    internal struct Water
    {
        public WaterLook Look;

        /// <summary>Its cells with its bank's, a rectangle of the map; past the last one.</summary>
        public int2 First;

        /// <inheritdoc cref="First"/>
        public int2 End;

        /// <summary>How many cells it has with its bank's.</summary>
        public int CellCount;
    }
}
