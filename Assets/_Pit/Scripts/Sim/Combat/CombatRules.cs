using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>Singleton with combat balance values and formulas.</summary>
    public struct CombatRules : IComponentData
    {
        /// <summary>
        /// Added to a cone's reach, so that rounding never leaves out a target that SkillReach.IsInRange, which sums the same
        /// distance in another order, says is in range: a use would be refused again and again. Too small to see in play.
        /// </summary>
        private const float ReachRounding = 0.0001f;

        /// <summary>
        /// Lowest damage a hit deals when either of its damage percents (physical or magic) is above 0, however high the
        /// defenses; in hundredths (StatRules.Point), as every amount of damage, heal and health here.
        /// </summary>
        public int MinDamage;

        /// <summary>The defense, in points, against which a hit deals its attack: half of it lets twice as much through.</summary>
        public int DefenseUnit;

        /// <summary>How far a hit's damage varies, in percent either way (0 to 100); 0 means every hit deals its exact damage.</summary>
        public int DamageSpreadPercent;

        /// <summary>
        /// Ticks from the first blow of a basic attack with two weapons to the second, at an attack speed of 100, before the pair's own
        /// slowing (StatRules.CalculatePairTicks).
        /// </summary>
        public int DualWieldHitIntervalTicks;

        /// <summary>Ticks from a parry to the moment its counter starts, so that the parry is seen (CounterSystem).</summary>
        public int CounterDelayTicks;

        /// <summary>
        /// A hit of two parts, each its attack * its percent / 100 * DefenseUnit / its defense: the physical part (attack,
        /// damagePercent, defense) and the magic part (magicAttack, magicPercent, magicDefense). The sum is at least MinDamage
        /// and at most int.MaxValue; a skill without either percent deals 0. Attacks, defenses and the damage are in hundredths.
        /// </summary>
        public int CalculateDamage(int attack, int damagePercent, int defense, int magicAttack, int magicPercent, int magicDefense)
        {
            if (damagePercent <= 0 && magicPercent <= 0)
            {
                return 0;
            }

            long damage = PartOf(attack, damagePercent, defense) + PartOf(magicAttack, magicPercent, magicDefense);
            return (int)math.clamp(damage, MinDamage, int.MaxValue);
        }

        /// <summary>One part of a hit, rounded down once at the end; a defense below a point counts as one.</summary>
        private long PartOf(int attack, int percent, int defense)
        {
            // The percent's 100 and the defense's hundredths cancel out. The largest attack times the largest percent fits a
            // long, but not times the unit too.
            long scaled = math.min((long)attack * percent, long.MaxValue / DefenseUnit) * DefenseUnit;
            return scaled / math.max(StatRules.MinDefense, defense);
        }

        /// <summary>
        /// What a hit with only a part of its user's attack deals (HitOrigin.AttackShare, of StatRules.WholeAttack), rounded down
        /// and never below MinDamage.
        /// </summary>
        public int TakeShare(int damage, int attackShare)
        {
            return attackShare == StatRules.WholeAttack ? damage : (int)math.max((long)damage * attackShare / StatRules.WholeAttack, MinDamage);
        }

        /// <summary>
        /// A hit's damage varied by a random whole percent within +-DamageSpreadPercent, rounded half up, never below MinDamage
        /// and at most int.MaxValue (computed wide). A spread of 0 returns <paramref name="damage"/> without drawing from
        /// <paramref name="random"/>, so content without a spread leaves every other random sequence unchanged.
        /// </summary>
        public int ApplySpread(ref SimRandom random, int damage)
        {
            if (DamageSpreadPercent <= 0)
            {
                return damage;
            }

            return SpreadBy(damage, random.Value.NextInt(-DamageSpreadPercent, DamageSpreadPercent + 1));
        }

        /// <summary>The least that <see cref="ApplySpread"/> makes of the damage.</summary>
        public int LeastSpread(int damage)
        {
            return DamageSpreadPercent <= 0 ? damage : SpreadBy(damage, -DamageSpreadPercent);
        }

        private int SpreadBy(int damage, int percent)
        {
            long spread = ((long)damage * (100 + percent) + 50) / 100;
            return (int)math.clamp(spread, MinDamage, int.MaxValue);
        }

        /// <summary>
        /// healAmount + maxHp * healPercent / 100 + magicAttack * healMagicPercent / 100 * (100 + healDealt) / 100, at least a whole
        /// point for a skill that heals; 0 for one that doesn't. All but the percents in hundredths. The max HP is the target's, the
        /// magic attack and the HealDealt the user's.
        /// </summary>
        public int CalculateHeal(int maxHp, int healPercent, int healAmount, int magicAttack, int healMagicPercent, int healDealt)
        {
            bool heals = healPercent > 0 || healAmount > 0 || healMagicPercent > 0;
            long amount = healAmount + (long)maxHp * healPercent / 100 + (long)magicAttack * healMagicPercent * (100 + healDealt) / 10000;
            return heals ? (int)math.clamp(amount, StatRules.Point, int.MaxValue) : 0;
        }

        /// <summary>
        /// What a raised character stands up with (ReviveSystem): this percent of its max health or mana, never less than
        /// <paramref name="atLeast"/> (a point of health in its hundredths, 0 for mana).
        /// </summary>
        public int CalculateRiseShare(int maximum, int percent, int atLeast)
        {
            return (int)math.max((long)maximum * percent / 100, atLeast);
        }

        /// <summary>maxMana * manaPercent / 100 + manaAmount, at least 1 for a skill that restores mana; 0 for one that doesn't.</summary>
        public int CalculateManaRestore(int maxMana, int manaPercent, int manaAmount)
        {
            bool restores = manaPercent > 0 || manaAmount > 0;
            return restores ? (int)math.clamp((long)maxMana * manaPercent / 100 + manaAmount, 1L, int.MaxValue) : 0;
        }

        /// <summary>
        /// Whether a hit crits, for a chance in permille. 0 never crits and 1000 always does without drawing from
        /// <paramref name="random"/>, so content without crit chances leaves every other random sequence unchanged.
        /// </summary>
        public bool RollCrit(ref SimRandom random, int critChance)
        {
            return RollChance(ref random, critChance);
        }

        /// <summary>Whether a holder blocks a hit that it can block, for its BlockChance; 0 and 1000 draw nothing, as in <see cref="RollCrit"/>.</summary>
        public bool RollBlock(ref SimRandom random, int blockChance)
        {
            return RollChance(ref random, blockChance);
        }

        /// <summary>Whether a holder parries a blow that it can parry (Parry.ChancePermille); 0 and 1000 draw nothing, as in <see cref="RollCrit"/>.</summary>
        public bool RollParry(ref SimRandom random, int chancePermille)
        {
            return RollChance(ref random, chancePermille);
        }

        /// <summary>Whether a counter follows a parry (Parry.CounterPermille); 0 and 1000 draw nothing, as in <see cref="RollCrit"/>.</summary>
        public bool RollCounter(ref SimRandom random, int chancePermille)
        {
            return RollChance(ref random, chancePermille);
        }

        private bool RollChance(ref SimRandom random, int chancePermille)
        {
            return chancePermille > 0 && (chancePermille >= 1000 || random.RollPermille(chancePermille));
        }

        /// <summary>A crit's damage: the final hit (after defense) times critPower / 100, at most int.MaxValue.</summary>
        public int ApplyCrit(int damage, int critPower)
        {
            return (int)math.min((long)damage * critPower / 100, int.MaxValue);
        }

        /// <summary>
        /// A hit's damage changed by its user's DamageDealt (percent points, 0 = as it is), rounded half up, never below
        /// MinDamage and at most int.MaxValue.
        /// </summary>
        public int ApplyDamageDealt(int damage, int damageDealt)
        {
            long dealt = ((long)damage * (100 + damageDealt) + 50) / 100;
            return (int)math.clamp(dealt, MinDamage, int.MaxValue);
        }

        /// <summary>
        /// Basic attacks speed up with AttackSpeed (percent, 100 = base, never below StatRules.MinSpeedPercent);
        /// other skills keep their base cooldown.
        /// </summary>
        public int CalculateCooldownTicks(int baseCooldownTicks, bool isBasicAttack, int attackSpeed)
        {
            return isBasicAttack ? baseCooldownTicks * 100 / attackSpeed : baseCooldownTicks;
        }

        /// <summary>
        /// The speed that times an attack's swing: AttackSpeed for the basic attack (whatever its kind) and for Physical
        /// skills, CastSpeed for Magic skills.
        /// </summary>
        public int SwingSpeedOf(in StatBlock stats, bool isBasicAttack, SkillKind kind)
        {
            return isBasicAttack || kind == SkillKind.Physical ? stats.AttackSpeed : stats.CastSpeed;
        }

        /// <summary>The crit chance (x) and power (y) of an attack: the basic attack pair, else the pair of the skill's kind.</summary>
        public int2 CritOf(in StatBlock stats, bool isBasicAttack, SkillKind kind)
        {
            if (isBasicAttack)
            {
                return new int2(stats.BasicCritChance, stats.BasicCritPower);
            }

            return kind == SkillKind.Magic
                ? new int2(stats.MagicCritChance, stats.MagicCritPower)
                : new int2(stats.PhysicalCritChance, stats.PhysicalCritPower);
        }

        /// <summary>
        /// How far a skill used at <paramref name="level"/> (SkillLevels.LevelOfUse, Swing.Level; 1 for an enemy and a basic
        /// attack) reaches in this user's hands: from its MinRange to the level's Range, for a shot with the user's ShotRange
        /// (tenths of a tile) on top; with a clear line for a skill that needs one, and for a charge with a clear way for its body.
        /// </summary>
        public SkillReach ReachOf(ref SkillBlob skill, int level, in StatBlock userStats)
        {
            float range = skill.AtLevel(level).Range + (skill.IsShot ? userStats.ShotRange / 10f : 0f);
            return new SkillReach(range, skill.MinRange, needsLine: skill.NeedsLine || skill.IsCharge, isBodyWide: skill.IsCharge);
        }

        /// <summary>
        /// Ticks until a charge gives up: twice those its way takes as the target stands at the start, and at least 2.
        /// </summary>
        /// <param name="distance">From the user's edge to the target's.</param>
        /// <param name="chargeSpeed">Tiles a second, above 0.</param>
        /// <param name="deltaTime">The length of a tick, in seconds.</param>
        public int CalculateChargeTicks(float distance, float chargeSpeed, float deltaTime)
        {
            return math.max(2, 2 * (int)math.ceil(distance / (chargeSpeed * deltaTime)));
        }

        /// <summary>
        /// The ground a cone skill of this user hits at <paramref name="level"/> when it points along
        /// <paramref name="direction"/> (a unit vector): from the user's center to the skill's reach past its body's edge.
        /// </summary>
        public ConeArea ConeOf(ref SkillBlob skill, int level, in UnitBody user, float2 direction, in StatBlock userStats)
        {
            float reach = user.Radius + ReachOf(ref skill, level, userStats).Range + ReachRounding;
            return new ConeArea(user.Position, direction, reach, math.radians(0.5f * skill.ConeAngle));
        }

        /// <summary>
        /// Ticks from a swing's start to its impact: baseImpactTicks * 100 / speedPercent (the matching speed, percent,
        /// 100 = base, never below StatRules.MinSpeedPercent), never below 1; a base of 0 stays 0 (lands in the start tick).
        /// </summary>
        public int CalculateImpactTicks(int baseImpactTicks, int speedPercent)
        {
            return baseImpactTicks == 0 ? 0 : math.max(1, baseImpactTicks * 100 / speedPercent);
        }

        /// <summary>
        /// Ticks from one hit of a use to its next: baseIntervalTicks scaled as an impact's ticks are, never below 1, so two
        /// hits never land in one tick.
        /// </summary>
        public int CalculateHitInterval(int baseIntervalTicks, int speedPercent)
        {
            return math.max(1, CalculateImpactTicks(baseIntervalTicks, speedPercent));
        }
    }
}
