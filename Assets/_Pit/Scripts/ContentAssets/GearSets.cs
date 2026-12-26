using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A piece of gear, a hairstyle or a beard: its clips for each set it is worn in.</summary>
    [Serializable]
    public sealed class GearSets
    {
        [Tooltip("Each set once, as many as the piece can be worn in: a two-handed weapon only its own. On a body of another set it is not drawn, with a warning.")]
        public List<GearSet> Sets = new List<GearSet>();

        /// <summary>No frames in any set: the gear has no look of this kind.</summary>
        public bool IsEmpty
        {
            get
            {
                foreach (var gear in Sets)
                {
                    if (!gear.Clips.IsEmpty)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>The clips of a set; null when the piece has none.</summary>
        public GearClips? Of(WeaponSet set)
        {
            foreach (var gear in Sets)
            {
                if (gear.Set == set && !gear.Clips.IsEmpty)
                {
                    return gear.Clips;
                }
            }

            return null;
        }
    }
}
