using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Combat;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Effects
{
    /// <summary>What the tests of control and of the resistance share (Plan 06 M8): the content, and a debuff put on a unit by its request.</summary>
    public abstract class ControlFixture : AreaHitFixture
    {
        protected const string Stun = StunContent.Stunned;
        protected const int StunTicks = StunContent.StunnedTicks;
        protected const string Daze = StunContent.Dazed;
        protected const int DazeTicks = StunContent.DazedTicks;

        /// <summary>The test content with the stuns, and rats and warriors no test kills but by a blow of its own.</summary>
        protected ContentDefinitions StunningContent()
        {
            var content = new StunContent().Add(new TestContent().Create());
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 100_000;
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = 100_000;
            return content;
        }

        /// <summary>Requests an effect for the next tick, as a hit of a unit with 10 attack would.</summary>
        protected void Request(SimTestWorld sim, Entity target, string effect, Entity source = default, int level = 1, int chancePermille = 1000)
        {
            sim.Queue(new ApplyEffectRequest { Target = target, Source = source, EffectId = new ContentId(effect), ChancePermille = chancePermille, Level = level, PowerPercent = 100, Attack = PointReads.Hundredths(StunContent.VenomAttack) });
        }

        /// <summary>The effect lands on the unit in the tick this runs.</summary>
        protected void Land(SimTestWorld sim, Entity target, string effect, Entity source = default, int level = 1)
        {
            Request(sim, target, effect, source, level);
            sim.Tick();
        }

        /// <summary>Gives the unit this much more resistance, in its final stats when this returns.</summary>
        protected void Resist(SimTestWorld sim, Entity unit, int resistance)
        {
            sim.AddModifier(unit, StatType.Resistance, resistance);
            sim.Tick();
        }

        protected bool IsStunned(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<Stunned>(unit);
        }

        protected bool IsSwinging(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<Swing>(unit);
        }

        protected ActiveEffect[] EffectsOn(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray();
        }

        protected ActiveEffect EffectOn(SimTestWorld sim, Entity unit, string effect)
        {
            return EffectsOn(sim, unit).Single(held => held.EffectId == new ContentId(effect));
        }

        protected uint RandomState(SimTestWorld sim)
        {
            return sim.GetSingleton<SimRandom>().Value.state;
        }
    }
}
