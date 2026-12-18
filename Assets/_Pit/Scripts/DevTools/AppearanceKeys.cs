using System;
using System.Collections.Generic;
using Pit.Sim.Roster;

namespace Pit.DevTools
{
    /// <summary>The content's look options as the debug panel offers them, each list in content order.</summary>
    public sealed class AppearanceKeys
    {
        private readonly IReadOnlyList<string> _maleHairstyles;
        private readonly IReadOnlyList<string> _femaleHairstyles;

        public AppearanceKeys(IReadOnlyList<string> maleHairstyles, IReadOnlyList<string> femaleHairstyles, IReadOnlyList<string> beards, IReadOnlyList<string> skinTones)
        {
            _maleHairstyles = maleHairstyles;
            _femaleHairstyles = femaleHairstyles;
            Beards = beards;
            SkinTones = skinTones;
        }

        /// <summary><see cref="CharacterView.NoBeard"/> first, then the beards.</summary>
        public IReadOnlyList<string> Beards { get; }

        public IReadOnlyList<string> SkinTones { get; }

        /// <summary>The body's own hairstyles (decision 59); none for an unknown body.</summary>
        public IReadOnlyList<string> HairstylesOf(BodyType body)
        {
            switch (body)
            {
                case BodyType.Male:
                    return _maleHairstyles;
                case BodyType.Female:
                    return _femaleHairstyles;
                default:
                    return Array.Empty<string>();
            }
        }
    }
}
