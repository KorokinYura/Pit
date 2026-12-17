using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Sim.Roster;
using UnityEngine;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// The names the tavern draws a new character's name from (decision 49): the content's usable names
    /// (<see cref="ContentAssetIndex.MaleNames"/>, <see cref="ContentAssetIndex.FemaleNames"/>) that also fit the name
    /// field (UiConfig.NameMaxLength characters); a longer one is skipped, with one warning naming them all. Made once,
    /// by the tavern's factory.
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
                Debug.LogWarning($"The appearance asset's names longer than UiConfig.NameMaxLength ({config.NameMaxLength}) are not drawn by the tavern: {skipped}.");
            }
        }

        public IReadOnlyList<string> Male => _male;

        public IReadOnlyList<string> Female => _female;

        /// <summary>A body's list.</summary>
        public IReadOnlyList<string> Of(BodyType body)
        {
            return body == BodyType.Female ? _female : _male;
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
