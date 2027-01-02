using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Stats;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Health, damage and stats in whole points, as the tests write them, against the simulation's hundredths. A read that
    /// would lose a fraction fails: such a test compares the hundredths themselves.
    /// </summary>
    public static class PointReads
    {
        /// <summary>Points as the simulation keeps them.</summary>
        public static int Hundredths(int points)
        {
            return checked(points * StatRules.Point);
        }

        public static int WholePoints(int hundredths)
        {
            if (hundredths % StatRules.Point != 0)
            {
                throw new AssertionException($"{hundredths} hundredths are no whole points; compare the hundredths.");
            }

            return hundredths / StatRules.Point;
        }

        public static void SetHealth(this EntityManager entityManager, Entity unit, int points)
        {
            entityManager.SetComponentData(unit, new Health { Current = Hundredths(points) });
        }

        public static int HealthOf(this EntityManager entityManager, Entity unit)
        {
            return WholePoints(entityManager.GetComponentData<Health>(unit).Current);
        }

        /// <summary>The unit's health as it is kept, for a test that compares it with an earlier one or counts a fraction.</summary>
        public static int HealthInHundredths(this EntityManager entityManager, Entity unit)
        {
            return entityManager.GetComponentData<Health>(unit).Current;
        }

        public static int MaxHealthOf(this EntityManager entityManager, Entity unit)
        {
            return WholePoints(entityManager.GetComponentData<FinalStats>(unit).Value.MaxHp);
        }

        /// <summary>The unit's final stats, health, attacks and defenses in points like the others.</summary>
        public static StatBlock StatsInPoints(this EntityManager entityManager, Entity unit)
        {
            return entityManager.GetComponentData<FinalStats>(unit).Value.InPoints();
        }

        /// <summary>Final stats with health, attacks and defenses in points like the others.</summary>
        public static StatBlock InPoints(this StatBlock final)
        {
            final.MaxHp = WholePoints(final.MaxHp);
            final.Attack = WholePoints(final.Attack);
            final.Defense = WholePoints(final.Defense);
            final.MagicAttack = WholePoints(final.MagicAttack);
            final.MagicDefense = WholePoints(final.MagicDefense);
            final.BlockDefense = WholePoints(final.BlockDefense);
            return final;
        }

        public static int Points(this HitEvent hit)
        {
            return WholePoints(hit.Amount);
        }

        public static int Points(this HealEvent heal)
        {
            return WholePoints(heal.Amount);
        }

        public static int Points(this DamageRequest damage)
        {
            return WholePoints(damage.Amount);
        }

        public static int Points(this HealRequest heal)
        {
            return WholePoints(heal.Amount);
        }
    }
}
