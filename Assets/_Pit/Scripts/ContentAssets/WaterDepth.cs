namespace Pit.ContentAssets
{
    /// <summary>
    /// Which water a ground <see cref="MapTile"/> is. Only <see cref="Deep"/> blocks its cell; the others differ in how they
    /// look. The bake refuses any water off the Ground layer.
    /// </summary>
    public enum WaterDepth
    {
        /// <summary>Dry ground.</summary>
        None = 0,

        /// <summary>Stops feet, not shots: nobody walks on it, and an arrow flies over it.</summary>
        Deep = 10,

        /// <summary>Waded through at the usual speed.</summary>
        Shallow = 20,

        /// <summary>The water under a bridge or a jetty: it looks deep, is walked on, and nobody gets wet there.</summary>
        Covered = 30,
    }
}
