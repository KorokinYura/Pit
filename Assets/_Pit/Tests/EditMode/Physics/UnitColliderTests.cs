using NUnit.Framework;
using Pit.Sim.Physics;
using Unity.Entities;
using Unity.Physics;

namespace Pit.Tests.Physics
{
    /// <summary>What a unit's body bumps into, as it usually is and on its charge (Plan 06 M8), and the shared colliders that say it.</summary>
    public sealed class UnitColliderTests
    {
        private readonly CollisionFilter _wall = default(CollisionLayers).ForStatic(CollisionLayers.Wall);
        private readonly CollisionFilter _water = default(CollisionLayers).ForStatic(CollisionLayers.Water);

        [Test]
        public void ForUnit_CollidesWithWallsWaterAndUnits([Values] TeamKind team)
        {
            var unit = default(CollisionLayers).ForUnit(team, passesUnits: false);

            Assert.That(CollisionFilter.IsCollisionEnabled(unit, _wall), Is.True);
            Assert.That(CollisionFilter.IsCollisionEnabled(unit, _water), Is.True);
            Assert.That(CollisionFilter.IsCollisionEnabled(unit, default(CollisionLayers).ForUnit(TeamKind.Players, passesUnits: false)), Is.True);
            Assert.That(CollisionFilter.IsCollisionEnabled(unit, default(CollisionLayers).ForUnit(TeamKind.Enemies, passesUnits: false)), Is.True);
        }

        /// <summary>Whoever looks for units still finds it: it stays on its team's layer.</summary>
        [Test]
        public void ForUnit_PassesUnits_StoppedByWallAndWater_FoundByQueries([Values] TeamKind team)
        {
            var layers = default(CollisionLayers);
            var runner = layers.ForUnit(team, passesUnits: true);

            Assert.That(CollisionFilter.IsCollisionEnabled(runner, _wall), Is.True);
            Assert.That(CollisionFilter.IsCollisionEnabled(runner, _water), Is.True);
            foreach (var other in new[] { TeamKind.Players, TeamKind.Enemies })
            {
                Assert.That(CollisionFilter.IsCollisionEnabled(runner, layers.ForUnit(other, passesUnits: false)), Is.False, other.ToString());
                Assert.That(CollisionFilter.IsCollisionEnabled(runner, layers.ForUnit(other, passesUnits: true)), Is.False, other.ToString());
            }

            uint own = team == TeamKind.Players ? CollisionLayers.Player : CollisionLayers.Enemy;
            Assert.That(CollisionFilter.IsCollisionEnabled(layers.ForQuery(own), runner), Is.True);
            Assert.That(CollisionFilter.IsCollisionEnabled(layers.ForQuery(layers.OpponentsOf(team)), runner), Is.False);
        }

        [Test]
        public void GetUnitSphere_SharedPerRadiusTeamAndFilter()
        {
            using var world = new World("Colliders");
            var library = world.EntityManager.CreateEntity();
            var editor = new ColliderLibraryEditor(world.EntityManager.AddBuffer<ColliderLibraryEntry>(library));
            try
            {
                foreach (var team in new[] { TeamKind.Players, TeamKind.Enemies })
                {
                    foreach (bool passesUnits in new[] { false, true })
                    {
                        var sphere = editor.GetUnitSphere(0.3f, team, passesUnits);

                        Assert.That(sphere.Value.GetCollisionFilter(), Is.EqualTo(default(CollisionLayers).ForUnit(team, passesUnits)), $"{team}, passes units: {passesUnits}");
                        Assert.That(editor.GetUnitSphere(0.3f, team, passesUnits) == sphere, Is.True, "shared");
                    }
                }

                editor.GetUnitSphere(0.4f, TeamKind.Players, passesUnits: true);
                Assert.That(world.EntityManager.GetBuffer<ColliderLibraryEntry>(library).Length, Is.EqualTo(5), "one for each");
            }
            finally
            {
                foreach (var entry in world.EntityManager.GetBuffer<ColliderLibraryEntry>(library).ToNativeArray(Unity.Collections.Allocator.Temp))
                {
                    entry.Collider.Dispose();
                }
            }
        }
    }
}
