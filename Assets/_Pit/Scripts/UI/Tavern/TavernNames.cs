using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Sim.Roster;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// The names a new character's name is drawn from (decision 49), in the tavern and in a new game: the content's usable names
    /// (<see cref="ContentAssetIndex.MaleNames"/>, <see cref="ContentAssetIndex.FemaleNames"/>) that also fit the name
    /// field (UiConfig.NameMaxLength characters); a longer one is skipped, with one warning naming them all. Made once,
    /// by the factory of either.
    /// </summary>
    public sealed class TavernNames
    {
        private readonly List<string> _male = new List<string>();
        private readonly List<string> _female = new List<string>();

        public TavernNames(ContentAssetIndex assets, UiConfig config)
        {
            var skipped = new StringBuilder();
            Keep(assets.MaleNames, _male, config.NameMaxLength, skipped);
            Keep(assets.FemaleNames, _female, config.NameMaxLength, skipped);
            if (skipped.Length > 0)
            {
                Debug.LogWarning($"The appearance asset's names longer than UiConfig.NameMaxLength ({config.NameMaxLength}) are never drawn for a new character: {skipped}.");
            }
        }

        public IReadOnlyList<string> Male => _male;

        public IReadOnlyList<string> Female => _female;

        /// <summary>A body's list.</summary>
        public IReadOnlyList<string> Of(BodyType body)
        {
            return body == BodyType.Female ? _female : _male;
        }

        /// <summary>A random name of a body's list, never the one shown while the list has two or more; empty for an empty list.</summary>
        public string Draw(BodyType body, string shown, ref Random random)
        {
            var names = Of(body);
            if (names.Count < 2)
            {
                return names.Count == 0 ? "" : names[0];
            }

            int current = IndexOf(names, shown);
            if (current < 0)
            {
                return names[random.NextInt(names.Count)];
            }

            int index = random.NextInt(names.Count - 1);
            return names[index >= current ? index + 1 : index];
        }

        private int IndexOf(IReadOnlyList<string> names, string name)
        {
            for (int i = 0; i < names.Count; i++)
            {
                if (string.Equals(names[i], name, System.StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        private void Keep(IReadOnlyList<string> names, List<string> kept, int maxLength, StringBuilder skipped)
        {
            foreach (string name in names)
            {
                if (name.Length <= maxLength)
                {
                    kept.Add(name);
                    continue;
                }

                skipped.Append(skipped.Length > 0 ? ", " : "").Append('"').Append(name).Append('"');
            }
        }
    }
}
