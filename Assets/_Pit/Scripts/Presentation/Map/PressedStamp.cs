namespace Pit.Presentation.Map
{
    /// <summary>A stamp and how far the grass under it is down.</summary>
    internal struct PressedStamp
    {
        public PressStamp Stamp;

        /// <summary>0 for grass that stands, 1 for grass all the way down.</summary>
        public float Pressed;

        /// <summary>The seconds until the grass begins to rise, below 0 after that; only for a stamp left behind.</summary>
        public float Held;
    }
}
