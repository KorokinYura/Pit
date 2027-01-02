namespace Pit.Sim.Stats
{
    /// <summary>
    /// MaxHp, Attack, Defense, MagicAttack, MagicDefense and BlockDefense are whole points in base stats and modifiers and hundredths of a
    /// point in FinalStats; the others have one unit everywhere but for the regenerations.
    /// </summary>
    public enum StatType
    {
        MaxHp = 0,
        Attack = 10,
        /// <summary>Divides the physical part of the hits it takes (CombatRules.CalculateDamage).</summary>
        Defense = 20,
        DebuffResist = 30,
        AttackSpeed = 40,
        MoveSpeed = 50,
        /// <summary>Crit chance of the basic attack, in permille (50 = 5%).</summary>
        BasicCritChance = 60,
        /// <summary>Damage of a basic attack crit, in percent of a normal hit (200 = double).</summary>
        BasicCritPower = 70,
        PhysicalCritChance = 80,
        PhysicalCritPower = 90,
        MagicCritChance = 100,
        MagicCritPower = 110,
        /// <summary>Percent, 100 = base; shortens a skill's cast (hit timing).</summary>
        CastSpeed = 120,
        /// <summary>Scales a skill's magic part (SkillLevelBlob.MagicDamagePercent), as Attack its physical part.</summary>
        MagicAttack = 130,
        /// <summary>Divides the magic part of the hits it takes, as Defense the physical part.</summary>
        MagicDefense = 140,
        /// <summary>The most mana a character can have; an enemy has no mana.</summary>
        MaxMana = 150,
        /// <summary>
        /// Health regained at every regeneration step (RegenRules.IntervalTicks). In FinalStats it is in hundredths of a point;
        /// a modifier's Flat is in whole points.
        /// </summary>
        HpRegen = 160,
        /// <summary>Mana regained at every regeneration step, in the units of <see cref="HpRegen"/>.</summary>
        ManaRegen = 170,
        /// <summary>Added to the range of every skill that flies (CombatRules.ReachOf), in tenths of a tile; from modifiers only.</summary>
        ShotRange = 180,
        /// <summary>
        /// Percent points added to the final damage of every hit it deals (CombatRules.ApplyDamageDealt): -50 is half of it. Its
        /// damage over time stays as it is. From modifiers only.
        /// </summary>
        DamageDealt = 190,
        /// <summary>
        /// Percent (0…100, <see cref="StatRules.MaxResistance"/>) taken off the time of every control and debuff that lands on the
        /// unit and off the way it is knocked back (EffectRules); at 100 none lands. DebuffResist is the chance instead.
        /// </summary>
        Resistance = 200,
        /// <summary>
        /// Percent of the magic attack that a basic attack which flies (a bow's own shot) carries as its magic part, on top of
        /// the skill's own MagicDamagePercent (SkillHits.Request). Comes from modifiers only (UnitContentChecks).
        /// </summary>
        ShotMagic = 210,
        /// <summary>
        /// The first of the six base stats of a character (<see cref="BaseStatBlock"/>): only modifiers name them, a
        /// <see cref="StatBlock"/> holds none, and nothing changes one on an enemy, which has none
        /// (EffectContentBuilder.RejectBaseStatsOnEnemies). What each multiplies: StatRules.
        /// </summary>
        Strength = 220,
        Dexterity = 230,
        Vitality = 240,
        Intelligence = 250,
        Wisdom = 260,
        Willpower = 270,
        /// <summary>
        /// Percent points added to the part of its heals that comes from its magic attack, those of an effect it lands too
        /// (CombatRules.CalculateHeal, EffectRules.CalculateHitDamage): a share of health or a number of points stays as it is.
        /// From modifiers only.
        /// </summary>
        HealDealt = 280,
        /// <summary>
        /// The chance that a hit which can be blocked is (SkillHits.Request), in permille and whole points, at most
        /// <see cref="StatRules.MaxBlockChance"/>. It means nothing without a <see cref="BlockDefense"/>, which only a shield gives.
        /// </summary>
        BlockChance = 290,
        /// <summary>Joins <see cref="Defense"/> against the physical part of a hit that is blocked, and no other.</summary>
        BlockDefense = 300,
    }
}
