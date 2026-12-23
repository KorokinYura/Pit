using System;
using System.Collections.Generic;
using Pit.Authoring;
using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The shipped archer (Plan 06 M5 Task 6) for the tests: its class, skills, gear and both bows as the catalog has them,
    /// nothing copied by hand, on the test content and its maps, or the whole shipped content.
    /// </summary>
    public sealed class ArcherContent
    {
        public const string Archer = "archer";
        public const string PowerShot = "power_shot";
        public const string ArcaneArrow = "arcane_arrow";
        public const string EagleEye = "eagle_eye";
        public const string BurstingShot = "bursting_shot";
        public const string LeatherArmor = "leather_armor";

        /// <summary>The test content with the archer in it.</summary>
        public ContentDefinitions Create()
        {
            var content = new TestContent().Create();
            var shipped = CreateShipped();
            Take(content.Skills, shipped.Skills, skill => skill.Key, BowContent.Shot, PowerShot, ArcaneArrow, EagleEye, BurstingShot);
            Take(content.Items, shipped.Items, item => item.Key, LeatherArmor, BowContent.ShortBow, BowContent.RuneBow);
            Take(content.Classes, shipped.Classes, characterClass => characterClass.Key, Archer);
            return content;
        }

        /// <summary>Everything the game ships.</summary>
        public ContentDefinitions CreateShipped()
        {
            return new ContentAssetConverter(new MapReader()).Convert(new ShippedContent().LoadCatalog().Assets);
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
