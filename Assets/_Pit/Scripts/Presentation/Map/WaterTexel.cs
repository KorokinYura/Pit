using System.Runtime.InteropServices;

namespace Pit.Presentation.Map
{
    /// <summary>A texel of a water's baked picture (<see cref="BakeWater"/>), as <c>TextureFormat.RG16</c> has it: 255 is the whole.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct WaterTexel
    {
        /// <summary>The share of water among the cells around, with the noise of the shore: from a half on there is water.</summary>
        public byte Water;

        /// <summary>The share of shallow water among them.</summary>
        public byte Shallow;
    }
}
