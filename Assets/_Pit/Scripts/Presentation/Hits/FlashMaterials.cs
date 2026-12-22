using System;
using Pit.Presentation.Units;
using UnityEngine;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// The materials a flashing unit is drawn with: one per kind of flash and step (<see cref="PresentationConfig.FlashSteps"/>),
    /// made once at the start and shared by every unit that flashes, so nothing is made or set per unit.
    /// </summary>
    public sealed class FlashMaterials : IDisposable
    {
        private const string ColorProperty = "_FlashColor";
        private const string ShareProperty = "_FlashShare";

        private readonly ViewDestroyer _destroyer;
        // By FlashKind value, then by step.
        private readonly Material[][] _materials;

        public FlashMaterials(PresentationConfig config, ViewDestroyer destroyer)
        {
            _destroyer = destroyer;
            StepCount = config.FlashSteps.Length;
            var kinds = (FlashKind[])Enum.GetValues(typeof(FlashKind));
            _materials = new Material[kinds.Length][];
            foreach (var kind in kinds)
            {
                var steps = new Material[StepCount];
                for (int step = 0; step < steps.Length; step++)
                {
                    steps[step] = new Material(config.FlashShader) { name = $"Flash{kind}{step}" };
                    steps[step].SetColor(ColorProperty, ColorOf(kind, config));
                    steps[step].SetFloat(ShareProperty, config.FlashSteps[step]);
                }

                _materials[(int)kind] = steps;
            }
        }

        /// <summary>How many steps a flash has.</summary>
        public int StepCount { get; }

        public Material Of(FlashKind kind, int step)
        {
            return _materials[(int)kind][step];
        }

        /// <summary>Destroys the materials; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            foreach (var steps in _materials)
            {
                foreach (var material in steps)
                {
                    _destroyer.Destroy(material);
                }
            }
        }

        private Color ColorOf(FlashKind kind, PresentationConfig config)
        {
            return kind switch
            {
                FlashKind.Character => config.CharacterFlashColor,
                FlashKind.Heal => config.HealFlashColor,
                _ => config.EnemyFlashColor,
            };
        }
    }
}
