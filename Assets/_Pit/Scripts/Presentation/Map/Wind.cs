using System;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The wind that bends the plants: owns the material they are drawn with in play, a copy of the config's
    /// (<see cref="PresentationConfig.PlantMaterial"/>), so play never changes the asset.
    /// </summary>
    public sealed class Wind : IDisposable
    {
        private readonly ViewDestroyer _destroyer;

        public Wind(PresentationConfig config, ViewDestroyer destroyer)
        {
            _destroyer = destroyer;
            PlantMaterial = new Material(config.PlantMaterial);
        }

        /// <summary>What every tilemap with plants on it is drawn with.</summary>
        public Material PlantMaterial { get; }

        /// <summary>Destroys the material; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _destroyer.Destroy(PlantMaterial);
        }
    }
}
