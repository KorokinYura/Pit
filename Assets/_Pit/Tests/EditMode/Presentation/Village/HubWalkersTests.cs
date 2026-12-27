using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation.Village
{
    /// <summary>The walkers of the shipped village: the hub's characters and its villagers.</summary>
    public sealed class HubWalkersTests
    {
        private VillageStage _stage = null!;

        [SetUp]
        public void CreateStage()
        {
            _stage = new VillageStage();
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        [Test]
        public void HubView_OneWalkerPerHubCharacter_PlusVillagers()
        {
            var pooled = new[] { _stage.Sim.Hire("a", "warrior"), _stage.Sim.Hire("b", "warrior"), _stage.Sim.Hire("c", "warrior") };
            var d = _stage.Sim.Hire("d", "warrior");
            var e = _stage.Sim.Hire("e", "warrior");
            _stage.Sim.CreateGroup(d, e);

            _stage.ShowHub();

            var characters = pooled.Concat(new[] { d, e }).ToArray();
            int villagers = _stage.Rig.Assets.HubVillagers.Count;
            Assert.That(villagers, Is.GreaterThan(0), "precondition: the shipped hub lists villagers");
            Assert.That(_stage.Walkers.Walkers.Count, Is.EqualTo(characters.Length + villagers));
            Assert.That(_stage.Walkers.Walkers.Count(walker => walker.IsVillager), Is.EqualTo(villagers));
            Assert.That(_stage.Walkers.Walkers.Select(walker => walker.View.Clip), Is.All.EqualTo(UnitClip.Idle));
            foreach (var character in characters)
            {
                Assert.That(_stage.WalkerOf(character).View.Root.activeSelf, Is.True, $"{character} is drawn");
            }

            Assert.That(_stage.Walkers.Walkers.All(walker => walker.View.Root.activeSelf && walker.View.Look != null), Is.True, "every walker is drawn and styled");
            Assert.That(_stage.Walkers.Walkers.All(walker => !walker.View.HealthBar.gameObject.activeSelf), Is.True, "a walker shows no health bar");
            Assert.That(_stage.Walkers.Walkers.All(walker => walker.View.Shadow.enabled && walker.View.Shadow.sprite == _stage.Rig.Config.ShadowSprite), Is.True, "a walker has a shadow");
        }

        [Test]
        public void LocationView_NoWalkerShown_NothingRead()
        {
            var a = _stage.Sim.Hire("a", "warrior");
            _stage.Sim.Hire("resting", "warrior");
            var group = _stage.Sim.CreateGroup(a);
            _stage.Sim.SendGroup(group, "field");
            _stage.Sim.Observe(group);
            _stage.Sim.Tick();

            _stage.Draw();
            _stage.Draw();

            Assert.That(_stage.Watched.IsLocation, Is.True, "precondition: the field is watched");
            Assert.That(_stage.Walkers.Walkers, Is.Empty, "nothing read outside the hub view");
            Assert.That(_stage.Walkers.Restyles, Is.Zero);
        }

        /// <summary>Back from a location while its picture still darkens: the map comes a few frames later, and the walkers go on from their spots.</summary>
        [Test]
        public void HubWatchedAgain_MapAwaited_WalkersWaitAndKeepTheirSpots()
        {
            var a = _stage.Sim.Hire("a", "warrior");
            var group = _stage.Sim.CreateGroup(a);
            _stage.Sim.SendGroup(group, "field");
            _stage.ShowHub();
            var spots = _stage.Walkers.Walkers.Select(walker => walker.Spot).ToArray();
            Assert.That(spots, Is.Not.Empty.And.All.GreaterThanOrEqualTo(0), "precondition: the villagers have spots");
            _stage.Sim.Observe(group);
            _stage.Draw();
            _stage.Sim.Observe(Entity.Null);

            _stage.Watched.Refresh();
            _stage.Frame.Map.Sync(isHeld: true);
            _stage.Walkers.Sync(_stage.Now);

            Assert.That(_stage.Watched.IsHub, Is.True, "precondition: the hub view");
            Assert.That(_stage.Walkers.IsShown, Is.False, "nobody to click in a village that isn't drawn");
            Assert.That(_stage.Walkers.Walkers.Select(walker => walker.Spot), Is.EqualTo(spots));

            _stage.Frame.Map.Sync();
            _stage.Walkers.Sync(_stage.Now);

            Assert.That(_stage.Walkers.IsShown, Is.True);
            Assert.That(_stage.Walkers.Walkers.Select(walker => walker.Spot), Is.EqualTo(spots));
        }

        [Test]
        public void CharacterSent_WalkerGone()
        {
            var a = _stage.Sim.Hire("a", "warrior");
            var b = _stage.Sim.Hire("b", "warrior");
            var group = _stage.Sim.CreateGroup(a);
            _stage.ShowHub();
            var view = _stage.WalkerOf(a).View;
            Assert.That(view.Root.activeSelf, Is.True, "precondition: a walks in the hub");

            _stage.Sim.SendGroup(group, "field");
            _stage.Draw();

            Assert.That(_stage.Watched.IsHub, Is.True, "precondition: still the hub view");
            Assert.That(_stage.HasWalker(a), Is.False, "a left the hub");
            Assert.That(view.Root.activeSelf, Is.False, "its view went back to the pool");
            Assert.That(_stage.HasWalker(b), Is.True, "b stays");
        }

        [Test]
        public void CharacterRecalledOrHired_AppearsAtSpotNearestEntry()
        {
            var a = _stage.Sim.Hire("a", "warrior");
            var group = _stage.Sim.CreateGroup(a);
            _stage.Sim.SendGroup(group, "field");
            _stage.ShowHub();
            Assert.That(_stage.HasWalker(a), Is.False, "precondition: a is out in the field");
            var spots = _stage.Walkers.Spots;
            int nearest = spots.Nearest(_stage.Watched.Entry);
            Assert.That(nearest, Is.GreaterThanOrEqualTo(0), "precondition: the village has walk spots");

            var hired = _stage.Sim.Hire("hired", "warrior");
            _stage.Draw(0.1f);
            _stage.Sim.Recall(group);
            _stage.Draw(0.1f);

            foreach (var character in new[] { hired, a })
            {
                var walker = _stage.WalkerOf(character);
                Assert.That(walker.Spot, Is.EqualTo(nearest), $"{character} at the spot nearest the entry");
                Assert.That(math.distance(walker.Position, spots.CenterOf(nearest)), Is.LessThan(0.5f), $"{character} stands there or just left it");
            }
        }

        /// <summary>
        /// The game's first frames: the simulation's first tick watches the hub view before the save session loads (it loads
        /// on the next frame, while commands are held), so the loaded characters start at random spots, not at the entry.
        /// </summary>
        [Test]
        public void LoadAfterFirstHubFrame_LoadedCharactersStartAtDifferentSpots()
        {
            var hold = _stage.Sim.EntityManager.CreateEntity(typeof(CommandHold));
            _stage.ShowHub();

            var loaded = Enumerable.Range(0, 4).Select(i => _stage.Sim.Hire($"loaded{i}", "warrior")).ToArray();
            _stage.Sim.EntityManager.DestroyEntity(hold);
            _stage.Draw(0f);

            var spots = loaded.Select(character => _stage.WalkerOf(character).Spot).ToArray();
            Assert.That(spots.Distinct().Count(), Is.EqualTo(loaded.Length), $"each at a spot of its own: {string.Join(", ", spots)}");
            Assert.That(_stage.Walkers.Walkers.Count(walker => walker.IsVillager), Is.EqualTo(_stage.Rig.Assets.HubVillagers.Count), "the villagers walk too");
        }

        /// <summary>A save that watches a location: the hub view first opened later starts its characters at random spots.</summary>
        [Test]
        public void LoadWatchingLocation_HubOpenedLater_CharactersStartAtDifferentSpots()
        {
            var hold = _stage.Sim.EntityManager.CreateEntity(typeof(CommandHold));
            _stage.ShowHub();

            var pooled = Enumerable.Range(0, 4).Select(i => _stage.Sim.Hire($"pooled{i}", "warrior")).ToArray();
            var hero = _stage.Sim.Hire("hero", "warrior");
            var group = _stage.Sim.CreateGroup(hero);
            _stage.Sim.SendGroup(group, "field");
            _stage.Sim.Observe(group);
            _stage.Sim.EntityManager.DestroyEntity(hold);
            _stage.Sim.Tick();
            _stage.Draw();
            Assert.That(_stage.Watched.IsLocation, Is.True, "precondition: the loaded save watches the field");
            _stage.Sim.Observe(Entity.Null);
            _stage.Sim.Tick();
            _stage.Draw();

            Assert.That(_stage.Watched.IsHub, Is.True, "precondition: the hub view");
            var spots = pooled.Select(character => _stage.WalkerOf(character).Spot).ToArray();
            Assert.That(spots.Distinct().Count(), Is.EqualTo(pooled.Length), $"each at a spot of its own: {string.Join(", ", spots)}");
        }

        [Test]
        public void GroupDisbandedInHub_MembersKeepTheirPlaces()
        {
            var a = _stage.Sim.Hire("a", "warrior");
            var b = _stage.Sim.Hire("b", "warrior");
            var group = _stage.Sim.CreateGroup(a, b);
            _stage.ShowHub();
            for (int i = 0; i < 5; i++)
            {
                _stage.Draw(0.5f);
            }

            var walkers = new[] { _stage.WalkerOf(a), _stage.WalkerOf(b) };
            var places = walkers.Select(walker => walker.Position).ToArray();

            _stage.Sim.Disband(group);
            _stage.Draw(0f);

            Assert.That(_stage.Roster.Snapshot.Value.Groups, Is.Empty, "precondition: disbanded");
            Assert.That(_stage.WalkerOf(a), Is.SameAs(walkers[0]));
            Assert.That(_stage.WalkerOf(b), Is.SameAs(walkers[1]));
            Assert.That(walkers.Select(walker => walker.Position), Is.EqualTo(places));
        }

        [Test]
        public void DeadMemberInHub_NotDrawn()
        {
            var a = _stage.Sim.Hire("a", "warrior");
            var b = _stage.Sim.Hire("b", "warrior");
            _stage.Sim.CreateGroup(a, b);
            // As a loaded group brings its dead back to the hub.
            _stage.Sim.EntityManager.SetComponentEnabled<Fallen>(a, true);

            _stage.ShowHub();

            Assert.That(_stage.HasWalker(a), Is.False, "the dead member is not drawn");
            Assert.That(_stage.HasWalker(b), Is.True);
        }

        [Test]
        public void Walker_IdlesThenWalksToLinkedSpot_FacesItsWay()
        {
            var a = _stage.Sim.Hire("a", "warrior");
            _stage.ShowHub();
            var walker = _stage.WalkerOf(a);
            var spots = _stage.Walkers.Spots;
            var config = _stage.Rig.Config.Village;
            Assert.That(walker.Target, Is.EqualTo(-1), "it stands first");
            Assert.That(walker.View.Clip, Is.EqualTo(UnitClip.Idle));
            int from = walker.Spot;
            var start = walker.Position;

            // Short steps, so it is seen walking before it arrives.
            float waited = 0f;
            while (walker.Target < 0 && waited <= config.IdleSecondsMax + 0.1f)
            {
                _stage.Draw(0.05f);
                waited += 0.05f;
            }

            Assert.That(walker.Target, Is.GreaterThanOrEqualTo(0), "it walks on after its idle time");
            Assert.That(waited, Is.GreaterThanOrEqualTo(config.IdleSecondsMin - 0.05f), "not before its shortest idle time");
            Assert.That(spots.IsLinked(from, walker.Target), Is.True, "to a linked spot");
            Assert.That(walker.View.Clip, Is.EqualTo(UnitClip.Walk), "playing the walk clip");
            var toTarget = _stage.Frame.Projection.ToView(spots.CenterOf(walker.Target)) - _stage.Frame.Projection.ToView(start);
            if (Mathf.Abs(toTarget.x) > 0.2f * toTarget.magnitude)
            {
                Assert.That(walker.View.Facing, Is.EqualTo(toTarget.x > 0f ? Facing.Right : Facing.Left), "facing its way");
            }

            int target = walker.Target;
            float seconds = math.distance(start, spots.CenterOf(target)) / config.WalkSpeed;
            _stage.Draw(seconds + 0.05f);

            Assert.That(walker.Spot, Is.EqualTo(target), "it arrived");
            Assert.That(walker.Target, Is.EqualTo(-1), "and stands");
            Assert.That(walker.Position, Is.EqualTo(spots.CenterOf(target)));
            Assert.That(walker.View.Clip, Is.EqualTo(UnitClip.Idle));
        }

        [Test]
        public void Walker_NeverOnBlockedCell()
        {
            for (int i = 0; i < 6; i++)
            {
                _stage.Sim.Hire($"w{i}", "warrior");
            }

            _stage.ShowHub();
            var walkable = Walkable();
            for (int frame = 0; frame < 400; frame++)
            {
                _stage.Draw(0.25f);
                foreach (var walker in _stage.Walkers.Walkers)
                {
                    var cell = (int2)math.floor(walker.Position);
                    Assert.That(walkable.Contains(cell), Is.True, $"frame {frame}: a walker at {walker.Position} stands on a walkable cell");
                }
            }
        }

        [Test]
        public void GearChanged_WalkerRestyled_UnchangedNotRestyled()
        {
            var a = _stage.Sim.Hire("a", "warrior");
            _stage.ShowHub();
            _stage.Draw(0.1f);
            int restyles = _stage.Walkers.Restyles;

            _stage.Sim.Tick();
            _stage.Draw(0.1f);
            Assert.That(_stage.Walkers.Restyles, Is.EqualTo(restyles), "a tick that changes no gear restyles nothing");

            // Written after the simulation ran on, as the equip system writes it during a tick.
            _stage.Sim.Tick();
            _stage.Sim.Equip(a, "iron_helmet", HelmetSlot(a));
            _stage.Draw(0.1f);

            Assert.That(_stage.Walkers.Restyles, Is.GreaterThan(restyles), "the new gear restyled it");
            var helmet = _stage.WalkerOf(a).View.Renderers[(int)UnitLayer.Helmet];
            Assert.That(helmet.enabled, Is.True, "the helmet is drawn");
            restyles = _stage.Walkers.Restyles;

            _stage.Draw(0.1f);
            Assert.That(_stage.Walkers.Restyles, Is.EqualTo(restyles), "unchanged: not restyled again");
        }

        /// <summary>The helmet switch redraws the characters' walkers once, at once or when the hub is shown again; villagers keep their headwear.</summary>
        [Test]
        public void HelmetsSwitched_RedrawnNextFrame()
        {
            var a = _stage.Sim.Hire("a", "warrior", new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") });
            var hero = _stage.Sim.Hire("hero", "warrior");
            var group = _stage.Sim.CreateGroup(hero);
            _stage.Sim.Equip(a, "iron_helmet", HelmetSlot(a));
            _stage.ShowHub();
            _stage.Draw(0.1f);
            var layers = _stage.WalkerOf(a).View.Renderers;
            Assert.That(layers[(int)UnitLayer.Helmet].enabled, Is.True, "precondition: the helmet is drawn");
            var villagers = VillagerHeads();
            Assert.That(villagers, Has.Some.Not.Null, "precondition: a villager wears a headwear");
            int restyles = _stage.Walkers.Restyles;

            _stage.Rig.Settings.ShowHelmets = false;
            _stage.Draw(0.1f);
            Assert.That(layers[(int)UnitLayer.Helmet].enabled, Is.False);
            Assert.That(layers[(int)UnitLayer.Hair].enabled, Is.True);
            Assert.That(VillagerHeads(), Is.EqualTo(villagers), "the villagers keep theirs");
            Assert.That(_stage.Walkers.Restyles, Is.EqualTo(restyles + 2), "each character once");

            _stage.Draw(0.1f);
            Assert.That(_stage.Walkers.Restyles, Is.EqualTo(restyles + 2), "a steady frame restyles nothing");

            _stage.Sim.SendGroup(group, "field");
            _stage.Sim.Observe(group);
            _stage.Sim.Tick();
            _stage.Draw(0.1f);
            Assert.That(_stage.Watched.IsLocation, Is.True, "precondition: the hub is not shown");
            _stage.Rig.Settings.ShowHelmets = true;
            _stage.Draw(0.1f);
            _stage.Sim.Observe(Entity.Null);
            _stage.Sim.Tick();
            _stage.Draw(0.1f);
            Assert.That(_stage.Watched.IsHub, Is.True, "precondition: back in the hub view");
            Assert.That(layers[(int)UnitLayer.Helmet].enabled, Is.True, "switched while away");
            Assert.That(layers[(int)UnitLayer.Hair].enabled, Is.False);
        }

        [Test]
        public void IdleWalker_WritesNothing()
        {
            _stage.Sim.Hire("a", "warrior");
            _stage.ShowHub();
            // Every walker stands right after the start (none walks before its idle time ends).
            Assert.That(_stage.Walkers.Walkers.All(walker => walker.Target < 0), Is.True, "precondition: everyone stands");
            int writes = _stage.Walkers.PositionWrites;
            int restyles = _stage.Walkers.Restyles;

            _stage.Draw(0.1f);
            _stage.Draw(0.1f);

            Assert.That(_stage.Walkers.Walkers.All(walker => walker.Target < 0), Is.True, "precondition: everyone still stands");
            Assert.That(_stage.Walkers.PositionWrites, Is.EqualTo(writes), "no position written");
            Assert.That(_stage.Walkers.Restyles, Is.EqualTo(restyles), "no look written");
        }

        [Test]
        public void SameSeed_SameWalks()
        {
            using var other = new VillageStage();
            var first = Walk(_stage);
            var second = Walk(other);

            Assert.That(second, Is.EqualTo(first));
            Assert.That(first.Distinct().Count(), Is.GreaterThan(1), "they walked somewhere");
        }

        [Test]
        public void SteadyState_NoAllocation()
        {
            for (int i = 0; i < 4; i++)
            {
                _stage.Sim.Hire($"w{i}", "warrior");
            }

            _stage.ShowHub();
            // Warm: every walker has walked and stood once, so every path of the sync ran.
            for (int frame = 0; frame < 200; frame++)
            {
                _stage.Draw(0.1f);
            }

            float now = _stage.Now;
            for (int frame = 0; frame < 20; frame++)
            {
                now += 0.1f;
                float at = now;
                _stage.Roster.Read();
                Assert.That(() => _stage.Walkers.Sync(at), Is.Not.AllocatingGCMemory());
            }
        }

        /// <summary>The per-frame hover's pick (a walker, a building or nothing under the point) allocates nothing.</summary>
        [Test]
        public void Pick_WalkersDrawn_NoAllocation()
        {
            var a = _stage.Sim.Hire("a", "warrior");
            _stage.ShowHub();
            _stage.Draw(0.1f);
            var onWalker = _stage.PointOn(_stage.WalkerOf(a));
            var onBuilding = _stage.PointOn(BuildingKind.Tavern);
            _stage.Pointer.Pick(onWalker);
            _stage.Pointer.Pick(onBuilding);

            Assert.That(() => { _stage.Pointer.Pick(onWalker); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { _stage.Pointer.Pick(onBuilding); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { _stage.Pointer.Pick(Vector2.zero); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void BackToHubView_WalkersWhereTheyWere_NoRestyle()
        {
            var a = _stage.Sim.Hire("a", "warrior");
            var hero = _stage.Sim.Hire("hero", "warrior");
            var group = _stage.Sim.CreateGroup(hero);
            _stage.ShowHub();
            for (int i = 0; i < 30; i++)
            {
                _stage.Draw(0.1f);
            }

            var walker = _stage.WalkerOf(a);
            var place = walker.Position;
            int restyles = _stage.Walkers.Restyles;

            _stage.Sim.SendGroup(group, "field");
            _stage.Sim.Observe(group);
            _stage.Sim.Tick();
            _stage.Draw(5f);
            Assert.That(_stage.Watched.IsLocation, Is.True, "precondition: the field is watched");
            Assert.That(walker.View.Root.activeSelf, Is.False, "hidden while a location is watched");
            _stage.Draw(5f);
            _stage.Sim.Observe(Entity.Null);
            _stage.Sim.Tick();
            _stage.Draw(0f);

            Assert.That(_stage.Watched.IsHub, Is.True, "precondition: back in the hub view");
            Assert.That(_stage.WalkerOf(a), Is.SameAs(walker));
            Assert.That(walker.Position, Is.EqualTo(place), "it didn't move while away");
            Assert.That(walker.View.Root.activeSelf, Is.True, "shown again");
            Assert.That(_stage.Walkers.Restyles, Is.EqualTo(restyles), "nothing restyled");
        }

        /// <summary>Two walkers' positions over 60 frames of 0.25 s, from the start.</summary>
        private List<float2> Walk(VillageStage stage)
        {
            stage.Sim.Hire("a", "warrior");
            stage.Sim.Hire("b", "warrior");
            stage.ShowHub();
            var positions = new List<float2>();
            for (int frame = 0; frame < 60; frame++)
            {
                stage.Draw(0.25f);
                positions.AddRange(stage.Walkers.Walkers.Select(walker => walker.Position));
            }

            return positions;
        }

        /// <summary>The walkable cells of the baked hub.</summary>
        private HashSet<int2> Walkable()
        {
            var cells = new HashSet<int2>();
            using var query = _stage.Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            var blob = query.GetSingleton<ContentDatabase>().Blob;
            ref var hub = ref blob.Value.Locations[_stage.Watched.ContentIndex];
            for (int y = 0; y < hub.Size.y; y++)
            {
                for (int x = 0; x < hub.Size.x; x++)
                {
                    if (hub.Walkable[y * hub.Size.x + x])
                    {
                        cells.Add(new int2(x, y));
                    }
                }
            }

            return cells;
        }

        /// <summary>What each villager's helmet layer shows, null for nothing.</summary>
        private List<GearClips?> VillagerHeads()
        {
            return _stage.Walkers.Walkers.Where(walker => walker.IsVillager).Select(walker => walker.View.LayerClips[(int)UnitLayer.Helmet]).ToList();
        }

        private int HelmetSlot(Entity character)
        {
            var equipment = _stage.Sim.EntityManager.GetBuffer<EquipmentSlot>(character);
            for (int i = 0; i < equipment.Length; i++)
            {
                if (equipment[i].Kind == EquipmentSlotKind.Helmet)
                {
                    return i;
                }
            }

            throw new AssertionException("no helmet slot");
        }
    }
}
