using System;

namespace Pit.ContentAssets
{
    /// <summary>A piece of gear on a body with one kind of weapon in its hands.</summary>
    [Serializable]
    public sealed class GearSet
    {
        public WeaponSet Set;
        public GearClips Clips = new GearClips();
    }
}
