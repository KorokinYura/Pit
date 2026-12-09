using System;
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>The body a character's gear and hair are drawn over; both share one rig (Yura, 2026-12-08).</summary>
    public enum BodyType : byte
    {
        Male = 0,
        Female = 1,
    }

    /// <summary>
    /// A character's look: options of the content's AppearanceOptions. <see cref="Beard"/> is none (default) for no beard,
    /// and always none on a female body. No rule reads it; presentation draws it (New look Task 8b).
    /// </summary>
    public struct Appearance : IComponentData, IEquatable<Appearance>
    {
        public BodyType Body;
        public ContentId Hair;
        public ContentId Beard;
        public ContentId Skin;

        /// <summary>Field by field, without boxing (presentation compares the look a view was drawn with).</summary>
        public bool Equals(Appearance other)
        {
            return Body == other.Body && Hair == other.Hair && Beard == other.Beard && Skin == other.Skin;
        }

        public override bool Equals(object obj)
        {
            return obj is Appearance other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine((int)Body, Hair.Value, Beard.Value, Skin.Value);
        }
    }
}
