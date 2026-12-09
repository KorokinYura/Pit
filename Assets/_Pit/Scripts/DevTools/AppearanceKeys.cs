using System.Collections.Generic;

namespace Pit.DevTools
{
    /// <summary>The content's look options as the debug panel offers them, each list in content order.</summary>
    public sealed class AppearanceKeys
    {
        public AppearanceKeys(IReadOnlyList<string> hairstyles, IReadOnlyList<string> beards, IReadOnlyList<string> skinTones)
        {
            Hairstyles = hairstyles;
            Beards = beards;
            SkinTones = skinTones;
        }

        public IReadOnlyList<string> Hairstyles { get; }

        /// <summary><see cref="CharacterView.NoBeard"/> first, then the beards.</summary>
        public IReadOnlyList<string> Beards { get; }

        public IReadOnlyList<string> SkinTones { get; }
    }
}
