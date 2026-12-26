using Pit.ContentAssets;

namespace Pit.Presentation.Units
{
    /// <summary>The body a character is drawn with: its look and the set of held weapons that look is of, which its gear is drawn in too.</summary>
    public readonly struct DrawnBody
    {
        public readonly BodyLook Look;
        /// <summary>The set its hands hold, or <see cref="WeaponSet.OneHanded"/> for a body without that one and for a look without sets.</summary>
        public readonly WeaponSet Set;

        public DrawnBody(BodyLook look, WeaponSet set)
        {
            Look = look;
            Set = set;
        }
    }
}
