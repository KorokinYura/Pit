using Pit.Presentation.Map;

namespace Pit.Tests.PlayMode
{
    /// <summary>How much grass the game holds down: the stamps the shader gets, each once for every bin of the window it touches.</summary>
    internal sealed class PressedPlaces
    {
        private readonly GrassPress _press;

        public PressedPlaces(GrassPress press)
        {
            _press = press;
        }

        /// <summary>0 while no meadow is on the screen.</summary>
        public int Count()
        {
            var bins = _press.Window.Bins;
            return _press.Window.IsEmpty ? 0 : (_press.Numbers.Length - (BinStamps.HeaderNumbers + bins.x * bins.y + 1)) / BinStamps.PlaceNumbers;
        }
    }
}
