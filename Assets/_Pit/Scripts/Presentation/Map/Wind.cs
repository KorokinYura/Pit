using System;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The wind: runs the clock and the gusts' way over the map, and writes them with the config's strength and gust size to
    /// every material it moves, now the one the plants are drawn with, a copy of the config's
    /// (<see cref="PresentationConfig.PlantMaterial"/>), so play never changes the asset.
    /// </summary>
    public sealed class Wind : IDisposable
    {
        // Wind.hlsl's WIND_TURN (radians per second) and WIND_CELLS: its pattern repeats after them, so they must be the same
        // here and there. PlantShaderTests.AtTheWrap_ThePictureIsTheSame fails when the wrap would show.
        private const double Turn = 0.1;
        private const int Cells = 256;

        private readonly int _strengthId = Shader.PropertyToID("_WindStrength");
        private readonly int _timeId = Shader.PropertyToID("_WindTime");
        private readonly int _flowId = Shader.PropertyToID("_WindFlow");
        private readonly int _gustSizeId = Shader.PropertyToID("_WindGustSize");
        private readonly PresentationConfig _config;
        private readonly ViewDestroyer _destroyer;
        // Seconds, and tiles to the right; each within its period, so the floats the shader gets stay fine after days.
        private double _clock;
        private double _flow;

        public Wind(PresentationConfig config, ViewDestroyer destroyer)
        {
            _config = config;
            _destroyer = destroyer;
            PlantMaterial = new Material(config.PlantMaterial);
        }

        /// <summary>What every tilemap with plants on it is drawn with.</summary>
        public Material PlantMaterial { get; }

        /// <summary>The seconds after which every sway and flutter is where it was, and the clock starts again.</summary>
        public double ClockPeriod => 2 * Math.PI / Turn;

        /// <summary>The tiles after which the gusts repeat, and their way starts again.</summary>
        public double FlowPeriod => Cells * (double)_config.GustSize.x;

        /// <summary>
        /// Moves the wind on by a frame, by at most <see cref="PresentationConfig.MaxWindStep"/>, so nothing jumps after a hitch.
        /// Allocates nothing.
        /// </summary>
        /// <param name="deltaTime">The frame's unscaled seconds: the wind goes on in a paused game and doesn't race in a fast one.</param>
        public void Sync(float deltaTime)
        {
            double step = Math.Min(deltaTime, _config.MaxWindStep);
            _clock = (_clock + step) % ClockPeriod;
            _flow = (_flow + step * _config.GustSpeed) % FlowPeriod;
            Write(PlantMaterial);
        }

        /// <summary>Destroys the material; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _destroyer.Destroy(PlantMaterial);
        }

        private void Write(Material material)
        {
            material.SetFloat(_strengthId, _config.WindStrength);
            material.SetFloat(_timeId, (float)_clock);
            material.SetFloat(_flowId, (float)_flow);
            material.SetVector(_gustSizeId, _config.GustSize);
        }
    }
}
