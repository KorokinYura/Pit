using NUnit.Framework;
using Pit.Core.Characters;
using Pit.Core.Grid;
using Pit.Core.Units;
using static Pit.Core.Tests.AI.AITestHelpers;

namespace Pit.Core.Tests.AI;

public class CharacterAITests
{
    [Test] public void AutoWarrior_KillsRat_AndPicksUpTail() { var (loc, w) = FieldWithWarrior(ControlMode.Auto);
        RunTicks(loc, 0, 600, manual: false);
        Assert.That(w.Character!.Inventory.CountOf("rat_tail"), Is.GreaterThanOrEqualTo(1)); }

    [Test] public void ManualIdle_DoesNotMove_ButRetaliates() {
        var (loc, w) = FieldWithWarrior(ControlMode.Manual, warriorAt: new GridPos(9,10)); var start = w.Pos;
        RunTicks(loc, 0, 200, manual: true);
        Assert.That(w.Pos, Is.EqualTo(start)); Assert.That(loc.Units.Any(u => u.Enemy != null && u.Hp < 30) || KilledAny(loc), Is.True); }

    [Test] public void ManualMoveCommand_ReachesTile() { var (loc, w) = FieldWithWarrior(ControlMode.Manual);
        w.MoveTarget = new GridPos(1,6); RunTicks(loc, 0, 40, manual: true); Assert.That(w.Pos, Is.EqualTo(new GridPos(1,6)));
        Assert.That(w.MoveTarget, Is.Null); }

    [Test] public void ManualTargetCommand_WalksAndAttacks() { var (loc, w) = FieldWithWarrior(ControlMode.Manual);
        RunTicks(loc, 0, 0, manual: true); var rat = loc.Units.Single(u => u.Enemy != null);
        w.TargetUnitId = rat.Id; RunTicks(loc, 1, 300, manual: true);
        Assert.That(rat.IsDead || rat.Hp < 30, Is.True); }

    [Test] public void ManualDeadTarget_IsCleared() { var (loc, w) = FieldWithWarrior(ControlMode.Manual, killRats: false);
        w.TargetUnitId = 999; RunTicks(loc, 0, 1, manual: true); Assert.That(w.TargetUnitId, Is.Null); }

    [Test] public void GroupBuff_UsedWhenLooped() { var (loc, w) = FieldWithWarrior(ControlMode.Auto);
        w.Character!.SkillBar.SetLooped(1, true); RunTicks(loc, 0, 2, manual: false);
        Assert.That(w.Effects.Select(e => e.EffectId), Does.Contain("battle_cry_fx")); }

    [Test] public void UnreachableEnemy_UnitIdlesWithoutException() {
        var (loc, w) = FieldWithWarrior(ControlMode.Auto, wallAroundRat: true);
        Assert.DoesNotThrow(() => RunTicks(loc, 0, 300, manual: false)); }

    [Test] public void FullInventory_StacksResource_LeavesEquipment_ThenDespawns() {
        var (loc, w) = FieldWithWarrior(ControlMode.Auto, killRats: false);
        var inv = w.Character!.Inventory; inv.TryAdd(Db.Item("rat_tail"), 1); inv.TryAdd(Db.Item("rusty_sword"), Leveling.InventorySlots - 1);
        loc.PlaceGroundItem("rat_tail", 2, w.Pos, 0); loc.PlaceGroundItem("rusty_sword", 1, w.Pos, 0);
        loc.Tick(1, _ => false, new());
        Assert.That(inv.CountOf("rat_tail"), Is.EqualTo(3));
        Assert.That(loc.GroundItems.Single().ItemId, Is.EqualTo("rusty_sword"));
        RunTicks(loc, 2, 600, manual: false); Assert.That(loc.GroundItems, Is.Empty); }

    [Test] public void ManualMoveOntoAlly_StopsAdjacent_AndClearsOrder() {
        var (loc, w) = FieldWithWarrior(ControlMode.Manual, killRats: false);
        var ally = loc.AddCharacter(new Character { Id = 2, Name = "a", ClassId = "warrior", Mode = ControlMode.Manual }, 1, 0);
        ally.Pos = new GridPos(1, 6); w.MoveTarget = ally.Pos;
        RunTicks(loc, 0, 40, manual: true);
        Assert.That(w.Pos, Is.Not.EqualTo(ally.Pos)); Assert.That(w.Pos.DistanceTo(ally.Pos), Is.EqualTo(1));
        Assert.That(w.MoveTarget, Is.Null); }

    [Test] public void LootFetch_DoesNotStepOntoTeammateStandingOnLoot() {
        var (loc, w) = FieldWithWarrior(ControlMode.Auto, killRats: false);
        var mate = loc.AddCharacter(new Character { Id = 2, Name = "m", ClassId = "warrior" }, 1, 0);
        mate.Character!.Inventory.TryAdd(Db.Item("rusty_sword"), Leveling.InventorySlots); // full: cannot take the tail
        mate.Pos = new GridPos(6, 1); loc.PlaceGroundItem("rat_tail", 1, mate.Pos, 0);
        RunTicks(loc, 0, 60, manual: false);
        Assert.That(w.Pos, Is.Not.EqualTo(mate.Pos)); Assert.That(loc.GroundItems.Single().ItemId, Is.EqualTo("rat_tail")); }
}
