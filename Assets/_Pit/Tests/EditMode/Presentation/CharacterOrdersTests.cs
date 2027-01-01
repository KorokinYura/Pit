using NUnit.Framework;
using Pit.Commands;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Presentation
{
    public sealed class CharacterOrdersTests
    {
        private SimTestWorld _sim = null!;
        private WatchedLocation _watched = null!;
        private CharacterOrders _orders = null!;
        private Entity _hero;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            // Character decisions stay on: they turn manual orders into movement and attacks.
            _sim.DisableSystem<EnemyDecisionSystem>();
            _watched = new WatchedLocation(_sim.World);
            _orders = new CharacterOrders(_sim.World, new SimCommandSender(new SimRequestWriter(_sim.World)), _watched);
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "arena");
            _sim.Observe(group);
            _watched.Refresh();
            Assert.That(_watched.IsLocation, Is.True, "precondition: the arena is watched");
            Assert.That(ModeOf(_hero), Is.EqualTo(ControlMode.Auto), "precondition: a new character is on autobattle");
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        [Test]
        public void MoveTo_AutoCharacter_SendsNothing()
        {
            _orders.MoveTo(_hero, new float2(5.5f, 4.5f));

            Assert.That(_sim.CountEntitiesWith<SetControlModeRequest>(), Is.EqualTo(0));
            Assert.That(_sim.CountEntitiesWith<ManualMoveRequest>(), Is.EqualTo(0));
            _sim.Tick();
            Assert.That(ModeOf(_hero), Is.EqualTo(ControlMode.Auto));
        }

        [Test]
        public void Attack_AutoCharacter_SendsNothing()
        {
            var rat = _sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));

            _orders.Attack(_hero, rat);

            Assert.That(_sim.CountEntitiesWith<SetControlModeRequest>(), Is.EqualTo(0));
            Assert.That(_sim.CountEntitiesWith<ManualAttackRequest>(), Is.EqualTo(0));
            _sim.Tick();
            Assert.That(ModeOf(_hero), Is.EqualTo(ControlMode.Auto));
        }

        [Test]
        public void ToggleAuto_ThenMoveTo_Moves()
        {
            var target = new float2(5.5f, 4.5f);
            _orders.ToggleAuto(_hero);
            _sim.Tick();

            _orders.MoveTo(_hero, target);
            _sim.Tick();

            Assert.That(ModeOf(_hero), Is.EqualTo(ControlMode.Manual));
            var order = _sim.EntityManager.GetComponentData<ManualOrder>(_hero);
            Assert.That(order.Kind, Is.EqualTo(ManualOrderKind.Move));
            Assert.That(math.distance(order.Position, _watched.Origin + target), Is.LessThan(1e-5f));
            _sim.Tick(50);
            Assert.That(math.distance(_sim.LocalPosition(_hero), target), Is.LessThan(0.2f), $"hero at {_sim.LocalPosition(_hero)}");
        }

        [Test]
        public void MoveTo_ManualCharacter_SendsOnlyTheMove()
        {
            _sim.SetControlMode(_hero, ControlMode.Manual);

            _orders.MoveTo(_hero, new float2(5.5f, 4.5f));

            Assert.That(_sim.CountEntitiesWith<SetControlModeRequest>(), Is.EqualTo(0));
            Assert.That(_sim.CountEntitiesWith<ManualMoveRequest>(), Is.EqualTo(1));
        }

        [Test]
        public void Attack_ManualCharacter_SetsAttackOrder()
        {
            _sim.SetControlMode(_hero, ControlMode.Manual);
            var rat = _sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));

            _orders.Attack(_hero, rat);
            _sim.Tick();

            var order = _sim.EntityManager.GetComponentData<ManualOrder>(_hero);
            Assert.That(order.Kind, Is.EqualTo(ManualOrderKind.Attack));
            Assert.That(order.Target, Is.EqualTo(rat));
        }

        [Test]
        public void Follow_OnlyOnManual([Values(ControlMode.Auto, ControlMode.Manual)] ControlMode mode)
        {
            var ally = _sim.Hire("ally", "warrior");
            _sim.SetControlMode(_hero, mode);

            _orders.Follow(_hero, ally);

            Assert.That(_sim.CountEntitiesWith<SetControlModeRequest>(), Is.EqualTo(0));
            Assert.That(_sim.CountEntitiesWith<ManualFollowRequest>(), Is.EqualTo(mode == ControlMode.Manual ? 1 : 0));
            if (mode == ControlMode.Manual)
            {
                var request = _sim.GetSingleton<ManualFollowRequest>();
                Assert.That((request.Character, request.Ally), Is.EqualTo((_hero, ally)));
            }
        }

        [Test]
        public void Approach_OnlyUnderManualControl([Values(ControlMode.Manual, ControlMode.Auto)] ControlMode mode)
        {
            var npc = _sim.EntityManager.CreateEntity();
            _sim.SetControlMode(_hero, mode);

            _orders.Approach(_hero, npc);

            Assert.That(_sim.CountEntitiesWith<ManualApproachRequest>(), Is.EqualTo(mode == ControlMode.Manual ? 1 : 0));
            if (mode == ControlMode.Manual)
            {
                var request = _sim.GetSingleton<ManualApproachRequest>();
                Assert.That((request.Character, request.Target), Is.EqualTo((_hero, npc)));
            }
        }

        [Test]
        public void UseSlot_AutoCharacter_SendsNothing()
        {
            _orders.UseSlot(_hero, 0, BattleCry(), default);

            Assert.That(_sim.CountEntitiesWith<UseSkillBarSlotRequest>(), Is.EqualTo(0));
        }

        [Test]
        public void UseSlot_ManualCharacter_SendsWhatWasSeen()
        {
            _sim.SetControlMode(_hero, ControlMode.Manual);

            _orders.UseSlot(_hero, 2, BattleCry(), new SkillAim { Kind = AimKind.Place, Place = new float2(3f, 4f) });

            var request = _sim.GetSingleton<UseSkillBarSlotRequest>();
            Assert.That((request.Character, request.Slot, request.SkillId, request.ItemId), Is.EqualTo((_hero, 2, new ContentId("battle_cry"), default(ContentId))));
            Assert.That((request.Aim.Kind, request.Aim.Place), Is.EqualTo((AimKind.Place, new float2(3f, 4f))));
        }

        /// <summary>Also for one that takes no orders: the simulation says why, so the click isn't lost.</summary>
        [Test]
        public void UseBagItem_Always_SendsTheItem([Values(ControlMode.Auto, ControlMode.Manual)] ControlMode mode, [Values] bool isInHub)
        {
            var character = isInHub ? ManualInHub() : _hero;
            _sim.SetControlMode(character, mode);

            _orders.UseBagItem(character, new ContentId("rage_potion"), new SkillAim { Kind = AimKind.Unit, Unit = _hero });

            var request = _sim.GetSingleton<UseBagItemRequest>();
            Assert.That((request.Character, request.ItemId, request.Aim.Kind, request.Aim.Unit), Is.EqualTo((character, new ContentId("rage_potion"), AimKind.Unit, _hero)));
        }

        [Test]
        public void Stop_OnlyOnManual([Values(ControlMode.Auto, ControlMode.Manual)] ControlMode mode)
        {
            _sim.SetControlMode(_hero, mode);

            _orders.Stop(_hero);

            Assert.That(_sim.CountEntitiesWith<SetControlModeRequest>(), Is.Zero);
            Assert.That(_sim.CountEntitiesWith<ManualStopRequest>(), Is.EqualTo(mode == ControlMode.Manual ? 1 : 0));
        }

        [Test]
        public void ToggleAuto_FlipsMode()
        {
            _orders.ToggleAuto(_hero);
            _sim.Tick();

            Assert.That(ModeOf(_hero), Is.EqualTo(ControlMode.Manual));

            _orders.ToggleAuto(_hero);
            _sim.Tick();

            Assert.That(ModeOf(_hero), Is.EqualTo(ControlMode.Auto));
        }

        [Test]
        public void TakesOrders_HubCharacterOnManual_False()
        {
            var pooled = ManualInHub();
            Assert.That(_orders.TakesOrders(pooled), Is.False, "the arena watched");

            WatchHub();

            Assert.That(_orders.TakesOrders(pooled), Is.False, "the hub view");
        }

        [Test]
        public void TakesOrders_UnwatchedGroupOrDead_False()
        {
            _sim.SetControlMode(_hero, ControlMode.Manual);
            Assert.That(_orders.TakesOrders(_hero), Is.True, "precondition");

            WatchHub();
            Assert.That(_orders.TakesOrders(_hero), Is.False, "its group is not watched");

            _sim.Observe(_sim.EntityManager.GetComponentData<GroupMember>(_hero).Group);
            _watched.Refresh();
            Assert.That(_orders.TakesOrders(_hero), Is.True, "precondition: watched again");
            _sim.EntityManager.SetComponentEnabled<Dead>(_hero, true);
            Assert.That(_orders.TakesOrders(_hero), Is.False, "dead");
        }

        [Test]
        public void UseSlot_HubCharacter_SendsNothing()
        {
            var pooled = ManualInHub();
            WatchHub();

            _orders.UseSlot(pooled, 0, BattleCry(), default);

            Assert.That(_sim.CountEntitiesWith<UseSkillBarSlotRequest>(), Is.EqualTo(0));
        }

        [Test]
        public void ToggleAuto_HubCharacter_Sends()
        {
            var pooled = ManualInHub();
            WatchHub();

            _orders.ToggleAuto(pooled);
            _sim.Tick();

            Assert.That(ModeOf(pooled), Is.EqualTo(ControlMode.Auto));
        }

        private Entity ManualInHub()
        {
            var pooled = _sim.Hire("pooled", "warrior");
            _sim.SetControlMode(pooled, ControlMode.Manual);
            Assert.That(ModeOf(pooled), Is.EqualTo(ControlMode.Manual), "precondition");
            return pooled;
        }

        private void WatchHub()
        {
            _sim.Observe(Entity.Null);
            _watched.Refresh();
        }

        private SkillBarSlot BattleCry()
        {
            return new SkillBarSlot { SkillId = new ContentId("battle_cry"), IsLooped = true };
        }

        private ControlMode ModeOf(Entity character)
        {
            return _sim.EntityManager.GetComponentData<Control>(character).Mode;
        }
    }
}
