using NUnit.Framework;
using Pit.Core.Characters;
using Pit.Core.Grid;
using Pit.Core.Sim;
using Pit.Core.World;

namespace Pit.Core.Tests.World;

public class LocationTests
{
    static readonly Pit.Core.Content.ContentDb Db = TestContent.Create();

    static Location Field() { int n = 0; return new Location(Db.Location("field"), Db, new SimRandom(1), () => ++n); }
    static Character W(int id) => new Character { Id = id, Name = "w" + id, ClassId = "warrior" };

    [Test] public void EnemySpawnsOnFirstTick() { var loc = Field(); loc.Tick(0, _ => false, new());
        Assert.That(loc.Units.Single().Enemy!.Id, Is.EqualTo("rat")); Assert.That(loc.Units.Single().Pos, Is.EqualTo(new GridPos(10,10))); }

    [Test] public void DeadEnemy_EmitsEvent_DropsLoot_Respawns() { var loc = Field(); var ev = new List<SimEvent>();
        loc.Tick(0, _ => false, ev); var rat = loc.Units.Single(); rat.Hp = 0; rat.LastDamagedBy = 77;
        loc.Tick(1, _ => false, ev);
        Assert.That(ev.OfType<UnitKilled>().Single().KillerUnitId, Is.EqualTo(77));
        Assert.That(loc.GroundItems.Any(g => g.ItemId == "rat_tail"), Is.True);
        Assert.That(loc.Units, Is.Empty);
        for (int t = 2; t <= 101; t++) loc.Tick(t, _ => false, ev);
        Assert.That(loc.Units.Count, Is.EqualTo(1)); }

    [Test] public void GroundItem_DespawnsAfter600() { var loc = Field(); loc.DropLoot(Db.Enemy("rat"), new GridPos(3,3), 0);
        loc.Tick(599, _ => false, new()); Assert.That(loc.GroundItems, Is.Not.Empty);
        loc.Tick(600, _ => false, new()); Assert.That(loc.GroundItems, Is.Empty); }

    [Test] public void AddCharacter_AvoidsOccupiedEntry() { var loc = Field();
        var a = loc.AddCharacter(W(1), 1, 0); var b = loc.AddCharacter(W(2), 1, 0);
        Assert.That(a.Pos, Is.EqualTo(new GridPos(1,1))); Assert.That(b.Pos, Is.Not.EqualTo(a.Pos)); }

    [Test] public void TryStep_RespectsMoveInterval() { var loc = Field(); var u = loc.AddCharacter(W(1), 1, 0);
        Assert.That(loc.TryStep(u, new GridPos(5,1), 0, 0), Is.True); var p = u.Pos;
        loc.TryStep(u, new GridPos(5,1), 0, 3); Assert.That(u.Pos, Is.EqualTo(p));
        loc.TryStep(u, new GridPos(5,1), 0, 4); Assert.That(u.Pos, Is.Not.EqualTo(p)); }

    [Test] public void DeadCharacter_EmitsEvent_NoLoot_Removed() { var loc = Field(); var ev = new List<SimEvent>();
        var u = loc.AddCharacter(W(5), 1, 0); u.Hp = 0; u.LastDamagedBy = 9;
        loc.Tick(1, _ => false, ev);
        var k = ev.OfType<UnitKilled>().Single();
        Assert.That(k.VictimCharacterId, Is.EqualTo(5)); Assert.That(k.EnemyId, Is.Null);
        Assert.That(loc.Units.Any(x => x.Id == u.Id), Is.False); Assert.That(loc.GroundItems, Is.Empty); }

    [Test] public void RecomputeStats_ClampsHp_NeverRaises() { var loc = Field(); var u = loc.AddCharacter(W(1), 1, 0);
        u.Hp = 50; loc.RecomputeStats(u); Assert.That(u.Hp, Is.EqualTo(50));
        u.Hp = 500; loc.RecomputeStats(u); Assert.That(u.Hp, Is.EqualTo(100)); }

    [Test] public void Think_CalledForLivingUnitsInIdOrder() { var loc = Field(); var seen = new List<int>();
        var a = loc.AddCharacter(W(1), 1, 0); var b = loc.AddCharacter(W(2), 1, 0);
        loc.Think = (u, _) => seen.Add(u.Id); loc.Tick(0, _ => false, new());
        Assert.That(seen, Is.EqualTo(seen.OrderBy(i => i).ToList())); Assert.That(seen, Does.Contain(a.Id).And.Contain(b.Id)); }

    [Test] public void TwoSpawnsSameEnemyAndPos_EachRespectsOwnTimer() {
        var def = new Pit.Core.Content.LocationDef { Id = "twin", Width = 20, Height = 20, Entry = new GridPos(1, 1),
            Spawns = new[] {
                new Pit.Core.Content.SpawnPointDef { Pos = new GridPos(10, 10), EnemyId = "rat", RespawnTicks = 100 },
                new Pit.Core.Content.SpawnPointDef { Pos = new GridPos(10, 10), EnemyId = "rat", RespawnTicks = 300 } } };
        int n = 0; var loc = new Location(def, Db, new SimRandom(1), () => ++n); var ev = new List<SimEvent>();
        loc.Tick(0, _ => false, ev); Assert.That(loc.Units.Count, Is.EqualTo(2));
        var second = loc.Spawns[1].AliveUnitId!.Value;
        loc.Units.Single(u => u.Id == second).Hp = 0;
        loc.Tick(1, _ => false, ev);
        Assert.That(loc.Units.Count, Is.EqualTo(1));
        for (int t = 2; t <= 300; t++) loc.Tick(t, _ => false, ev);
        Assert.That(loc.Units.Count, Is.EqualTo(1));
        loc.Tick(301, _ => false, ev);
        Assert.That(loc.Units.Count, Is.EqualTo(2)); }

    [Test] public void RngAndThink_AreNotPublic() {
        var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
        Assert.That(typeof(Location).GetProperty("Rng", flags), Is.Null);
        Assert.That(typeof(Location).GetProperty("Think", flags), Is.Null); }

    [Test] public void TwoEnemiesSharingSpawn_DoNotStackAtHome() {
        var def = new Pit.Core.Content.LocationDef { Id = "twin2", Width = 20, Height = 20, Entry = new GridPos(1, 1),
            Spawns = new[] {
                new Pit.Core.Content.SpawnPointDef { Pos = new GridPos(10, 10), EnemyId = "rat", RespawnTicks = 100 },
                new Pit.Core.Content.SpawnPointDef { Pos = new GridPos(10, 10), EnemyId = "rat", RespawnTicks = 100 } } };
        int n = 0; var loc = new Location(def, Db, new SimRandom(1), () => ++n); var ev = new List<SimEvent>();
        for (int t = 0; t <= 40; t++) loc.Tick(t, _ => false, ev);
        Assert.That(loc.Units.Count, Is.EqualTo(2));
        Assert.That(loc.Units[0].Pos, Is.Not.EqualTo(loc.Units[1].Pos));
        Assert.That(loc.Units[1].Pos.DistanceTo(new GridPos(10, 10)), Is.EqualTo(1)); }
}
