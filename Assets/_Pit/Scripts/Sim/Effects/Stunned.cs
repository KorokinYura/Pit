using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// On a unit that holds a stun (EffectBlob.IsStun): it neither moves, uses anything nor picks loot up. Enabled by
    /// ApplyEffectSystem when a stun lands and disabled by EffectTickSystem when the unit's last one runs out; nothing else
    /// writes it, so who asks needn't walk the unit's effects.
    /// </summary>
    public struct Stunned : IComponentData, IEnableableComponent
    {
    }
}
