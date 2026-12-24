using System;
using System.Collections.Generic;
using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The shipped archer (Plan 06 M5 Task 6) for the tests: its class, skills, gear and both bows as the catalog has them,
    /// nothing copied by hand, on the test content and its maps.
    /// </summary>
    public sealed class ArcherContent
    {
        public const string Archer = "archer";
        public const string PowerShot = "power_shot";
        public const string ArcaneArrow = "arcane_arrow";
        public const string EagleEye = "eagle_eye";
        public const string BurstingShot = "bursting_shot";
        public const string SerratedArrow = "serrated_arrow";
        /// <summary>What Serrated arrow leaves on its target.</summary>
        public const string Bleeding = "bleeding";
        public const string LeatherArmor = "leather_armor";

        /// <summary>The test content with the archer in it.</summary>
        public ContentDefinitions Create()
        {
            var content = new TestContent().Create();
            var shipped = new ShippedContent().Create();
            Take(content.Effects, shipped.Effects, effect => effect.Key, Bleeding);
            Take(content.Skills, shipped.Skills, skill => skill.Key, BowContent.Shot, PowerShot, ArcaneArrow, EagleEye, SerratedArrow, BurstingShot);
            Take(content.Items, shipped.Items, item => item.Key, LeatherArmor, BowContent.ShortBow, BowContent.RuneBow);
            Take(content.Classes, shipped.Classes, characterClass => characterClass.Key, Archer);
            return content;
        }

        private void Take<T>(List<T> into, List<T> from, Func<T, string> keyOf, params string[] keys)
        {
            foreach (string key in keys)
            {
                int index = from.FindIndex(entry => keyOf(entry) == key);
                if (index < 0)
                {
                    throw new InvalidOperationException($"{key} doesn't ship.");
                }

                into.RemoveAll(entry => keyOf(entry) == key);
                into.Add(from[index]);
            }
        }
    }
}
