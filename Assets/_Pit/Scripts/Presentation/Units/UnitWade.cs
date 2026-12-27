using Pit.ContentAssets;
using Pit.Presentation.Map;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The water drawn around one unit's feet in the shallows: a patch that covers them and a broken ring of foam at the waterline, sorted
    /// with the unit's layers, just in front of them. A view gets one when it first comes into the shallows and keeps it. Plain data, as
    /// <see cref="UnitView"/>: <see cref="UnitViewFactory"/> makes, shows and hides it, <c>WaterSteps</c> plays it and measures the
    /// way between two splashes.
    /// </summary>
    public sealed class UnitWade
    {
        public UnitWade(GameObject root, SpriteRenderer patch, SpriteRenderer ring)
        {
            Root = root;
            Patch = patch;
            Ring = ring;
        }

        public GameObject Root { get; }

        public SpriteRenderer Patch { get; }

        public SpriteRenderer Ring { get; }

        /// <summary>Whether the patch and the ring are drawn now, and so its unit has no shadow.</summary>
        public bool IsShown { get; set; }

        /// <summary>Whether its unit was in the shallows in the last frame, also where the shore leaves the patch no room: its way counts.</summary>
        public bool IsInShallows { get; set; }

        /// <summary>From when on the patch may be drawn; later than now only after the shore took it. Valid only while <see cref="IsInShallows"/>.</summary>
        public float ShownFrom { get; set; }

        /// <summary>The water whose colors it has, as last written; null before the first.</summary>
        public WaterLook? Look { get; set; }

        /// <summary>The clips it plays, for its unit's size; null before the first.</summary>
        public WadeClips? Clips { get; set; }

        /// <summary>How far under its unit's point the two are drawn, as last written: at the lowest sole.</summary>
        public float Soles { get; set; }

        /// <summary>The frame last written to both renderers; -1 when the next one must be written.</summary>
        public int Frame { get; set; } = -1;

        /// <summary>Where its unit was drawn in the last frame, local to the location. Valid only while <see cref="IsInShallows"/>, as what follows.</summary>
        public float2 Place { get; set; }

        /// <summary>How far its unit has waded since its last splash, in cells.</summary>
        public float Way { get; set; }

        /// <summary>Whether the last splash was under the right foot; they take turns.</summary>
        public bool IsRightFoot { get; set; }

        /// <summary>The number of <c>WaterSteps</c>' last sync that saw it wade.</summary>
        public uint SeenIn { get; set; }

        /// <summary>
        /// Whether <c>WaterSteps</c> has its view on its list; its own mark, which giving the view back leaves alone, as
        /// <see cref="UnitView.IsReacting"/>.
        /// </summary>
        public bool IsListed { get; set; }
    }
}
