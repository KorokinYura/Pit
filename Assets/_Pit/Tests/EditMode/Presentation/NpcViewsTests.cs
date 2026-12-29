using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools.Constraints;
using UnityEngine.Tilemaps;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The NPCs of the watched location on screen: two shipped soldiers in the field, on the cells (5, 5) and (7, 5), one looking down
    /// each axis, and none in the arena.
    /// </summary>
    public sealed class NpcViewsTests
    {
        private const string Bruna = "sergeant_bruna";
        private const string Soldier = "soldier";
        private readonly float2 _brunaPlace = new float2(5.5f, 5.5f);

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private Entity _group;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            var content = new TestContent().Create();
            var field = content.Locations.Find(location => location.Key == "field");
            field.Npcs.Add(new NpcDefinition { Key = Bruna, Cell = new int2(5, 5), Faces = new float2(-1f, 0f) });
            field.Npcs.Add(new NpcDefinition { Key = Soldier, Cell = new int2(7, 5), Faces = new float2(0f, -1f) });
            _sim = new SimTestWorld(content);
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _group = _sim.CreateGroup(_sim.Hire("hero", "warrior"));
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
            _sim.Tick();
            Frame();
        }

        [TearDown]
        public void DisposeWorld()
        {
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void EveryNpc_StandsOnItsCell_FacingItsWay()
        {
            Assert.That(_frame.Npcs.Visible.Select(npc => npc.View.Look), Is.EquivalentTo(new[] { _rig.Looks.ForNpc(new ContentId(Bruna)), _rig.Looks.ForNpc(new ContentId(Soldier)) }));
            var bruna = Of(Bruna);
            var feet = _frame.Projection.ToView(_brunaPlace);
            Assert.That(Vector2.Distance(bruna.View.Position, feet), Is.LessThan(1e-4f));
            Assert.That(Vector2.Distance(bruna.View.Root.transform.localPosition, feet), Is.LessThan(1e-4f));
            Assert.That(FigureOf(bruna).Contains((Vector2)feet + new Vector2(0f, 0.3f)), Is.True, "its figure stands on its feet");
            Assert.That((bruna.View.Facing, Of(Soldier).View.Facing), Is.EqualTo((Facing.Left, Facing.Right)));
        }

        /// <summary>As other people: sorted at the feet among the props, on a shadow of its own; but nothing says how healthy it is.</summary>
        [Test]
        public void Npc_SortedAndShadowedAsAUnit_NoBar()
        {
            var npc = Of(Bruna).View;
            Assert.That(_frame.Units.TryGetView(_frame.Units.Visible[0].Entity, out var unit), Is.True, "precondition");

            var sorting = npc.Root.GetComponentInChildren<SortingGroup>();
            Assert.That(sorting.sortingLayerID, Is.EqualTo(unit!.Root.GetComponentInChildren<SortingGroup>().sortingLayerID));
            Assert.That(sorting.transform.position, Is.EqualTo(npc.Root.transform.position));
            Assert.That((npc.Shadow.enabled, npc.Shadow.sortingLayerID, npc.Shadow.sortingOrder), Is.EqualTo((true, unit.Shadow.sortingLayerID, unit.Shadow.sortingOrder)));
            Assert.That(npc.Shadow.transform.localScale.x * npc.Shadow.sprite.bounds.size.x, Is.EqualTo(npc.Look!.ShadowWidth).Within(1e-4f));
            Assert.That((npc.IsHealthBarShown, npc.HealthBar.gameObject.activeSelf), Is.EqualTo((false, false)));
        }

        /// <summary>What finds a unit under the cursor walks the unit views, so none of them takes a click.</summary>
        [Test]
        public void Npc_IsNoVisibleUnit()
        {
            Assert.That(_frame.Units.Visible.Select(unit => _sim.EntityManager.HasComponent<Npc>(unit.Entity)), Has.None.True);
            Assert.That(_frame.Units.Visible.Count, Is.Positive, "precondition");
        }

        [Test]
        public void Npc_PlaysItsIdleClip()
        {
            var body = Of(Bruna).View.Body;
            var clip = _rig.Looks.ForNpc(new ContentId(Bruna)).Idle;
            var seen = new System.Collections.Generic.HashSet<Sprite>();
            for (int i = 0; i < clip.Frames.Length * 4; i++)
            {
                _now += 1f / clip.FramesPerSecond / 2f;
                _frame.Observe(_now);
                _frame.Npcs.Sync(_now);
                seen.Add(body.sprite);
            }

            Assert.That(seen, Is.EquivalentTo(clip.Frames.Distinct()));
        }

        [Test]
        public void AnotherLocation_ViewsGoBackToThePool()
        {
            var roots = _frame.Npcs.Visible.Select(npc => npc.View.Root).ToList();

            Go("arena");
            Assert.That(_frame.Npcs.Visible, Is.Empty);
            Assert.That(roots.Select(root => root.activeSelf), Has.None.True);

            Go("field");
            Assert.That(_frame.Npcs.Visible.Select(npc => npc.View.Root), Is.EquivalentTo(roots), "the same views again");
            Assert.That(roots.Select(root => root.activeSelf), Has.All.True);
        }

        [Test]
        public void SameLocation_NoAllocation()
        {
            Frame();

            Assert.That(() => _frame.Npcs.Sync(_now), Is.Not.AllocatingGCMemory());
        }

        /// <summary>It never leaves, so a prop that faded for it would stay a ghost: nothing before an NPC turns see-through.</summary>
        [Test]
        public void TreeBeforeNpc_StaysWhole()
        {
            (_rig.Config.PropFadeAlpha, _rig.Config.PropFadeSeconds, _rig.Config.PropFadeVisibleShare, _rig.Config.PropFadeMinAlpha) = (0.5f, 0.2f, 0.5f, 0.02f);
            using var fade = new PropFade(_frame.Map, _frame.Props, _frame.Units, _frame.Watched, _rig.Scene, _rig.Config);
            var walls = _frame.Map.Instance!.Walls;
            walls.ClearAllTiles();
            var tree = new Vector3Int(4, 4, 0);
            walls.SetTile(tree, AssetDatabase.LoadAssetAtPath<Tile>(PlaceholderTiles.Folder + "tree_tile.asset"));
            // The units stand before the tree, so that only the sergeant can be the one it covers.
            foreach (var unit in _frame.Units.Visible.Select(unit => unit.Entity).ToList())
            {
                _sim.Teleport(unit, new float2(1.5f, 1.5f));
            }

            _sim.Tick();
            Frame();
            _frame.IndexProps(_rig);
            var bruna = Of(Bruna);
            var over = new List<int>();
            _frame.Props.FindCovering(FigureOf(bruna), bruna.View.Position, over);
            Assert.That(over, Has.Count.EqualTo(1), "precondition: it stands over the sergeant");
            over.Clear();
            foreach (var unit in _frame.Units.Visible)
            {
                _frame.Props.FindCovering(unit.PickBounds, unit.Feet, over);
            }

            Assert.That(over, Is.Empty, "precondition: and over no unit");
            _rig.Scene.Camera.transform.position = _rig.Scene.ViewRoot.TransformPoint(bruna.View.Position) + new Vector3(0f, 0f, -10f);

            fade.Sync(10f);

            Assert.That(walls.GetColor(tree).a, Is.EqualTo(1f));
        }

        /// <summary>The grass gives way under them, and one who stands in the shallows wades.</summary>
        [Test]
        public void Npcs_AreStanders()
        {
            using var walkers = _rig.CreateHubWalkers(_sim, _frame.Watched, _frame.Map, _rig.CreateRoster(_sim, _frame.Clock), _frame.Projection);
            var standers = _rig.CreateStanders(_frame.Units, _frame.Npcs, walkers);

            standers.Sync();

            Assert.That(standers.All.Select(stander => stander.View), Is.SupersetOf(_frame.Npcs.Visible.Select(npc => npc.View)));
        }

        private void Go(string location)
        {
            _sim.Recall(_group);
            _sim.Tick();
            _sim.SendGroup(_group, location);
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetComponentData<Group>(_group).Location, Is.EqualTo(_sim.GetLocation(location)), "precondition");
            Frame();
        }

        private void Frame()
        {
            _now += 1f;
            _frame.Observe(_now);
            _frame.Sync(_now);
        }

        private Rect FigureOf(VisibleNpc npc) => _rig.Looks.PickAreaOf(npc.View, npc.View.Position);

        private VisibleNpc Of(string key)
        {
            var look = _rig.Looks.ForNpc(new ContentId(key));
            return _frame.Npcs.Visible.Single(npc => npc.View.Look == look);
        }
    }
}
