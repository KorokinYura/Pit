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
    public struct Appearance : IComponentData
    {
        public BodyType Body;
        public ContentId Hair;
        public ContentId Beard;
        public ContentId Skin;
    }
}
