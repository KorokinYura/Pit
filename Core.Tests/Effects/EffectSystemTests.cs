using NUnit.Framework;
using Pit.Core.Content;
using Pit.Core.Effects;
using Pit.Core.Sim;
using Pit.Core.Stats;
using Pit.Core.Units;

namespace Pit.Core.Tests.Effects;

public class EffectSystemTests
{
    static (Unit, ContentDb) Target(int resist)
    {
        var u = new Unit
        {
            Id = 1, Team = Team.Players,
            Stats = StatBlock.Compute(new Dictionary<StatType, int> { [StatType.DebuffResist] = resist }, new StatModifier[0]),
        };
        return (u, TestContent.Create());
    }

    [Test] public void Buff_AlwaysApplies() { var (u, db) = Target(resist: 1000);
        Assert.That(EffectSystem.TryApply(u, db.Effect("battle_cry_fx"), db.Skill("battle_cry"), 9, new SimRandom(1)), Is.True); }

    [Test] public void Buff_DoesNotConsumeRandom() { var (u, db) = Target(0); var r = new SimRandom(1); var before = r.State;
        EffectSystem.TryApply(u, db.Effect("battle_cry_fx"), db.Skill("battle_cry"), 9, r);
        Assert.That(r.State, Is.EqualTo(before)); }

    [Test] public void Debuff_ResistLowersRate() {
        int Hits(int resist) { var (u, db) = Target(resist); var r = new SimRandom(5); int n = 0;
            for (int i = 0; i < 2000; i++) { u.Effects.Clear(); if (EffectSystem.TryApply(u, db.Effect("poison"), db.Skill("poison_bite"), 9, r)) n++; } return n; }
        Assert.That(Hits(0), Is.InRange(900, 1100));
        Assert.That(Hits(100), Is.InRange(400, 600));
    }

    [Test] public void Reapply_RefreshesNotStacks() { var (u, db) = Target(0); var fx = db.Effect("battle_cry_fx"); var sk = db.Skill("battle_cry");
        EffectSystem.TryApply(u, fx, sk, 1, new SimRandom(1)); u.Effects[0].RemainingTicks = 3;
        EffectSystem.TryApply(u, fx, sk, 2, new SimRandom(1));
        Assert.That(u.Effects.Count, Is.EqualTo(1)); Assert.That(u.Effects[0].RemainingTicks, Is.EqualTo(100)); Assert.That(u.Effects[0].SourceUnitId, Is.EqualTo(2)); }

    [Test] public void Poison_DamagesOncePerSecond_ThenExpires() { var (u, db) = Target(0); u.Hp = 100;
        u.Effects.Add(new ActiveEffect { EffectId = "poison", SourceUnitId = 7, RemainingTicks = 50 });
        for (int t = 1; t <= 60; t++) EffectSystem.Tick(u, db, t);
        Assert.That(u.Hp, Is.EqualTo(85)); Assert.That(u.Effects, Is.Empty); Assert.That(u.LastDamagedBy, Is.EqualTo(7)); }

    [Test] public void Modifiers_YieldsActiveEffectModifiers() { var (u, db) = Target(0);
        u.Effects.Add(new ActiveEffect { EffectId = "battle_cry_fx", SourceUnitId = 1, RemainingTicks = 10 });
        Assert.That(EffectSystem.Modifiers(u, db), Is.EquivalentTo(db.Effect("battle_cry_fx").Modifiers)); }

    [Test] public void SecondDot_AfterLethalTick_KeepsKillCredit_ButStillCountsDown() { var (u, db) = Target(0);
        db.Add(new EffectDef { Id = "bleed", IsDebuff = true, DurationTicks = 50, DamagePerSecond = 4 });
        u.Hp = 3;
        u.Effects.Add(new ActiveEffect { EffectId = "poison", SourceUnitId = 7, RemainingTicks = 50 });
        u.Effects.Add(new ActiveEffect { EffectId = "bleed", SourceUnitId = 8, RemainingTicks = 50 });
        EffectSystem.Tick(u, db, 10);
        Assert.That(u.LastDamagedBy, Is.EqualTo(7)); Assert.That(u.Hp, Is.EqualTo(0));
        Assert.That(u.Effects.Select(e => e.RemainingTicks), Is.EqualTo(new[] { 49, 49 })); }
}
