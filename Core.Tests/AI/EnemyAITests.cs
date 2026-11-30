using NUnit.Framework;
using Pit.Core.Grid;
using Pit.Core.Units;
using static Pit.Core.Tests.AI.AITestHelpers;

namespace Pit.Core.Tests.AI;

public class EnemyAITests
{
    [Test] public void Rat_IgnoresWarriorOutsideAggro() { var (loc, w) = FieldWithWarrior(ControlMode.Manual);
        RunTicks(loc, 0, 50, manual: true); Assert.That(loc.Units.Single(u => u.Enemy != null).Pos, Is.EqualTo(new GridPos(10,10))); }

    [Test] public void Rat_ChasesAndBitesWarriorInAggro() { var (loc, w) = FieldWithWarrior(ControlMode.Manual, warriorAt: new GridPos(7,10));
        RunTicks(loc, 0, 100, manual: true); Assert.That(w.Hp, Is.LessThan(w.Stats.Get(Pit.Core.Stats.StatType.MaxHp))); }

    [Test] public void Rat_ReturnsHomeWhenNoTarget() { var (loc, w) = FieldWithWarrior(ControlMode.Manual, warriorAt: new GridPos(7,10));
        RunTicks(loc, 0, 3, manual: true); w.Pos = new GridPos(1,1); w.MoveTarget = null;
        var rat = loc.Units.Single(u => u.Enemy != null); rat.Pos = new GridPos(8,10);
        RunTicks(loc, 4, 60, manual: true); Assert.That(rat.Pos, Is.EqualTo(new GridPos(10,10))); }

    [Test] public void UnreachableTarget_FailedPathWaitsForNextMoveSlot() {
        var (loc, w) = FieldWithWarrior(ControlMode.Manual, warriorAt: new GridPos(7,10), wallAroundRat: true);
        RunTicks(loc, 0, 1, manual: true);
        var rat = loc.Units.Single(u => u.Enemy != null);
        Assert.That(rat.Pos, Is.EqualTo(new GridPos(10,10)));
        Assert.That(rat.NextMoveTick, Is.EqualTo(Pit.Core.Combat.CombatRules.MoveIntervalTicks(rat.Stats.Get(Pit.Core.Stats.StatType.MoveSpeed)))); }
}
