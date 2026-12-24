using System;
using System.Collections.Generic;
using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The shipped archer (Plan 07 M1) for the tests: its class, skills, gear and both bows as the catalog has them, nothing
    /// copied by hand, on the test content and its maps; and Arcane arrow, which it no longer learns.
    /// </summary>
    public sealed class ArcherContent
    {
        public const string Archer = "archer";
        public const string PowerShot = "power_shot";
        public const string HobblingShot = "hobbling_shot";
        /// <summary>What Hobbling shot leaves on its target.</summary>
        public const string Hobbled = "hobbled";
        public const string HuntersZeal = "hunters_zeal";
        /// <summary>What Hunter's zeal gives.</summary>
        public const string HuntersZealEffect = "hunters_zeal_fx";
        public const string LightStep = "light_step";
        public const string RainOfArrows = "rain_of_arrows";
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
            Take(content.Effects, shipped.Effects, effect => effect.Key, Bleeding, Hobbled, HuntersZealEffect);
            Take(content.Skills, shipped.Skills, skill => skill.Key, BowContent.Shot, PowerShot, HobblingShot, HuntersZeal, EagleEye, LightStep, SerratedArrow, RainOfArrows, BurstingShot, ArcaneArrow);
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
