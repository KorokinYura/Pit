using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The wind: runs the clock and the gusts' way over the map, and writes them with its strength (<see cref="WindLevel"/>)
    /// and the config's gust size to every material it moves: the one the plants on Walls and Decor share, one for each
    /// sprite drawn many at a time (<see cref="CreateMaterial"/>), and the tall grass's (<see cref="CreateGrassMaterial"/>). All are copies of the config's
    /// (<see cref="PresentationConfig.PlantMaterial"/>), so play never changes the asset.
    /// </summary>
    public sealed class Wind : IDisposable
    {
        // Wind.hlsl's WIND_TURN (radians per second) and WIND_CELLS: its pattern repeats after them, so they must be the same
        // here and there. PlantShaderTests.AtTheWrap_ThePictureIsTheSame fails when the wrap would show.
        private const double Turn = 0.1;
        private const int Cells = 256;
        private const string MaskName = "_SwayMask";

        private readonly int _strengthId = Shader.PropertyToID("_WindStrength");
        private readonly int _timeId = Shader.PropertyToID("_WindTime");
        private readonly int _flowId = Shader.PropertyToID("_WindFlow");
        private readonly int _gustSizeId = Shader.PropertyToID("_WindGustSize");
        private readonly int _maskId = Shader.PropertyToID(MaskName);
        private readonly int _frameId = Shader.PropertyToID("_SpriteFrame");
        private readonly int _grassId = Shader.PropertyToID("_Grass");
        private readonly int _overMarksId = Shader.PropertyToID("_OverMarks");
        private readonly int _leanId = Shader.PropertyToID("_GrassLean");
        // PlantMaterial first, then what CreateMaterial and CreateGrassMaterial made and nobody has released.
        private readonly List<Material> _materials = new List<Material>();
        private readonly PresentationConfig _config;
        private readonly WindLevel _level;
        private readonly ViewDestroyer _destroyer;
        // Seconds, and tiles to the right; each within its period, so the floats the shader gets stay fine after days.
        private double _clock;
        private double _flow;

        public Wind(PresentationConfig config, WindLevel level, ViewDestroyer destroyer)
        {
            _config = config;
            _level = level;
            _destroyer = destroyer;
            PlantMaterial = new Material(config.PlantMaterial);
            _materials.Add(PlantMaterial);
        }

        /// <summary>What the drawn <c>Walls</c> and <c>Decor</c> share.</summary>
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
            _level.Advance(step);
            _clock = (_clock + step) % ClockPeriod;
            // The way is summed up frame by frame: a time multiplied by the speed would throw the gusts across the map when it changes.
            _flow = (_flow + step * _level.GustSpeed) % FlowPeriod;
            foreach (var material in _materials)
            {
                Write(material);
            }
        }

        /// <summary>
        /// A material for many quads of one sprite in one mesh: they share the mesh's matrix, so the shader finds each one's foot
        /// from the sprite's size and pivot, and nobody but the material names the texture. The sprite is upright and
        /// its whole texture. The wind writes to it until <see cref="Release"/>.
        /// </summary>
        public Material CreateMaterial(Sprite sprite)
        {
            var material = new Material(_config.PlantMaterial) { name = sprite.name };
            var size = sprite.rect.size / sprite.pixelsPerUnit;
            var pivot = sprite.pivot / sprite.pixelsPerUnit;
            material.mainTexture = sprite.texture;
            material.SetVector(_frameId, new Vector4(size.x, size.y, pivot.x, pivot.y));
            var textures = new SecondarySpriteTexture[sprite.GetSecondaryTextureCount()];
            sprite.GetSecondaryTextures(textures);
            foreach (var texture in textures)
            {
                if (texture.name == MaskName)
                {
                    material.SetTexture(_maskId, texture.texture);
                }
            }

            Write(material);
            _materials.Add(material);
            return material;
        }

        /// <summary>
        /// A material for the strips of tall grass and wheat (<see cref="MeadowStrips"/>), whose clumps are cut from one sheet: every
        /// clump's corners say where its foot and its picture are, which only the shader's grass reads, and it bends by its height,
        /// without a sway mask. The wind writes to it until <see cref="Release"/>.
        /// </summary>
        public Material CreateGrassMaterial(Texture sheet)
        {
            var material = new Material(_config.PlantMaterial) { name = sheet.name, mainTexture = sheet };
            material.SetFloat(_grassId, 1f);
            material.SetFloat(_leanId, _config.GrassLean);
            // Drawn over the ground, not over what GroundMark.shader drew on it.
            material.SetFloat(_overMarksId, 0f);
            Write(material);
            _materials.Add(material);
            return material;
        }

        /// <summary>Destroys a material of <see cref="CreateMaterial"/> or <see cref="CreateGrassMaterial"/>; nothing when the wind went first.</summary>
        public void Release(Material material)
        {
            if (_materials.Remove(material))
            {
                _destroyer.Destroy(material);
            }
        }

        /// <summary>Destroys the materials that are left; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            foreach (var material in _materials)
            {
                _destroyer.Destroy(material);
            }

            _materials.Clear();
        }

        private void Write(Material material)
        {
            material.SetFloat(_strengthId, _level.Strength);
            material.SetFloat(_timeId, (float)_clock);
            material.SetFloat(_flowId, (float)_flow);
            material.SetVector(_gustSizeId, _config.GustSize);
        }
    }
}
