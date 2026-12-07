using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Effects
{
    public sealed class ForgetDeadSourcesSystemTests
    {
        private const string BattleCry = "battle_cry_fx";
        private const string Poison = "poison";

        [Test]
        public void ForgetDeadSources_ClearsOnlyTheVictimsEffects()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.DisableDecisions();
            var victim = sim.SpawnEnemy("rat", "field", new float2(3.5f, 5.5f));
            var living = sim.SpawnEnemy("rat", "field", new float2(4.5f, 5.5f));
            var target = sim.SpawnEnemy("rat", "field", new float2(5.5f, 5.5f));
            AddEffect(sim, target, Poison, victim);
            AddEffect(sim, target, BattleCry, living);
            AddEffect(sim, living, Poison, victim);

            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new DamageRequest { Target = victim, Amount = 1000 });
            sim.Tick();

            Assert.That(sim.EntityManager.Exists(victim), Is.False, "precondition: the source died");
            var targetEffects = sim.EntityManager.GetBuffer<ActiveEffect>(target);
            Assert.That(targetEffects[0].Source, Is.EqualTo(Entity.Null));
            Assert.That(targetEffects[1].Source, Is.EqualTo(living), "a living source keeps its effects");
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(living)[0].Source, Is.EqualTo(Entity.Null));
        }

        private void AddEffect(SimTestWorld sim, Entity target, string effectKey, Entity source)
        {
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(effectKey), Source = source, RemainingTicks = 50 });
        }
    }
}
