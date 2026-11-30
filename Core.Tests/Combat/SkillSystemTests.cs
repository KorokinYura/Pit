using NUnit.Framework;
using Pit.Core.Characters;
using Pit.Core.Combat;
using Pit.Core.Content;
using Pit.Core.Grid;
using Pit.Core.Sim;
using Pit.Core.Units;

namespace Pit.Core.Tests.Combat;

public class SkillSystemTests
{
    static SkillDef Slash => TestContent.Create().Skill("slash");

    static Unit Warrior(ContentDb db, int id, GridPos pos, int? group = null)
    {
        var stats = Leveling.ComputeStats(db.Class("warrior"), 1, new Pit.Core.Stats.StatModifier[0]);
        return new Unit { Id = id, Team = Team.Players, Pos = pos, GroupId = group, Stats = stats, Hp = stats.Get(Pit.Core.Stats.StatType.MaxHp) };
    }

    static (Unit, Unit, ContentDb) Duel(int distance)
    {
        var db = TestContent.Create();
        var w = Warrior(db, 1, new GridPos(0, 0));
        var def = db.Enemy("rat");
        var stats = Pit.Core.Stats.StatBlock.Compute(def.Stats, new Pit.Core.Stats.StatModifier[0]);
        var rat = new Unit { Id = 2, Team = Team.Enemies, Pos = new GridPos(distance, 0), Enemy = def, Stats = stats, Hp = stats.Get(Pit.Core.Stats.StatType.MaxHp) };
        return (w, rat, db);
    }

    static (Unit, Unit, Unit, ContentDb) ThreeWarriors()
    {
        var db = TestContent.Create();
        return (Warrior(db, 1, new GridPos(0, 0), 1), Warrior(db, 2, new GridPos(1, 0), 1), Warrior(db, 3, new GridPos(2, 0), 2), db);
    }

    [Test] public void Damage_FloorsAtOne() => Assert.That(CombatRules.Damage(5, 100, 50), Is.EqualTo(1));
    [Test] public void Damage_Percent() => Assert.That(CombatRules.Damage(20, 50, 4), Is.EqualTo(6));
    [Test] public void Damage_ZeroPercent_IsZero() => Assert.That(CombatRules.Damage(20, 0, 4), Is.EqualTo(0));
    [Test] public void AttackSpeed_ShortensBasicCooldown() => Assert.That(CombatRules.CooldownTicks(Slash, true, 200), Is.EqualTo(5));
    [Test] public void AttackSpeed_IgnoredForNonBasic() => Assert.That(CombatRules.CooldownTicks(Slash, false, 200), Is.EqualTo(10));
    [Test] public void MoveInterval() { Assert.That(CombatRules.MoveIntervalTicks(100), Is.EqualTo(4)); Assert.That(CombatRules.MoveIntervalTicks(10000), Is.EqualTo(1)); }

    [Test] public void Slash_HitsAdjacentEnemy() { var (w, rat, db) = Duel(distance: 1);
        Assert.That(SkillSystem.TryUse(w, db.Skill("slash"), rat, new[] { w }, db, new SimRandom(1), 0, true), Is.EqualTo(SkillUseResult.Used));
        Assert.That(rat.Hp, Is.EqualTo(30 - 12)); Assert.That(rat.LastDamagedBy, Is.EqualTo(w.Id)); }

    [Test] public void OutOfRange() { var (w, rat, db) = Duel(distance: 2);
        Assert.That(SkillSystem.TryUse(w, db.Skill("slash"), rat, new[] { w }, db, new SimRandom(1), 0, true), Is.EqualTo(SkillUseResult.OutOfRange)); }

    [Test] public void Cooldown_Blocks() { var (w, rat, db) = Duel(1); var s = db.Skill("slash");
        SkillSystem.TryUse(w, s, rat, new[] { w }, db, new SimRandom(1), 0, true);
        Assert.That(SkillSystem.TryUse(w, s, rat, new[] { w }, db, new SimRandom(1), 9, true), Is.EqualTo(SkillUseResult.OnCooldown));
        Assert.That(SkillSystem.TryUse(w, s, rat, new[] { w }, db, new SimRandom(1), 10, true), Is.EqualTo(SkillUseResult.Used)); }

    [Test] public void GroupBuff_OnlySameGroup() { var (w1, w2, w3, db) = ThreeWarriors();
        SkillSystem.TryUse(w1, db.Skill("battle_cry"), null, new[] { w1, w2, w3 }, db, new SimRandom(1), 0, false);
        Assert.That(w2.Effects.Select(e => e.EffectId), Does.Contain("battle_cry_fx")); Assert.That(w3.Effects, Is.Empty);
        Assert.That(w1.Effects.Select(e => e.EffectId), Does.Contain("battle_cry_fx")); }

    [Test] public void GroupBuff_NoGroup_OnlyUser() { var (w1, w2, _, db) = ThreeWarriors(); w1.GroupId = null; w2.GroupId = null;
        SkillSystem.TryUse(w1, db.Skill("battle_cry"), null, new[] { w1, w2 }, db, new SimRandom(1), 0, false);
        Assert.That(w1.Effects, Is.Not.Empty); Assert.That(w2.Effects, Is.Empty); }

    [Test] public void DeadTarget_Invalid() { var (w, rat, db) = Duel(1); rat.Hp = 0;
        Assert.That(SkillSystem.TryUse(w, db.Skill("slash"), rat, new[] { w }, db, new SimRandom(1), 0, true), Is.EqualTo(SkillUseResult.InvalidTarget)); }

    [Test] public void SameTeamTarget_InvalidForEnemySkill() { var (w1, w2, _, db) = ThreeWarriors();
        Assert.That(SkillSystem.TryUse(w1, db.Skill("slash"), w2, new[] { w1, w2 }, db, new SimRandom(1), 0, true), Is.EqualTo(SkillUseResult.InvalidTarget)); }

    [Test] public void FailedUse_DoesNotStartCooldown() { var (w, rat, db) = Duel(2);
        SkillSystem.TryUse(w, db.Skill("slash"), rat, new[] { w }, db, new SimRandom(1), 0, true);
        Assert.That(w.ReadyAtTick, Is.Empty); }

    [TestCase(SkillTarget.Self)]
    [TestCase(SkillTarget.Ally)]
    [TestCase(SkillTarget.Group)]
    public void NonEnemySkill_DealsNoDamage(SkillTarget target) { var (w1, w2, _, db) = ThreeWarriors();
        var skill = new SkillDef { Id = "odd", Target = target, Range = 1, CooldownTicks = 10, DamagePercent = 100 };
        Assert.That(SkillSystem.TryUse(w1, skill, w2, new[] { w1, w2 }, db, new SimRandom(1), 0, false), Is.EqualTo(SkillUseResult.Used));
        Assert.That(w1.Hp, Is.EqualTo(w1.Stats.Get(Pit.Core.Stats.StatType.MaxHp)));
        Assert.That(w2.Hp, Is.EqualTo(w2.Stats.Get(Pit.Core.Stats.StatType.MaxHp))); }
}
