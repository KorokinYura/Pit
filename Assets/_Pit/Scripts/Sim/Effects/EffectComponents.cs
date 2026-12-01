using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// Request to put an effect on <see cref="Target"/>. A debuff lands with <see cref="ChancePermille"/> reduced by the
    /// target's DebuffResist; a buff always lands.
    /// </summary>
    public struct ApplyEffectRequest : IComponentData
    {
        public Entity Target;
        public Entity Source;
        public ContentId EffectId;
        public int ChancePermille;
    }
}
