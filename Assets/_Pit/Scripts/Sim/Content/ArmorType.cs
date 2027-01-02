using System;

namespace Pit.Sim.Content
{
    /// <summary>
    /// An armor piece's type (Yura, 2026-12-20): only the helmet, the armor, the gloves and the boots carry one. Flags so
    /// that a skill can need any of several; an item holds at most one (gloves and boots without one go with
    /// any armor). Values are saved in assets: never renumbered. Append only; add a new value to
    /// ContentBlobBuilder.KnownArmorTypes (its known bits, highest Heavy), which the item and skill checks share.
    /// </summary>
    [Flags]
    public enum ArmorType
    {
        None = 0,
        Robe = 1,
        Light = 2,
        Heavy = 4,
    }
}
