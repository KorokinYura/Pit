using System;

namespace Pit.ContentAssets
{
    /// <summary>A character's body with one kind of weapon in its hands.</summary>
    [Serializable]
    public sealed class BodySet
    {
        public WeaponSet Set;
        public BodyLook Look = new BodyLook();
    }
}
