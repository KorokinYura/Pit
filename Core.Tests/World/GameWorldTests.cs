using NUnit.Framework;
using Pit.Core.Characters;
using Pit.Core.Effects;
using Pit.Core.Grid;
using Pit.Core.Units;
using Pit.Core.World;

namespace Pit.Core.Tests.World;

public class GameWorldTests
{
    static GameWorld World() => new GameWorld(TestContent.Create(), 123);
    static Group Solo(GameWorld w, out Character c) { c = w.Hire("solo", "warrior"); return w.CreateGroup(new[] { c.Id }); }
    static int RunUntilFirstKill(GameWorld w)
    {
        var map = w.Roster.Select(c => (unit: w.FindUnit(c.Id)?.Id, id: c.Id)).Where(t => t.unit != null).ToDictionary(t => t.unit!.Value, t => t.id);
        for (int i = 0; i < 2000; i++)
        {
            w.Advance();
            foreach (var e in w.LastTickEvents)
                if (e is UnitKilled k && k.EnemyId != null) return map[k.KillerUnitId];
        }
        throw new InvalidOperationException("no kill");
    }

    [Test] public void Hire_FillsSkillBar() { var w = World(); var c = w.Hire("a", "warrior");
        Assert.That(c.SkillBar.SkillAt(0), Is.EqualTo("slash")); Assert.That(c.SkillBar.IsLooped(0), Is.True);
        Assert.That(c.SkillBar.SkillAt(1), Is.EqualTo("battle_cry")); Assert.That(c.SkillBar.IsLooped(1), Is.False);
        Assert.That(c.SkillBar.SkillAt(2), Is.Null); }
    [Test] public void ActiveLimit_Enforced() { var w = World(); var ids = Enumerable.Range(0,5).Select(i => w.Hire($"c{i}", "warrior").Id).ToList();
        w.CreateGroup(ids.Take(3)); Assert.That(() => w.CreateGroup(ids.Skip(3)), Throws.InvalidOperationException); }
    [Test] public void CharacterInTwoGroups_Rejected() { var w = World(); var a = w.Hire("a","warrior").Id; w.CreateGroup(new[]{a});
        Assert.That(() => w.CreateGroup(new[]{a}), Throws.InvalidOperationException); }
    [Test] public void KillGivesGoldAndXp() { var w = World(); var g = Solo(w, out var c); w.SendGroup(g.Id, "field");
        for (int i = 0; i < 600; i++) w.Advance();
        Assert.That(w.Gold, Is.GreaterThan(0)); Assert.That(c.Xp + (c.Level - 1) * 100, Is.GreaterThan(0)); }
    [Test] public void XpSplitEqually() { var w = World(); var a = w.Hire("a","warrior"); var b = w.Hire("b","warrior");
        var g = w.CreateGroup(new[]{a.Id, b.Id}); w.SendGroup(g.Id, "field");
        RunUntilFirstKill(w); Assert.That(a.Xp + b.Xp, Is.EqualTo(20)); Assert.That(a.Xp, Is.EqualTo(10)); }
    [Test] public void TwoGroupsSameLocation_XpOnlyToKillersGroup() { var w = World();
        var g1 = Solo(w, out var c1); var g2 = Solo(w, out var c2); w.SendGroup(g1.Id, "field"); w.SendGroup(g2.Id, "field");
        var killer = RunUntilFirstKill(w);
        var other = killer == c1.Id ? c2 : c1; Assert.That(other.Xp, Is.EqualTo(0)); }
    [Test] public void AllMembersDie_GroupEmptied_LocationKeepsTicking() { var w = World(); var g = Solo(w, out var c);
        w.SendGroup(g.Id, "cellar"); w.FindUnit(c.Id)!.Hp = 1;
        for (int i = 0; i < 300 && g.CharacterIds.Count > 0; i++) w.Advance();
        Assert.That(g.CharacterIds, Is.Empty); Assert.That(g.LocationId, Is.Null); Assert.That(w.Roster, Does.Contain(c));
        Assert.DoesNotThrow(() => { for (int i = 0; i < 100; i++) w.Advance(); }); }
    [Test] public void DotKill_CreditsEffectSource() {
        var w = World(); var g = Solo(w, out var c); w.SendGroup(g.Id, "field"); w.Advance();
        var rat = w.GetLocation("field")!.Units.First(u => u.Enemy != null); var me = w.FindUnit(c.Id)!;
        rat.Hp = 1; rat.Effects.Add(new ActiveEffect { EffectId = "poison", SourceUnitId = me.Id, RemainingTicks = 50 });
        for (int i = 0; i < 20; i++) w.Advance();
        Assert.That(c.Xp + (c.Level - 1) * 100, Is.GreaterThanOrEqualTo(20)); }
    [Test] public void KillerDiesSameTick_SurvivorGetsXp() { var w = World(); var a = w.Hire("a","warrior"); var b = w.Hire("b","warrior");
        var g = w.CreateGroup(new[]{a.Id, b.Id}); w.SendGroup(g.Id, "field"); w.Advance();
        var rat = w.GetLocation("field")!.Units.First(u => u.Enemy != null); var ua = w.FindUnit(a.Id)!;
        rat.Hp = 0; rat.LastDamagedBy = ua.Id; ua.Hp = 0; w.Advance();
        Assert.That(w.LastTickEvents.OfType<UnitKilled>().First().VictimCharacterId, Is.EqualTo(a.Id));
        Assert.That(b.Xp, Is.EqualTo(20)); Assert.That(a.Xp, Is.EqualTo(0)); Assert.That(w.Gold, Is.GreaterThan(0)); }
    [Test] public void Recall_RemovesUnits_KeepsGroup() { var w = World(); var g = Solo(w, out var c); w.SendGroup(g.Id, "field");
        w.RecallGroup(g.Id); Assert.That(w.FindUnit(c.Id), Is.Null); Assert.That(g.CharacterIds, Does.Contain(c.Id));
        Assert.That(g.LocationId, Is.Null); }
    [Test] public void ManualCommand_IgnoredWhenNotObserved() { var w = World(); var g = Solo(w, out var c); c.Mode = ControlMode.Manual;
        w.SendGroup(g.Id, "field"); w.ObservedGroupId = null; w.IssueMove(c.Id, new GridPos(1,8));
        Assert.That(w.FindUnit(c.Id)!.MoveTarget, Is.Null); }
    [Test] public void ManualCommand_AppliedWhenObservedAndManual() { var w = World(); var g = Solo(w, out var c); c.Mode = ControlMode.Manual;
        w.SendGroup(g.Id, "field"); w.ObservedGroupId = g.Id; w.IssueMove(c.Id, new GridPos(1,8));
        Assert.That(w.FindUnit(c.Id)!.MoveTarget, Is.EqualTo(new GridPos(1,8))); }
    [Test] public void SendGroup_Errors() { var w = World(); var g = Solo(w, out _); var e = w.CreateGroup(new int[0]);
        Assert.That(() => w.SendGroup(e.Id, "field"), Throws.InvalidOperationException);
        Assert.That(() => w.SendGroup(g.Id, "nowhere"), Throws.TypeOf<KeyNotFoundException>());
        w.SendGroup(g.Id, "field");
        Assert.That(() => w.SendGroup(g.Id, "cellar"), Throws.InvalidOperationException);
        Assert.That(() => w.Disband(g.Id), Throws.InvalidOperationException); }
    [Test] public void SameSeed_SameStateHash() {
        string Run() { var w = World(); var g = Solo(w, out _); w.SendGroup(g.Id, "field"); for (int i = 0; i < 300; i++) w.Advance(); return w.StateHash(); }
        Assert.That(Run(), Is.EqualTo(Run())); }
    [Test] public void ManualOrders_ClearedWhileUnobserved() { var w = World();
        var a = w.Hire("a", "warrior"); var b = w.Hire("b", "warrior"); a.Mode = ControlMode.Manual; b.Mode = ControlMode.Manual;
        var g = w.CreateGroup(new[] { a.Id, b.Id }); w.SendGroup(g.Id, "field"); w.ObservedGroupId = g.Id;
        w.IssueMove(a.Id, new GridPos(1, 15)); w.IssueAttack(b.Id, 999);
        w.ObservedGroupId = null; w.Advance(); w.ObservedGroupId = g.Id;
        Assert.That(w.FindUnit(a.Id)!.MoveTarget, Is.Null); Assert.That(w.FindUnit(b.Id)!.TargetUnitId, Is.Null); }
    [Test] public void StateHash_CoversRngEffectsCooldownsAndMoveTimer() {
        (GameWorld w, Unit me) Setup() { var w = World(); var g = Solo(w, out var c); w.SendGroup(g.Id, "field"); w.Advance(); return (w, w.FindUnit(c.Id)!); }
        var (w0, _) = Setup(); var baseline = w0.StateHash();
        var (w1, _) = Setup(); w1.GetLocation("field")!.Rng.NextInt(0, 10);
        Assert.That(w1.StateHash(), Is.Not.EqualTo(baseline), "rng");
        var (w2, u2) = Setup(); u2.Effects.Add(new ActiveEffect { EffectId = "poison", SourceUnitId = 9, RemainingTicks = 5 });
        Assert.That(w2.StateHash(), Is.Not.EqualTo(baseline), "effect");
        var (w3, u3) = Setup(); u3.ReadyAtTick["battle_cry"] = 500;
        Assert.That(w3.StateHash(), Is.Not.EqualTo(baseline), "cooldown");
        var (w4, u4) = Setup(); u4.NextMoveTick += 3;
        Assert.That(w4.StateHash(), Is.Not.EqualTo(baseline), "move timer");
        var (w5, _) = Setup(); Assert.That(w5.StateHash(), Is.EqualTo(baseline)); }
}
