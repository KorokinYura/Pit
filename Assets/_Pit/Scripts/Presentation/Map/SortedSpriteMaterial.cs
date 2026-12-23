using System;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The material of every sprite that sorts among a map's Walls and Decor without being one of them: the units' layers and
    /// what flies. It has the shader of those tiles (<see cref="Wind.PlantMaterial"/>), since the renderer starts a new batch
    /// wherever the shader changes from one sprite to the next. Its wind has no strength, ever, so it draws as the default sprite
    /// material does; only because of that may it draw sprites from an atlas (the units'), whose edges the shader doesn't know.
    /// </summary>
    public sealed class SortedSpriteMaterial : IDisposable
    {
        private const string StrengthProperty = "_WindStrength";

        private readonly ViewDestroyer _destroyer;

        public SortedSpriteMaterial(PresentationConfig config, ViewDestroyer destroyer)
        {
            _destroyer = destroyer;
            Material = new Material(config.PlantMaterial) { name = nameof(SortedSpriteMaterial) };
            Material.SetFloat(StrengthProperty, 0f);
        }

        /// <summary>One for all of them.</summary>
        public Material Material { get; }

        /// <summary>Destroys the material; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _destroyer.Destroy(Material);
        }
    }
}
