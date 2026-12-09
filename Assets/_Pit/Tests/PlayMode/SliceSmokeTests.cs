using System.Collections;
using System.Linq;
using NUnit.Framework;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The whole slice in play mode: the real scenes, Quick start and a minute of fighting. Run it through
    /// tools/run-editmode-tests.ps1 -Platform PlayMode, which points the save at a scratch directory: the game loads its
    /// save on the first frame and writes it when play mode ends. Play mode, and so the world, lasts the whole run, and
    /// the order of the fixtures is not guaranteed (Unity's NUnit takes [Order] on methods only): it starts the game itself
    /// whatever ran before, and its tear-down turns the decisions back on.
    /// </summary>
    public sealed class SliceSmokeTests
    {
        private const string ScreenshotName = "slice-smoke.png";
        private const string GearScreenshotName = "slice-smoke-gear.png";
        // The gear picture: the middle of the screen (the camera follows the hero), this many pixels, scaled up.
        private const int GearCropWidth = 160;
        private const int GearCropHeight = 120;
        private const int GearCropScale = 4;
        private const float PlaySeconds = 60f;
        private const float PlayTimeScale = 4f;
        // Game seconds the run may go on after PlaySeconds until a damage or heal number is on screen for the screenshot.
        private const float NumberWaitSeconds = 20f;
        // The gear picture: the hero is moved to a walkable cell at least this far (cells) from every other living unit,
        // with this many walkable cells around it, and the run goes on (game seconds) until no number is on screen.
        private const float LoneDistance = 5f;
        private const int LoneMargin = 2;
        private const float LoneWaitSeconds = 10f;
        private const float CameraTolerance = 0.5f;
        // The gear picture is a crop of the screen's middle: the camera centered on the hero to a few pixels.
        private const float PictureTolerance = 0.02f;
        // Unit views are built in code under this name (UnitViewFactory); loot views share the view root.
        private const string UnitViewName = "Unit";

        private readonly GameScenes _game = new GameScenes();
        // The gear picture's items, one shipped item per drawn slot.
        private readonly (EquipmentSlotKind Slot, string Item)[] _gear =
        {
            (EquipmentSlotKind.MainHand, "iron_sword"), (EquipmentSlotKind.OffHand, "wooden_shield"), (EquipmentSlotKind.Helmet, "iron_helmet"),
            (EquipmentSlotKind.Armor, "cloth_armor"), (EquipmentSlotKind.Gloves, "cloth_gloves"), (EquipmentSlotKind.Boots, "cloth_boots"),
            (EquipmentSlotKind.Cloak, "cloth_cloak"),
        };
        private float _timeScale;
        private bool _decisionsOff;
        // What the gear picture changed on the hero, given back in the tear-down (the equipment it wrote over; its place is left, see the tear-down).
        private Entity _hero;
        private EquipmentSlot[]? _previousGear;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            if (_decisionsOff)
            {
                _game.SetDecisions(true);
                _decisionsOff = false;
            }

            // Play mode keeps the hero in the field for the next fixtures, which read its gear: it is put back. Its place stays where
            // the gear picture left it (a lone spot): WallDenseFieldTests, which runs after this one, reads only which cells the
            // hero can reach, and putting the hero back by the entry made its tick frames' p99 about 4 ms worse in four full runs
            // against the baseline (Review fixes Task 3 fix round); BigFieldTests measures the hero by the entry, so it
            // would measure the lone spot if it ran after this test. It runs first in the current runner order, which is not guaranteed (presentation.md); see the roadmap's tech debt.
            if (_previousGear != null)
            {
                var entityManager = _game.World.EntityManager;
                if (entityManager.Exists(_hero))
                {
                    _game.Undress(entityManager, _hero, _previousGear);
                }

                _previousGear = null;
            }
        }

        [UnityTest]
        public IEnumerator QuickStart_FieldDrawnHeroFightsNoErrors()
        {
            // Before anything is loaded: without -pitSaveDir the game would load and then overwrite the player's own save.
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            var world = _game.World;
            var container = _game.Container;

            yield return _game.StartFresh();
            Time.timeScale = PlayTimeScale;
            float end = Time.time + PlaySeconds;
            var numbers = container.Resolve<HitNumbers>();
            // Owned by the world and disposed with it.
            var characters = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>(), ComponentType.ReadOnly<GroupMember>());
            bool wasInField = false;
            bool wipedOut = false;
            while (Time.time < end || (numbers.ActiveCount == 0 && Time.time < end + NumberWaitSeconds))
            {
                yield return null;
                // The solo hero's death wipes its group out: it lies in the field until a recall, which this run never gives.
                wasInField |= IsOnlyCharactersGroupInLocation(world.EntityManager, characters);
                wipedOut |= IsOnlyCharacterFallen(world.EntityManager, characters);
            }

            // No ticks while paused; two frames let presentation draw the final tick.
            Time.timeScale = 0f;
            yield return null;
            yield return null;

            Assert.That(wasInField, Is.True, "Quick start never got the hero into the field");
            Assert.That(wipedOut, Is.False, "the hero died during the smoke run: balance changed?");

            var scene = container.Resolve<PresentationScene>();
            var watched = container.Resolve<WatchedLocation>();
            var units = container.Resolve<UnitViews>();
            var selection = container.Resolve<Selection>();

            Assert.That(watched.IsLocation, Is.True, "the hero's group is in the field");
            var map = container.Resolve<MapView>().Instance;
            Assert.That(map != null && map.Ground.GetUsedTilesCount() > 0, Is.True, "the field's painted map is drawn");
            AssertOneViewPerLivingUnit(world.EntityManager, watched.Index, scene, units);

            var hero = FindOnlyCharacter(world.EntityManager);
            var character = world.EntityManager.GetComponentData<Character>(hero);
            // A level-up spends the XP it needed, so experience gained is a level above the first or XP left over.
            Assert.That(character.Level > 1 || character.Xp > 0, Is.True, "the hero gained experience");

            Assert.That(selection.Selected, Is.EqualTo(hero), "the hero is selected");
            Assert.That(units.TryGetViewPosition(hero, out var viewPosition), Is.True, "the hero is drawn");
            var heroOnScreen = scene.ViewRoot.TransformPoint(viewPosition);
            Assert.That(Vector3.Distance(scene.CameraTarget.position, heroOnScreen), Is.LessThan(CameraTolerance), "the camera follows the hero");
            AssertDrawnAsShippedBody(container, units, hero);

            var screenshot = _game.Capture(scene.Camera);
            _game.Save(screenshot, ScreenshotName);
            Object.Destroy(screenshot);

            // A new hire wears only its class's starting gear: dress the hero in one shipped item per drawn slot for a
            // picture of the gear (the equipment buffer is written as SimTestWorld.Equip does). With the decisions off and
            // everyone stopped, the hero stands alone, so no other unit's bar or number covers it, until no number is left
            // on screen. The views see the write: the test resumes after this frame's world update (whose systems moved the
            // change version past the last walk's, timeScale 0 or not) and before the presentation's LateTick walk. Equipping
            // through the item command path would need a stash item instance per piece; the item systems are tested on their own.
            _game.SetDecisions(false);
            _decisionsOff = true;
            _hero = hero;
            StandAlone(world.EntityManager, watched.Index, hero);
            _previousGear = _game.Dress(world.EntityManager, hero, _gear);
            Time.timeScale = 1f;
            float lonely = Time.time + LoneWaitSeconds;
            // The hero may have moved far on the big field: the follow camera's damping needs time to reach it too.
            do
            {
                yield return null;
            }
            while ((numbers.ActiveCount > 0 || !IsCameraOnTarget(scene)) && Time.time < lonely);

            Assert.That(numbers.ActiveCount, Is.Zero, "the numbers faded for the gear picture");
            Assert.That(IsCameraOnTarget(scene), Is.True, "the camera reached the hero for the gear picture");
            Time.timeScale = 0f;
            // Zoomed in as far as a player can, for the picture.
            var rig = container.Resolve<CameraRig>();
            var config = container.Resolve<PresentationConfig>();
            rig.Zoom((config.MinZoom - rig.CurrentZoom) / config.ZoomStep);
            yield return null;
            yield return null;
            AssertGearShown(units, hero);
            SaveGearCloseUp(scene.Camera);
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>
        /// The hero's view draws a shipped appearance body (a character with an appearance is drawn with its body, not its
        /// class look, New look Task 8b), not the fallback mannequin.
        /// </summary>
        private void AssertDrawnAsShippedBody(IObjectResolver container, UnitViews units, Entity hero)
        {
            var assets = container.Resolve<ContentAssetIndex>();
            var config = container.Resolve<PresentationConfig>();
            var appearance = assets.Appearance;
            Assert.That(appearance, Is.Not.Null, "the appearance ships");
            Assert.That(units.TryGetView(hero, out var view), Is.True, "the hero has a view");
            Assert.That(view!.Look, Is.SameAs(appearance!.MaleBody).Or.SameAs(appearance.FemaleBody), "the hero's view draws an appearance body");
            Assert.That(view.Look, Is.Not.SameAs(config.FallbackLook), "not the fallback");
            Assert.That(view.Body.sprite, Is.Not.Null, "the body shows a frame");
        }

        /// <summary>The camera shows its target in the middle of the screen, within <see cref="PictureTolerance"/> (its damping caught up).</summary>
        private bool IsCameraOnTarget(PresentationScene scene)
        {
            Vector2 camera = scene.Camera.transform.position;
            Vector2 target = scene.CameraTarget.position;
            return Vector2.Distance(camera, target) < PictureTolerance;
        }

        /// <summary>
        /// Stops every living unit of the location and moves the hero to the walkable cell farthest from the others (at
        /// least <see cref="LoneDistance"/> cells, with walkable cells all around).
        /// </summary>
        private void StandAlone(EntityManager entityManager, int locationIndex, Entity hero)
        {
            var location = _game.FindLocation(locationIndex);
            var grid = _game.NavGrid(location);
            var living = _game.Living(locationIndex);
            foreach (var unit in living)
            {
                if (entityManager.HasComponent<MoveIntent>(unit))
                {
                    entityManager.SetComponentEnabled<MoveIntent>(unit, false);
                }
            }

            var others = living.Where(unit => unit != hero).Select(unit => entityManager.GetComponentData<LocalTransform>(unit).Position.xy).ToArray();
            var heroCell = grid.ToCell(entityManager.GetComponentData<LocalTransform>(hero).Position.xy);
            float farthest = -1f;
            var best = heroCell;
            for (int y = LoneMargin; y < grid.Size.y - LoneMargin; y++)
            {
                for (int x = LoneMargin; x < grid.Size.x - LoneMargin; x++)
                {
                    var cell = new int2(x, y);
                    if (!IsOpen(grid, cell) || !grid.AreConnected(heroCell, cell))
                    {
                        continue;
                    }

                    var position = grid.ToWorld(cell);
                    float nearest = others.Length > 0 ? others.Min(other => math.distance(other, position)) : float.MaxValue;
                    if (nearest > farthest)
                    {
                        farthest = nearest;
                        best = cell;
                    }
                }
            }

            Assert.That(farthest, Is.GreaterThanOrEqualTo(LoneDistance), "a free spot for the gear picture");
            var transform = entityManager.GetComponentData<LocalTransform>(hero);
            transform.Position = new float3(grid.ToWorld(best), transform.Position.z);
            entityManager.SetComponentData(hero, transform);
        }

        /// <summary>Whether a cell and every cell within <see cref="LoneMargin"/> of it are walkable (no wall drawn over the hero).</summary>
        private bool IsOpen(NavGridView grid, int2 cell)
        {
            for (int y = -LoneMargin; y <= LoneMargin; y++)
            {
                for (int x = -LoneMargin; x <= LoneMargin; x++)
                {
                    if (!grid.IsWalkable(cell + new int2(x, y)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void AssertGearShown(UnitViews units, Entity hero)
        {
            Assert.That(units.TryGetView(hero, out var view), Is.True, "the hero has a view");
            foreach (var layer in new[] { UnitLayer.MainHand, UnitLayer.OffHand, UnitLayer.Helmet, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.Boots, UnitLayer.Cloak, UnitLayer.CloakOver })
            {
                var renderer = view!.Renderers[(int)layer];
                Assert.That(renderer.enabled && renderer.sprite != null, Is.True, $"the hero's {layer} gear is drawn");
            }
        }

        /// <summary>The middle of the screen, where the followed hero stands, scaled up so the gear can be seen.</summary>
        private void SaveGearCloseUp(Camera camera)
        {
            var screenshot = _game.Capture(camera);
            var closeUp = new Texture2D(GearCropWidth * GearCropScale, GearCropHeight * GearCropScale, TextureFormat.RGB24, false);
            try
            {
                int left = (screenshot.width - GearCropWidth) / 2;
                int bottom = (screenshot.height - GearCropHeight) / 2;
                for (int y = 0; y < closeUp.height; y++)
                {
                    for (int x = 0; x < closeUp.width; x++)
                    {
                        closeUp.SetPixel(x, y, screenshot.GetPixel(left + x / GearCropScale, bottom + y / GearCropScale));
                    }
                }

                closeUp.Apply();
                _game.Save(closeUp, GearScreenshotName);
            }
            finally
            {
                Object.Destroy(screenshot);
                Object.Destroy(closeUp);
            }
        }

        private void AssertOneViewPerLivingUnit(EntityManager entityManager, int locationIndex, PresentationScene scene, UnitViews units)
        {
            var living = _game.Living(locationIndex);
            Assert.That(living.Length, Is.GreaterThan(1), "the hero and enemies are in the field");
            foreach (var unit in living)
            {
                Assert.That(units.TryGetViewPosition(unit, out _), Is.True, $"unit {unit} has a view");
            }

            int drawn = 0;
            foreach (Transform child in scene.ViewRoot)
            {
                if (child.gameObject.activeSelf && child.name == UnitViewName)
                {
                    drawn++;
                }
            }

            // Fallen units lie as corpses for a while (CorpseSeconds), and fallen characters as bodies: drawn, but no unit's view.
            Assert.That(drawn, Is.EqualTo(living.Length + units.CorpseCount + units.BodyCount), "one drawn view per living unit, corpse and body, none left over");
        }

        /// <summary>Whether there is exactly one character and its group is in a location.</summary>
        private bool IsOnlyCharactersGroupInLocation(EntityManager entityManager, EntityQuery characters)
        {
            using var members = characters.ToComponentDataArray<GroupMember>(Allocator.Temp);
            if (members.Length != 1)
            {
                return false;
            }

            var group = members[0].Group;
            return entityManager.Exists(group) && entityManager.HasComponent<Group>(group) && entityManager.GetComponentData<Group>(group).Location != Entity.Null;
        }

        private bool IsOnlyCharacterFallen(EntityManager entityManager, EntityQuery characters)
        {
            using var heroes = characters.ToEntityArray(Allocator.Temp);
            return heroes.Length == 1 && entityManager.IsComponentEnabled<Fallen>(heroes[0]);
        }

        private Entity FindOnlyCharacter(EntityManager entityManager)
        {
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>());
            using var characters = query.ToEntityArray(Allocator.Temp);
            Assert.That(characters.Length, Is.EqualTo(1), "Quick start on a new save hires one hero");
            return characters[0];
        }
    }
}
