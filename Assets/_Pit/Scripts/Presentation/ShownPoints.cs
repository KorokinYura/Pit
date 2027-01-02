using Pit.Sim.Stats;
using Unity.Mathematics;

namespace Pit.Presentation
{
    /// <summary>
    /// The one place where the simulation's hundredths of a point (StatRules.Point) become the whole points the player sees:
    /// the readers call it, so what they hand on is in whole points. <c>default(ShownPoints)</c> is enough to call it.
    /// </summary>
    public readonly struct ShownPoints
    {
        /// <summary>Health and its maximum, rounded up: who is alive never shows 0.</summary>
        public int Health(int hundredths)
        {
            return (int)math.ceil(hundredths / (double)StatRules.Point);
        }

        /// <summary>A hit, a heal or a stat, to the nearest point, a half up.</summary>
        public int Amount(int hundredths)
        {
            return (int)math.floor(hundredths / (double)StatRules.Point + 0.5);
        }

        /// <summary>Final stats as they are shown: MaxHp as <see cref="Health"/>, so it is the number beside the health, attacks and defenses as amounts.</summary>
        public StatBlock Stats(StatBlock final)
        {
            final.MaxHp = Health(final.MaxHp);
            final.Attack = Amount(final.Attack);
            final.MagicAttack = Amount(final.MagicAttack);
            final.Defense = Amount(final.Defense);
            final.MagicDefense = Amount(final.MagicDefense);
            final.BlockDefense = Amount(final.BlockDefense);
            return final;
        }
    }
}
