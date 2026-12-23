using System;
using System.Collections.Generic;
using Pit.Presentation.Hits;
using Pit.Presentation.PixelFont;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using TMPro;
using Unity.Entities;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A test world with the AI off, a presentation rig, the <see cref="PresentationFrame"/> and <see cref="HitNumbers"/>
    /// on its own <see cref="GameSettings"/>, and a hero sent alone to the field and observed. <see cref="Dispose"/>
    /// releases the set in reverse; a throw while building disposes what was built.
    /// </summary>
    public sealed class HitNumbersStage : IDisposable
    {
        private float _now = 100f;

        public HitNumbersStage(ContentDefinitions? content = null)
        {
            Sim = new SimTestWorld(content, decisions: false);
            try
            {
                Rig = new PresentationRig();
                Frame = new PresentationFrame(Sim, Rig);
                Settings = TestSettings.Make();
                Numbers = new HitNumbers(Frame.Events, Frame.Watched, Frame.Units, Frame.Projection, Rig.Scene, Rig.Config, Settings, new PixelTextFactory(Rig.Config), Rig.Destroyer);
                Hero = Sim.Hire("hero", "warrior");
                Group = Sim.CreateGroup(Hero);
                Sim.SendGroup(Group, "field");
                Sim.Observe(Group);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public SimTestWorld Sim { get; }

        public PresentationRig Rig { get; } = null!;

        public PresentationFrame Frame { get; } = null!;

        public GameSettings Settings { get; } = null!;

        public HitNumbers Numbers { get; } = null!;

        public Entity Hero { get; }

        public Entity Group { get; }

        /// <summary>A frame <paramref name="seconds"/> after the last one, in the loop's order.</summary>
        public void Draw(float seconds = 1f)
        {
            Numbers.Sync(DrawUpToNumbers(seconds));
        }

        /// <summary>
        /// A frame <paramref name="seconds"/> after the last one up to the numbers (watched location, map, clock, the
        /// tick's events, unit views); returns the frame's time for <see cref="HitNumbers.Sync"/>.
        /// </summary>
        public float DrawUpToNumbers(float seconds)
        {
            _now += seconds;
            Frame.Observe(_now);
            Frame.Sync(_now);
            return _now;
        }

        /// <summary>The active number objects under the view root.</summary>
        public List<TextMeshPro> ActiveNumbers()
        {
            var numbers = new List<TextMeshPro>();
            foreach (Transform child in Rig.Scene.ViewRoot)
            {
                if (child.gameObject.activeSelf && child.TryGetComponent<TextMeshPro>(out var text))
                {
                    numbers.Add(text);
                }
            }

            return numbers;
        }

        /// <summary>The texts of the active numbers.</summary>
        public List<string> Texts()
        {
            var texts = new List<string>();
            foreach (var number in ActiveNumbers())
            {
                texts.Add(number.text);
            }

            return texts;
        }

        /// <summary>In reverse, and only what the constructor got to build before a throw.</summary>
        public void Dispose()
        {
            Numbers?.Dispose();
            Frame?.Dispose();
            Rig?.Dispose();
            Sim.Dispose();
        }
    }
}
