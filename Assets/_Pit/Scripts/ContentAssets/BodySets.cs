using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A character's body: a look for each kind of weapon it can hold.</summary>
    [Serializable]
    public sealed class BodySets
    {
        [Tooltip("Each set once. OneHanded is needed: a body without the held weapon's set stands in it.")]
        public List<BodySet> Sets = new List<BodySet>();

        /// <summary>The look of a set; null when the body has none.</summary>
        public BodyLook? Of(WeaponSet set)
        {
            foreach (var body in Sets)
            {
                if (body.Set == set)
                {
                    return body.Look;
                }
            }

            return null;
        }
    }
}
