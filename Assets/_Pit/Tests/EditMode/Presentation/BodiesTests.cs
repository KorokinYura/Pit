using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// A dead character's body on screen: the watched group of the hero and "b" in the field, with the shipped looks; the
    /// hero dies while "b" lives on, so the hero's body lies in the field.
    /// </summary>
    public sealed class BodiesTests
    {
        // TestConfig runs 10 ticks per second.
        private const float TickSeconds = 0.1f;
        private const int RiseTicks = 10;
        private readonly EquipmentLayout _layout = default;

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private Entity _hero;
        private Entity _other;
        private Entity _group;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _hero = _sim.Hire("hero", "warrior");
            _other = _sim.Hire("b", "warrior");
            _group = _sim.CreateGroup(_hero, _other);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
            _sim.Teleport(_hero, new float2(8.5f, 6.5f));
            _sim.Teleport(_other, new float2(3.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
        }

        [TearDown]
        public void DisposeWorld()
        {
            // In reverse, and only what SetUp got to build before a throw.
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void Death_SeenTick_PlaysDie_ThenLies_NoFade()
        {
            // Walking toward -x turns the hero away from its first facing (right).
            StepHero(new float2(-0.5f, 0f), 3);
            var facing = UnitView(_hero).Facing;
            Assert.That(facing, Is.Not.EqualTo(Facing.Right), "precondition: the hero turned");
            var heroPosition = _sim.LocalPosition(_hero);

            float diedAt = Kill(_hero);

            var body = BodyOf(_hero);
            var view = BodyView(body);
            var look = HeroBody();
            Assert.That(_frame.Bodies.Count, Is.EqualTo(1));
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(0), "a character with a body leaves no corpse");
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count + 1), "the body is drawn once");
            Assert.That(view.Facing, Is.EqualTo(facing), "falls facing as the unit faced");
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Die));
            Assert.That(view.Body.sprite, Is.SameAs(look.Die.Frames[0]), "die from its first frame");
            Assert.That(Vector3.Distance(view.Root.transform.localPosition, _frame.Projection.ToView(heroPosition)), Is.LessThan(1e-3f), "where it fell");

            float dieSeconds = look.Die.Frames.Length / look.Die.FramesPerSecond;
            DrawAt(diedAt + dieSeconds + _rig.Config.CorpseSeconds + _rig.Config.CorpseFadeSeconds + 1f);

            Assert.That(_frame.Bodies.Count, Is.EqualTo(1), "still lying");
            Assert.That(view.Root.activeSelf, Is.True);
            var frames = look.Die.Frames;
            Assert.That(view.Body.sprite, Is.SameAs(frames[frames.Length - 1]), "on the die clip's last frame");
            Assert.That(view.Body.color, Is.EqualTo(_rig.SkinTintOf(_sim, _hero)), "no fade");
        }

        [Test]
        public void Body_FirstSeen_DrawnOnLastDieFrame()
        {
            var stranger = _sim.Hire("stranger", "warrior");
            var otherGroup = _sim.CreateGroup(stranger);
            _sim.SendGroup(otherGroup, "cellar");
            _sim.Observe(otherGroup);
            DrawAtAlpha(1f);
            Kill(_hero);
            Assert.That(_frame.Bodies.Count, Is.EqualTo(0), "precondition: the body lies in a location not watched");

            _sim.Observe(_group);
            DrawAtAlpha(1f);

            var view = BodyView(BodyOf(_hero));
            var die = HeroBody().Die;
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Die));
            Assert.That(view.Body.sprite, Is.SameAs(die.Frames[die.Frames.Length - 1]), "lying at once, facing right");
        }

        [Test]
        public void Body_NotPickable_NoHealthBar()
        {
            var pointer = new WorldPointer(_rig.Scene, _frame.Projection, _frame.Watched, _frame.Units);
            var middle = _rig.Scene.ViewRoot.TransformPoint(_frame.Projection.ToView(new float2(8.5f, 6.5f)));
            _rig.Scene.Camera.transform.position = new Vector3(middle.x, middle.y, -10f);
            _rig.Scene.Camera.orthographicSize = 12f;
            var heroBody = _rig.ToScreen(FindVisible(_hero).PickBounds.center);
            Assert.That(pointer.Pick(heroBody).Unit, Is.EqualTo(_hero), "precondition: the living hero is picked");

            Kill(_hero);

            var view = BodyView(BodyOf(_hero));
            Assert.That(view.HealthBar.gameObject.activeSelf, Is.False, "no health bar");
            foreach (var unit in _frame.Units.Visible)
            {
                Assert.That(unit.Entity, Is.Not.EqualTo(_hero), "the dead hero is no visible unit");
            }

            var hit = pointer.Pick(heroBody);
            Assert.That(hit.Kind, Is.Not.EqualTo(PointerHitKind.OwnCharacter));
            Assert.That(hit.Unit, Is.Not.EqualTo(_hero));
        }

        [Test]
        public void LyingBody_HasNoShadow()
        {
            float diedAt = Kill(_hero);

            var view = BodyView(BodyOf(_hero));
            Assert.That(_frame.Bodies.FallingCount, Is.EqualTo(1), "precondition: the die clip starts");
            Assert.That(view.Shadow.enabled, Is.False, "none while it falls");

            var die = HeroBody().Die;
            DrawAt(diedAt + die.Frames.Length / die.FramesPerSecond + 1f);

            Assert.That(_frame.Bodies.FallingCount, Is.EqualTo(0), "precondition: it lies");
            Assert.That(view.Shadow.enabled, Is.False, "none while it lies");
        }

        [Test]
        public void Body_Gone_ViewReleased_PooledViewClean()
        {
            _sim.Equip(_hero, "iron_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            Kill(_hero);
            var view = BodyView(BodyOf(_hero));
            Assert.That(view.Renderers[(int)UnitLayer.MainHand].enabled, Is.True, "precondition: the body draws its sword");

            _sim.Rejoin(_group);
            DrawAtAlpha(1f);

            Assert.That(_sim.Bodies(), Is.Empty, "precondition: Rejoin took the body away");
            Assert.That(_frame.Bodies.Count, Is.EqualTo(0));
            Assert.That(view.Root.activeSelf, Is.False, "back in the pool");
            Assert.That(view.HealthBar.gameObject.activeSelf, Is.False, "no health bar until a unit needs one");
            Assert.That(view.Shadow.enabled, Is.True, "its shadow back");
            Assert.That(view.Body.color, Is.EqualTo(_rig.SkinTintOf(_sim, _hero)), "never faded");
            for (int layer = 0; layer < view.Renderers.Length; layer++)
            {
                if (layer != (int)UnitLayer.Body)
                {
                    Assert.That(view.Renderers[layer].enabled, Is.False, $"no gear on {(UnitLayer)layer}");
                }
            }

            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count), "only the living are drawn");
        }

        [Test]
        public void Body_DrawsGear_OffHandToo()
        {
            _sim.Equip(_hero, "iron_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "wooden_shield", _layout.SlotOf(EquipmentSlotKind.OffHand));

            Kill(_hero);

            var view = BodyView(BodyOf(_hero));
            var mainHand = view.Renderers[(int)UnitLayer.MainHand];
            Assert.That(mainHand.enabled, Is.True);
            Assert.That(Item("iron_sword").Look.Worn.Of(WeaponSet.OneHanded)!.Die.Frames, Has.Member(mainHand.sprite), "the sword lies with the body");
            var offHand = view.Renderers[(int)UnitLayer.OffHand];
            Assert.That(offHand.enabled, Is.True);
            Assert.That(Item("wooden_shield").Look.Worn.Of(WeaponSet.OneHanded)!.Die.Frames, Has.Member(offHand.sprite), "and the shield beside it");
        }

        /// <summary>
        /// The helmet switch while the game stands still: a falling body and a lying one are redrawn in the next frame, with
        /// no bar or shadow brought back, and the die clip neither starts over nor moves.
        /// </summary>
        [Test]
        public void HelmetsSwitched_RedrawnNextFrame()
        {
            _sim.EntityManager.SetComponentData(_hero, new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") });
            _sim.Equip(_hero, "iron_helmet", _layout.SlotOf(EquipmentSlotKind.Helmet));
            _sim.Equip(_hero, "wooden_shield", _layout.SlotOf(EquipmentSlotKind.OffHand));
            float diedAt = Kill(_hero);
            var view = BodyView(BodyOf(_hero));
            var die = HeroBody().Die;
            Assert.That(die.Frames, Has.Length.GreaterThan(2), "precondition: a clip with a middle");
            DrawAt(diedAt + 1.5f / die.FramesPerSecond);
            Assert.That(view.Body.sprite, Is.SameAs(die.Frames[1]), "precondition: it falls");
            Assert.That(IsShown(view, UnitLayer.Helmet), Is.True, "precondition: with its helmet");

            _frame.Settings.ShowHelmets = false;
            DrawAt(_now);

            Assert.That(_frame.Clock.IsNewTick, Is.False, "precondition: the game stands still");
            AssertBareheaded(view, 1);
            Assert.That(view.Body.sprite, Is.SameAs(die.Frames[1]), "the same frame");
            Assert.That(view.ClipStart, Is.EqualTo(diedAt), "the clip goes on");
            Assert.That(_frame.Bodies.FallingCount, Is.EqualTo(1), "still falling");

            int last = die.Frames.Length - 1;
            DrawAt(diedAt + die.Frames.Length / die.FramesPerSecond + 1f);
            _frame.Settings.ShowHelmets = true;
            DrawAt(_now);
            Assert.That(IsShown(view, UnitLayer.Helmet), Is.True, "back on, lying");
            Assert.That(IsShown(view, UnitLayer.Hair), Is.False);

            _frame.Settings.ShowHelmets = false;
            DrawAt(_now);
            AssertBareheaded(view, last);
            Assert.That(view.Body.sprite, Is.SameAs(die.Frames[last]), "on the last frame");
            Assert.That(_frame.Bodies.FallingCount, Is.EqualTo(0), "it doesn't fall again");
            int walks = _frame.Bodies.Walks;

            DrawAt(_now + 1f);
            Assert.That(_frame.Bodies.Walks, Is.EqualTo(walks), "nothing walked once followed");
        }

        [Test]
        public void EnemyCorpse_StillFades()
        {
            Kill(_hero);
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 3.5f));
            _sim.Tick();
            DrawAtAlpha(1f);

            _sim.RequestDamage(rat, 1000);
            _sim.Tick();
            float diedAt = _now + 1f;
            DrawAt(diedAt);
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "the rat lies as a corpse");

            var die = HeroBody().Die;
            var ratDie = Rat().Die;
            float lastSeconds = Mathf.Max(ratDie.Frames.Length / ratDie.FramesPerSecond, die.Frames.Length / die.FramesPerSecond);
            DrawAt(diedAt + lastSeconds + _rig.Config.CorpseSeconds + _rig.Config.CorpseFadeSeconds + 0.01f);

            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(0), "the rat's corpse faded and is gone");
            Assert.That(_frame.Bodies.Count, Is.EqualTo(1), "the hero's body still lies");
        }

        [Test]
        public void FallingBody_WatchAnotherLocation_ViewRestored_BackLyingStill()
        {
            var strangers = _sim.CreateGroup(_sim.Hire("stranger", "warrior"));
            _sim.SendGroup(strangers, "cellar");
            _sim.Equip(_hero, "iron_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            float diedAt = Kill(_hero);
            var body = BodyOf(_hero);
            var view = BodyView(body);
            Assert.That(_frame.Bodies.FallingCount, Is.EqualTo(1), "precondition: the die clip plays");
            Assert.That(view.Renderers[(int)UnitLayer.MainHand].enabled, Is.True, "precondition: the body draws its sword");

            _sim.Observe(strangers);
            DrawAt(diedAt + 0.01f);

            Assert.That(_frame.Bodies.Count, Is.EqualTo(0));
            Assert.That(view.Root.activeSelf, Is.False, "back in the pool");
            Assert.That(view.HealthBar.gameObject.activeSelf, Is.False, "no health bar until a unit needs one");
            Assert.That(view.Renderers[(int)UnitLayer.MainHand].enabled, Is.False, "no gear");
            Assert.That(_frame.Bodies.FallingCount, Is.EqualTo(0), "no longer animated");

            _sim.Observe(_group);
            DrawAt(diedAt + 0.02f);

            var back = BodyView(body);
            var die = HeroBody().Die;
            Assert.That(back.Body.sprite, Is.SameAs(die.Frames[die.Frames.Length - 1]), "lying on the last die frame at once");
            Assert.That(_frame.Bodies.FallingCount, Is.EqualTo(0), "a body first seen lying is not animated");
        }

        /// <summary>
        /// The watched group wiped out stays in the field (Yura, 2026-12-08): the screen stays on it, nothing is selected,
        /// the camera stays where it was, and the last death plays die and lies like the first.
        /// </summary>
        [Test]
        public void WatchedGroupWiped_StaysWatched_NothingSelected_BodiesDrawn()
        {
            var selection = new Selection(_sim.World, _frame.Watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World));
            var camera = new CameraRig(_rig.Scene, _rig.Config, selection, _frame.Units, _frame.Watched, _frame.Projection, _rig.Assets);
            SyncFollow(selection, camera);
            Assert.That(selection.Selected, Is.EqualTo(_hero), "precondition: the hero is selected");
            Kill(_hero);
            SyncFollow(selection, camera);
            Assert.That(selection.Selected, Is.EqualTo(_other), "precondition: b is selected");
            var cameraPosition = _rig.Scene.CameraTarget.position;

            Kill(_other);
            SyncFollow(selection, camera);

            Assert.That(_frame.Watched.IsLocation && _frame.Watched.Group == _group, Is.True, "the group is still watched, in the field");
            Assert.That(selection.Selected, Is.EqualTo(Entity.Null), "nothing is selected");
            Assert.That(_rig.Scene.CameraTarget.position, Is.EqualTo(cameraPosition), "the camera stays where it was");
            Assert.That(_frame.Bodies.Count, Is.EqualTo(2), "both bodies lie");
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(0));
            Assert.That(BodyView(BodyOf(_other)).Clip, Is.EqualTo(UnitClip.Die), "the last death plays die");
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count + 2), "each body drawn once");
        }

        /// <summary>
        /// After the wipe nothing is selected and the selection does not search again each frame; the hero, dead
        /// longest, is the first one past RejoinDelayTicks, and once it is back at the entry it is selected and the
        /// camera follows it while b still lies.
        /// </summary>
        [Test]
        public void WatchedGroupWiped_Rejoin_RejoinedSelected_CameraFollows()
        {
            var config = _sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = 3;
            _sim.SetSingleton(config);
            var selection = new Selection(_sim.World, _frame.Watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World));
            var camera = new CameraRig(_rig.Scene, _rig.Config, selection, _frame.Units, _frame.Watched, _frame.Projection, _rig.Assets);
            Kill(_hero);
            Kill(_other);
            SyncFollow(selection, camera);
            DrawAtAlpha(1f);
            SyncFollow(selection, camera);
            Assert.That(selection.Selected, Is.EqualTo(Entity.Null), "precondition: nothing is selected, two frames on");
            var cameraPosition = _rig.Scene.CameraTarget.position;

            for (int i = 0; i < config.RejoinDelayTicks + 2 && _sim.EntityManager.IsComponentEnabled<Fallen>(_hero); i++)
            {
                _sim.Rejoin(_group);
            }

            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(_hero), Is.False, "precondition: the hero rejoined");
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(_other), Is.True, "precondition: b still lies");
            DrawAtAlpha(1f);
            SyncFollow(selection, camera);

            Assert.That(selection.Selected, Is.EqualTo(_hero), "the rejoined hero is selected");
            Assert.That(_frame.Units.TryGetViewPosition(_hero, out var viewPosition), Is.True, "the hero is drawn");
            var heroTarget = _rig.Scene.ViewRoot.TransformPoint(viewPosition);
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, heroTarget), Is.LessThan(0.001f), "the camera follows the hero");
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, cameraPosition), Is.GreaterThan(0.5f), "the camera moved to the entry");
        }

        /// <summary>
        /// The fall played backward at its own speed, ending as the unit appears: the body lies on until then, passes every
        /// frame and is upright (the first one) when it stands.
        /// </summary>
        [Test]
        public void RisingBody_PlaysDieBackward()
        {
            Kill(_hero);
            float start = Raise(_hero);
            var view = BodyView(BodyOf(_hero));
            var die = HeroBody().Die;
            float frame = 1f / die.FramesPerSecond;
            float stands = start + RiseTicks * TickSeconds;
            float dieSeconds = die.Frames.Length * frame;
            Assert.That(dieSeconds, Is.LessThan(stands - start), "precondition: the fall is shorter than the rise");
            int last = die.Frames.Length - 1;

            Assert.That(view.Body.sprite, Is.SameAs(die.Frames[last]), "it lies");
            DrawAt(stands - dieSeconds - 0.01f);
            Assert.That(view.Body.sprite, Is.SameAs(die.Frames[last]), "still");
            for (int i = last; i >= 0; i--)
            {
                DrawAt(stands - (i + 0.5f) * frame);
                Assert.That(view.Body.sprite, Is.SameAs(die.Frames[i]), $"frame {i}");
            }

            DrawAt(stands + 0.5f);
            Assert.That(view.Body.sprite, Is.SameAs(die.Frames[0]), "a late tick: it holds the first");
            Assert.That(view.Shadow.enabled, Is.False);
            Assert.That(_frame.Bodies.Count, Is.EqualTo(1));
        }

        /// <summary>One raised while it still falls (a scroll at once): the fall ends first.</summary>
        [Test]
        public void RaisedWhileFalling_FallsOn_ThenGetsUp()
        {
            float diedAt = Kill(_hero);
            var view = BodyView(BodyOf(_hero));
            var die = HeroBody().Die;
            float frame = 1f / die.FramesPerSecond;

            _sim.Queue(new ReviveRequest { Character = _hero, Percent = 30 });
            _sim.Tick();
            float raisedAt = diedAt + 0.5f * frame;
            DrawAt(raisedAt);
            Assert.That(_frame.Bodies.RisingCount, Is.EqualTo(1), "precondition: raised");
            Assert.That(view.Body.sprite, Is.SameAs(die.Frames[0]), "falling on");
            DrawAt(diedAt + 1.5f * frame);
            Assert.That(view.Body.sprite, Is.SameAs(die.Frames[1]));

            DrawAt(raisedAt + RiseTicks * TickSeconds - 0.5f * frame);
            Assert.That(view.Body.sprite, Is.SameAs(die.Frames[0]), "up again");
            Assert.That(_frame.Bodies.FallingCount, Is.Zero);
        }

        /// <summary>In the frame of its tick the unit takes the body's place: neither both nor none, and it looks the same way.</summary>
        [Test]
        public void RiseEnds_UnitStandsSameFacing()
        {
            StepHero(new float2(-0.5f, 0f), 3);
            Kill(_hero);
            float start = Raise(_hero);
            var body = BodyView(BodyOf(_hero));
            var place = body.Position;
            Assert.That(body.Facing, Is.EqualTo(Facing.Left), "precondition: it fell facing left");

            StandUp(start);

            var unit = UnitView(_hero);
            Assert.That(unit.Facing, Is.EqualTo(Facing.Left));
            Assert.That(unit.Layers.localScale.x, Is.EqualTo(-1f));
            Assert.That(unit.Clip, Is.EqualTo(UnitClip.Idle));
            Assert.That(Vector3.Distance(unit.Position, place), Is.LessThan(1e-3f), "where the body lay");
            Assert.That(unit.Shadow.enabled, Is.True);
            Assert.That((_frame.Bodies.Count, _frame.Bodies.RisingCount), Is.EqualTo((0, 0)));
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count), "drawn once");
        }

        /// <summary>From the body to the unit without a jump: in every frame of the rise the camera is where it lies.</summary>
        [Test]
        public void SelectedBodyGetsUp_CameraStaysOnIt_ThenFollowsItsUnit()
        {
            var selection = new Selection(_sim.World, _frame.Watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World));
            var camera = new CameraRig(_rig.Scene, _rig.Config, selection, _frame.Units, _frame.Watched, _frame.Projection, _rig.Assets);
            Kill(_hero);
            SyncFollow(selection, camera);
            Assert.That(selection.TrySelect(_hero), Is.True, "precondition: dead, selected");
            float start = Raise(_hero);
            var place = _rig.Scene.ViewRoot.TransformPoint(BodyView(BodyOf(_hero)).Position);

            for (int i = 0; i <= RiseTicks; i++)
            {
                if (i > 0)
                {
                    _sim.Tick();
                    DrawAt(start + i * TickSeconds);
                }

                SyncFollow(selection, camera);
                Assert.That(selection.Selected, Is.EqualTo(_hero), $"tick {i}");
                Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, place), Is.LessThan(1e-3f), $"tick {i}");
            }

            Assert.That(_frame.Units.TryGetViewPosition(_hero, out _), Is.True, "precondition: it stands");
            StepHero(new float2(-0.5f, 0f), 3);
            SyncFollow(selection, camera);

            Assert.That(_frame.Units.TryGetViewPosition(_hero, out var viewPosition), Is.True);
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, _rig.Scene.ViewRoot.TransformPoint(viewPosition)), Is.LessThan(1e-3f));
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, place), Is.GreaterThan(0.1f), "it walked");
        }

        /// <summary>It got up from the fight it fell in, within the seconds its last blow kept it ready: it stands idle.</summary>
        [Test]
        public void RiseEndsSoonAfterABlow_StandsIdle()
        {
            _sim.Tick();
            uint tick = _sim.CurrentTick;
            _sim.EntityManager.SetComponentData(_hero, new Swing { SkillId = new ContentId("slash"), Target = _other, StartTick = tick, ImpactTick = tick + 1 });
            _sim.EntityManager.SetComponentEnabled<Swing>(_hero, true);
            float struckAt = _now + 1f;
            DrawAt(struckAt);
            var struck = UnitView(_hero);
            Assert.That(struck.Clip, Is.EqualTo(UnitClip.Swing), "precondition");

            Kill(_hero);
            _sim.Queue(new ReviveRequest { Character = _hero, Percent = 30 });
            _sim.Tick();
            float start = _now + TickSeconds;
            DrawAt(start);
            StandUp(start);

            Assert.That(_now, Is.LessThan(struckAt + _rig.Config.ReadySeconds), "precondition: soon");
            Assert.That(UnitView(_hero), Is.SameAs(struck), "precondition: in the pooled view that struck");
            Assert.That(UnitView(_hero).Clip, Is.EqualTo(UnitClip.Idle));
        }

        /// <summary>Its unit comes in at the entry, as any that rejoins.</summary>
        [Test]
        public void RejoinDuringRise_BodyGone()
        {
            StepHero(new float2(-0.5f, 0f), 3);
            Kill(_hero);
            float start = Raise(_hero);
            var view = BodyView(BodyOf(_hero));
            DrawAt(start + 0.8f * RiseTicks * TickSeconds);

            _sim.Rejoin(_group);
            DrawAt(start + 0.9f * RiseTicks * TickSeconds);

            Assert.That((_frame.Bodies.Count, _frame.Bodies.RisingCount), Is.EqualTo((0, 0)));
            Assert.That(view.Root.activeSelf, Is.False);
            Assert.That(view.Shadow.enabled, Is.True, "whole again in the pool");
            Assert.That(UnitView(_hero).Facing, Is.EqualTo(Facing.Right));

            // The next body, in the same view, lies still.
            Kill(_other);
            DrawAtAlpha(1f);
            Assert.That(BodyView(BodyOf(_other)), Is.SameAs(view), "precondition: the same view");
            var frames = _rig.ShippedBodyOf(_sim, _other).Die.Frames;
            Assert.That(view.Body.sprite, Is.SameAs(frames[frames.Length - 1]));
        }

        /// <summary>The player looks at the location only as the member gets up, some time after the newest tick.</summary>
        [TestCase(0f)]
        [TestCase(0.6f)]
        public void FirstSeenRising_RightFrame(float alpha)
        {
            var strangers = _sim.CreateGroup(_sim.Hire("stranger", "warrior"));
            _sim.SendGroup(strangers, "cellar");
            _sim.Observe(strangers);
            DrawAtAlpha(1f);
            Kill(_hero);
            _sim.Queue(new ReviveRequest { Character = _hero, Percent = 30 });
            const int left = 3;
            // Handled in the first of them.
            _sim.Tick(1 + RiseTicks - left);
            // A frame of the other location sees the tick first.
            _now += 1f;
            _frame.Observe(_now);
            float seenAt = _now;
            _sim.SetSingleton(new ObservedGroup { Group = _group });

            DrawAt(seenAt + alpha * TickSeconds);

            var view = BodyView(BodyOf(_hero));
            var die = HeroBody().Die;
            Assert.That(_sim.EntityManager.GetComponentData<FallenBody>(BodyOf(_hero)).RiseTick, Is.EqualTo(_sim.CurrentTick + left), "precondition");
            float secondsLeft = (left - alpha) * TickSeconds;
            Assert.That(view.Body.sprite, Is.SameAs(die.Frames[Mathf.FloorToInt(secondsLeft * die.FramesPerSecond)]));
        }

        /// <summary>The one behind lies where a standing one in front would be picked: their frames overlap, the figures don't.</summary>
        [Test]
        public void TryPick_TwoBodiesSideBySide_TheOneUnderTheCursor()
        {
            var (front, back) = LayDown(new float2(6.5f, 6.5f), new float2(7.3f, 7.3f));
            var onBack = _rig.FigureMiddle(back);
            Assert.That(front.Look!.MeasuredFrame.Contains(onBack - (Vector2)front.Position), Is.True, "precondition: the front one's frame is over it");

            AssertPicked(onBack, _other);
            AssertPicked(_rig.FigureMiddle(front), _hero);
        }

        [Test]
        public void TryPick_FiguresOverlap_TheFrontOne()
        {
            var (front, back) = LayDown(new float2(6.5f, 6.5f), new float2(6.6f, 6.6f));
            var shared = _rig.FigureMiddle(front);
            Assert.That(new SpriteFigures().Contains(back.Body.sprite, shared - (Vector2)back.Position), Is.True, "precondition: the cursor is on both");

            AssertPicked(shared, _hero);
        }

        [Test]
        public void TryPick_AboveTheLyingFigure_Nobody()
        {
            var (front, _) = LayDown(new float2(6.5f, 6.5f), new float2(12.5f, 12.5f));
            // Where the head of a standing one is.
            var head = new Vector2(0f, 45f / 64f);
            Assert.That(front.Look!.MeasuredFrame.Contains(head), Is.True, "precondition: a standing one is picked there");
            var above = (Vector2)front.Position + head;

            Assert.That(_frame.Bodies.TryPick(above, out var picked), Is.False);
            Assert.That(picked, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void TryPick_FacingLeft_TheMirroredFigure()
        {
            StepHero(new float2(-0.5f, 0f), 3);
            Kill(_hero);
            DrawAt(_now + 10f);
            var view = BodyView(BodyOf(_hero));
            Assert.That(view.Facing, Is.EqualTo(Facing.Left), "precondition: it fell facing left");
            var side = OnOneSideOnly(view.Body.sprite);

            AssertPicked((Vector2)view.Position + new Vector2(-side.x, side.y), _hero);
            Assert.That(_frame.Bodies.TryPick((Vector2)view.Position + side, out _), Is.False, "where it would lie facing right");
        }

        [Test]
        public void TryPick_NoBodies_NoAllocation()
        {
            Assert.That(_frame.Bodies.Count, Is.Zero, "precondition: no body is drawn");
            var place = (Vector2)UnitView(_hero).Position;

            Assert.That(() => { _frame.Bodies.TryPick(place, out _); }, Is.Not.AllocatingGCMemory());
            Assert.That(_frame.Bodies.TryPick(place, out _), Is.False);
        }

        [Test]
        public void TryPick_BodyDrawn_NoAllocation()
        {
            var (front, _) = LayDown(new float2(6.5f, 6.5f), new float2(12.5f, 12.5f));
            var place = _rig.FigureMiddle(front);
            // The figure is read once.
            AssertPicked(place, _hero);

            Assert.That(() => { _frame.Bodies.TryPick(place, out _); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Sync_BodyRising_NoAllocation()
        {
            Kill(_hero);
            float start = Raise(_hero);
            Assert.That(_frame.Bodies.RisingCount, Is.EqualTo(1), "precondition");

            for (int i = 1; i < RiseTicks; i++)
            {
                _sim.Tick();
                _now = start + i * TickSeconds;
                _frame.Observe(_now);
                Assert.That(() => _frame.Sync(_now), Is.Not.AllocatingGCMemory());
            }

            Assert.That(_frame.Bodies.RisingCount, Is.EqualTo(1), "it was getting up all the while");
        }

        [Test]
        public void Sync_BodiesLying_NoAllocation()
        {
            // One body lying in the watched field, one in the cellar.
            var strangers = _sim.CreateGroup(_sim.Hire("s1", "warrior"), _sim.Hire("s2", "warrior"));
            _sim.SendGroup(strangers, "cellar");
            Kill(_sim.FindCharacter("s1"));
            float diedAt = Kill(_hero);
            Assert.That(_sim.Bodies(), Has.Length.EqualTo(2), "precondition: two bodies");
            var die = HeroBody().Die;
            DrawAt(diedAt + die.Frames.Length / die.FramesPerSecond + 1f);
            Assert.That(_frame.Bodies.Count, Is.EqualTo(1), "precondition: the field's body is drawn");
            Assert.That(_frame.Bodies.FallingCount, Is.EqualTo(0), "precondition: the fall is over");
            int walks = _frame.Bodies.Walks;

            for (int i = 0; i < 3; i++)
            {
                _sim.Tick();
                _now += 1f;
                _frame.Observe(_now);
                Assert.That(_frame.Clock.IsNewTick, Is.True, "precondition: a new tick");
                Assert.That(() => _frame.Sync(_now), Is.Not.AllocatingGCMemory());
            }

            Assert.That(_frame.Bodies.Walks, Is.EqualTo(walks + 3), "every new tick walked the bodies");
            Assert.That(_frame.Bodies.Count, Is.EqualTo(1));
        }

        [Test]
        public void Sync_NoBodies_NoAllocation()
        {
            Assert.That(_sim.Bodies(), Is.Empty, "precondition: no body anywhere");
            int walks = _frame.Bodies.Walks;

            for (int i = 0; i < 3; i++)
            {
                _sim.Tick();
                _now += 1f;
                _frame.Observe(_now);
                Assert.That(_frame.Clock.IsNewTick, Is.True, "precondition: a new tick");
                Assert.That(() => _frame.Sync(_now), Is.Not.AllocatingGCMemory());
            }

            Assert.That(_frame.Bodies.Walks, Is.EqualTo(walks), "an empty body query is never walked");
        }

        /// <summary>Kills a character in the next tick and draws that tick's first frame; the frame's time.</summary>
        private float Kill(Entity character)
        {
            _sim.RequestDamage(character, 100000);
            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(character), Is.True, "precondition: fallen");
            float diedAt = _now + 1f;
            DrawAt(diedAt);
            return diedAt;
        }

        /// <summary>The hero and the other die at these places and lie still; the hero's place is the one drawn in front.</summary>
        private (UnitView Hero, UnitView Other) LayDown(float2 heroPlace, float2 otherPlace)
        {
            _sim.Teleport(_hero, heroPlace);
            _sim.Teleport(_other, otherPlace);
            _sim.RequestDamage(_hero, 100000);
            _sim.RequestDamage(_other, 100000);
            _sim.Tick();
            DrawAt(_now + 1f);
            DrawAt(_now + 10f);
            return (BodyView(BodyOf(_hero)), BodyView(BodyOf(_other)));
        }

        private void AssertPicked(Vector2 viewPoint, Entity expected)
        {
            Assert.That(_frame.Bodies.TryPick(viewPoint, out var picked), Is.True, "on a body");
            Assert.That(picked, Is.EqualTo(expected));
        }

        /// <summary>A point of the sprite's figure, in the sprite's space, whose mirror image is off it.</summary>
        private Vector2 OnOneSideOnly(Sprite sprite)
        {
            var figures = new SpriteFigures();
            var bounds = sprite.bounds;
            const int steps = 40;
            for (int y = 1; y < steps; y++)
            {
                for (int x = 1; x < steps; x++)
                {
                    var point = new Vector2(Mathf.Lerp(bounds.min.x, bounds.max.x, x / (float)steps), Mathf.Lerp(bounds.min.y, bounds.max.y, y / (float)steps));
                    if (figures.Contains(sprite, point) && !figures.Contains(sprite, new Vector2(-point.x, point.y)))
                    {
                        return point;
                    }
                }
            }

            throw new AssertionException($"{sprite.name} is the same on both sides.");
        }

        /// <summary>A dead character, lying still, starts to get up in the next tick; that tick's first frame, its time.</summary>
        private float Raise(Entity character)
        {
            DrawAt(_now + 10f);
            _sim.Queue(new ReviveRequest { Character = character, Percent = 30 });
            _sim.Tick();
            float start = _now + 1f;
            DrawAt(start);
            Assert.That(_sim.EntityManager.GetComponentData<FallenBody>(BodyOf(character)).IsRising, Is.True, "precondition: it gets up");
            return start;
        }

        /// <summary>The rest of a rise, a frame a tick, to the one its unit stands in.</summary>
        private void StandUp(float start)
        {
            for (int i = 1; i <= RiseTicks; i++)
            {
                _sim.Tick();
                DrawAt(start + i * TickSeconds);
            }
        }

        /// <summary>The selection and the camera after the frame's views, in the loop's order.</summary>
        private void SyncFollow(Selection selection, CameraRig camera)
        {
            selection.Sync();
            camera.Sync();
        }

        private void StepHero(float2 step, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                _sim.Teleport(_hero, _sim.LocalPosition(_hero) + step);
                _sim.Tick();
                DrawAtAlpha(0.5f);
            }
        }

        private void DrawAt(float time)
        {
            _now = time;
            _frame.Observe(time);
            _frame.Sync(time);
        }

        private void DrawAtAlpha(float alpha)
        {
            _now += 1f;
            _frame.Observe(_now);
            _frame.Sync(_now + alpha * TickSeconds);
        }

        private Entity BodyOf(Entity character)
        {
            var body = _sim.EntityManager.GetComponentData<Fallen>(character).Body;
            Assert.That(body, Is.Not.EqualTo(Entity.Null), $"{character} has a body");
            return body;
        }

        private UnitView BodyView(Entity body)
        {
            Assert.That(_frame.Bodies.TryGetView(body, out var view), Is.True, $"{body} has a view");
            return view!;
        }

        private UnitView UnitView(Entity unit)
        {
            Assert.That(_frame.Units.TryGetView(unit, out var view), Is.True, $"{unit} has a view");
            return view!;
        }

        private VisibleUnit FindVisible(Entity entity)
        {
            foreach (var unit in _frame.Units.Visible)
            {
                if (unit.Entity == entity)
                {
                    return unit;
                }
            }

            throw new AssertionException($"{entity} is not visible.");
        }

        /// <summary>A body with its hair instead of its helmet, on a frame of its die clip, and nothing of a standing unit.</summary>
        private void AssertBareheaded(UnitView view, int frame)
        {
            Assert.That(IsShown(view, UnitLayer.Helmet), Is.False, "no helmet");
            Assert.That(IsShown(view, UnitLayer.Hair), Is.True, "its hair");
            Assert.That(view.Renderers[(int)UnitLayer.Hair].sprite, Is.SameAs(view.LayerClips[(int)UnitLayer.Hair]!.Die.Frames[frame]), "lying with it");
            Assert.That(view.Renderers[(int)UnitLayer.OffHand].sprite, Is.SameAs(view.LayerClips[(int)UnitLayer.OffHand]!.Die.Frames[frame]), "its shield falls with it");
            Assert.That(view.Shadow.enabled, Is.False, "no shadow");
            Assert.That(view.HealthBar.gameObject.activeSelf, Is.False, "no health bar");
        }

        private bool IsShown(UnitView view, UnitLayer layer)
        {
            return view.Renderers[(int)layer].enabled;
        }

        /// <summary>The hero's look: its appearance's body (the male and female bodies are drawn apart).</summary>
        private BodyLook HeroBody()
        {
            return _rig.ShippedBodyOf(_sim, _hero);
        }


        private BodyLook Rat()
        {
            Assert.That(_rig.Assets.TryGetEnemy(new ContentId("rat"), out var asset), Is.True);
            return asset!.Look;
        }

        private ItemAsset Item(string key)
        {
            Assert.That(_rig.Assets.TryGetItem(new ContentId(key), out var asset), Is.True, key);
            return asset!;
        }

        private int ActiveViewCount()
        {
            int count = 0;
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                count += child.gameObject.activeSelf ? 1 : 0;
            }

            return count;
        }
    }
}
