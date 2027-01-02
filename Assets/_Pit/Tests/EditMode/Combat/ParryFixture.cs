using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// What the tests of the parry and of its counter share: a warrior with two swords in the middle of the arena who knows
    /// Parry, with the chances the test gives it. Its slash has 4 ticks to the impact and a cooldown of 10, which a pair makes 5
    /// and 12; the rats stand still and bite at once.
    /// </summary>
    public abstract class ParryFixture : AreaHitFixture
    {
        protected const string Slash = "slash";
        protected const string Bite = "bite";
        protected const string Whirlwind = "whirlwind";
        protected const string Sword = "iron_sword";
        protected const string Shield = "wooden_shield";
        protected const int MainHand = 0;
        protected const int OffHand = 1;
        protected const int Always = Parry.MaxPermille;
        /// <summary>A chance that has to be rolled.</summary>
        protected const int Half = 500;

        /// <summary>The area, stun, push and shoot skills, and a Parry of these chances.</summary>
        protected ContentDefinitions ParryContent(int chance = Always, int counter = 0)
        {
            var content = new ShootContent().Add(new PushContent().Add(new StunContent().Add(AreaSkills())));
            Skill(content, Slash).ImpactTicks = 4;
            var parry = Skill(content, TestContent.Parry);
            (parry.ParryChancePermille, parry.CounterChancePermille) = (chance, counter);
            return content;
        }

        protected Entity Swordsman(SimTestWorld sim, bool knowsParry = true)
        {
            var hero = Hero(sim);
            Hold(sim, hero, Sword, Sword);
            if (knowsParry)
            {
                sim.SetKnownLevel(hero, TestContent.Parry, 1);
            }

            sim.Tick();
            return hero;
        }

        /// <summary>Puts these into the hands, null for nothing; it counts from the end of the next tick.</summary>
        protected void Hold(SimTestWorld sim, Entity hero, string? mainHand, string? offHand)
        {
            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(hero);
            (equipment[MainHand], equipment[OffHand]) = (new EquipmentSlot { Kind = equipment[MainHand].Kind }, new EquipmentSlot { Kind = equipment[OffHand].Kind });
            if (mainHand != null)
            {
                sim.Equip(hero, mainHand, MainHand);
            }

            if (offHand != null)
            {
                sim.Equip(hero, offHand, OffHand);
            }

            sim.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
        }

        /// <summary>The hits of this tick and of so many after it.</summary>
        protected HitEvent[] HitsOver(SimTestWorld sim, int ticks)
        {
            var hits = new List<HitEvent>(Hits(sim));
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                hits.AddRange(Hits(sim));
            }

            return hits.ToArray();
        }

        protected bool IsSwinging(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<Swing>(unit);
        }

        protected uint ReadyTick(SimTestWorld sim, Entity unit, string skill = Slash)
        {
            return new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(unit)).GetReadyTick(new ContentId(skill));
        }

        protected uint RandomOf(SimTestWorld sim)
        {
            return sim.GetSingleton<SimRandom>().Value.state;
        }
    }
}
