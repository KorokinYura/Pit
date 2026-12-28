using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// A shot of an effect that launches them (EffectBlob.LaunchedSkillId) which has left its holder and is not back yet;
    /// one with no entry waits over the holder. EffectLaunchSystem adds it at the launch and drops it once the shot is back or
    /// the effect is gone, so a use that starts the effect anew brings none back early. On characters' units alone
    /// (UnitFactory), so it leaves with the unit; not saved.
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct AwayShot : IBufferElementData
    {
        public ContentId EffectId;
        /// <summary>Which of the effect's shots it is, from 0, in the order they fly.</summary>
        public int Place;
        public uint LaunchTick;
        /// <summary>The tick it is back in and may leave again.</summary>
        public uint BackTick;
    }
}
