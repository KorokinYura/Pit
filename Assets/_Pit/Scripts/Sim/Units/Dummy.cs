using Unity.Entities;

namespace Pit.Sim.Units
{
    /// <summary>
    /// A training dummy (EnemyBlob.IsDummy): an enemy that never decides, moves or dies. Its hits are told (HitEvent) and take no
    /// health. Nobody goes for it by itself, nor counts it as an enemy near; a player's order and a skill that strikes an area hit it. Units walk through
    /// it (its collider passes them): a body that nothing moves would hold up whoever walks straight at it.
    /// </summary>
    public struct Dummy : IComponentData
    {
    }
}
