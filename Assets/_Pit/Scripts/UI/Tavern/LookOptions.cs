using System;
using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Roster;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// The look options the content's blob has, in its order (the order the editor's arrows step through), copied by
    /// <see cref="TavernReader"/> when the content changed: an option the content lost is never offered (decision 51).
    /// Each body has its own hairstyles (decision 59).
    /// </summary>
    public sealed class LookOptions
    {
        internal readonly List<ContentId> MaleHairstyleList = new List<ContentId>();
        internal readonly List<ContentId> FemaleHairstyleList = new List<ContentId>();
        internal readonly List<ContentId> BeardList = new List<ContentId>();
        internal readonly List<ContentId> SkinToneList = new List<ContentId>();

        /// <summary>The body's own hairstyles; none for an unknown body.</summary>
        public IReadOnlyList<ContentId> HairstylesOf(BodyType body)
        {
            switch (body)
            {
                case BodyType.Male:
                    return MaleHairstyleList;
                case BodyType.Female:
                    return FemaleHairstyleList;
                default:
                    return Array.Empty<ContentId>();
            }
        }

        /// <summary>The beards; no beard is none, not an entry.</summary>
        public IReadOnlyList<ContentId> Beards => BeardList;

        public IReadOnlyList<ContentId> SkinTones => SkinToneList;

        /// <summary>Grows whenever the lists were copied again.</summary>
        public uint Version { get; internal set; }

        internal void Read(ref AppearanceOptions options)
        {
            Copy(ref options.MaleHairstyles, MaleHairstyleList);
            Copy(ref options.FemaleHairstyles, FemaleHairstyleList);
            Copy(ref options.Beards, BeardList);
            Copy(ref options.SkinTones, SkinToneList);
            Version++;
        }

        private void Copy(ref Unity.Entities.BlobArray<AppearanceOptionBlob> options, List<ContentId> list)
        {
            list.Clear();
            for (int i = 0; i < options.Length; i++)
            {
                list.Add(options[i].Id);
            }
        }
    }
}
