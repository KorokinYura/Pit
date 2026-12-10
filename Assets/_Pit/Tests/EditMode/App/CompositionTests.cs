using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using VContainer;

namespace Pit.Tests.App
{
    public sealed class CompositionTests
    {
        [Test]
        public void Container_ResolvesCommandSender()
        {
            using var world = new World("DI");
            var builder = new ContainerBuilder();
            new SimInstaller(world).Install(builder);
            using var container = builder.Build();

            Assert.That(container.Resolve<ISimCommandSender>(), Is.TypeOf<SimCommandSender>());
        }

        [Test]
        public void CommandSenders_LiveInCommandsAssembly()
        {
            Assert.That(typeof(ISimCommandSender).Assembly.GetName().Name, Is.EqualTo("Pit.Commands"));
            Assert.That(typeof(IItemCommandSender).Assembly.GetName().Name, Is.EqualTo("Pit.Commands"));
        }

        [Test]
        public void SaveLocation_CommandLineOverride()
        {
            var location = new SaveLocation();

            Assert.That(location.ChooseDirectory(new[] { "Unity.exe", "-pitSaveDir", "X:/tmp" }, "default"), Is.EqualTo("X:/tmp"));
            Assert.That(location.ChooseDirectory(new[] { "Unity.exe" }, "default"), Is.EqualTo("default"));
            Assert.That(location.ChooseDirectory(new[] { "Unity.exe", "-pitSaveDir" }, "default"), Is.EqualTo("default"));
            Assert.That(location.ChooseDirectory(new[] { "Unity.exe", "-pitSaveDir", "" }, "default"), Is.EqualTo("default"));
            Assert.That(location.ChooseDirectory(new[] { "Unity.exe", "-pitSaveDir", "  " }, "default"), Is.EqualTo("default"));
        }

        [Test]
        public void Hire_CreatesRequestEntity()
        {
            using var world = new World("DI");

            new SimCommandSender(new SimRequestWriter(world)).Hire("a", new ContentId("warrior"));

            using var query = world.EntityManager.CreateEntityQuery(typeof(HireCharacterRequest));
            Assert.That(query.CalculateEntityCount(), Is.EqualTo(1));
        }

        [Test]
        public void EveryCommand_CreatesItsRequestWithItsValues()
        {
            using var world = new World("DI");
            var entityManager = world.EntityManager;
            var sender = new SimCommandSender(new SimRequestWriter(world));
            var group = entityManager.CreateEntity();
            var character = entityManager.CreateEntity();
            var target = entityManager.CreateEntity();

            sender.CreateGroup(new[] { character });
            sender.DisbandGroup(group);
            sender.SendGroup(group, new ContentId("arena"));
            sender.RecallGroup(group);
            sender.ObserveGroup(group);
            sender.OrderMove(character, new float2(3f, 4f));
            sender.OrderAttack(character, target);
            sender.SetControlMode(character, ControlMode.Manual);
            sender.UseSkillBarSlot(character, 3, new ContentId("battle_cry"), new ContentId("rage_potion"));

            Assert.That(OnlyMember(entityManager).Character, Is.EqualTo(character));
            Assert.That(Request<DisbandGroupRequest>(entityManager).Group, Is.EqualTo(group));
            var send = Request<SendGroupRequest>(entityManager);
            Assert.That(send.Group, Is.EqualTo(group));
            Assert.That(send.LocationId, Is.EqualTo(new ContentId("arena")));
            Assert.That(Request<RecallGroupRequest>(entityManager).Group, Is.EqualTo(group));
            Assert.That(Request<ObserveGroupRequest>(entityManager).Group, Is.EqualTo(group));
            var move = Request<ManualMoveRequest>(entityManager);
            Assert.That(move.Character, Is.EqualTo(character));
            Assert.That(move.Position, Is.EqualTo(new float2(3f, 4f)));
            var attack = Request<ManualAttackRequest>(entityManager);
            Assert.That(attack.Character, Is.EqualTo(character));
            Assert.That(attack.Target, Is.EqualTo(target));
            var mode = Request<SetControlModeRequest>(entityManager);
            Assert.That(mode.Character, Is.EqualTo(character));
            Assert.That(mode.Mode, Is.EqualTo(ControlMode.Manual));
            var use = Request<UseSkillBarSlotRequest>(entityManager);
            Assert.That(use.Character, Is.EqualTo(character));
            Assert.That(use.Slot, Is.EqualTo(3));
            Assert.That(use.SkillId, Is.EqualTo(new ContentId("battle_cry")));
            Assert.That(use.ItemId, Is.EqualTo(new ContentId("rage_potion")));
        }

        [Test]
        public void HeldRequests_WaitUntilReleased()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var requests = new SimRequestWriter(sim.World);
            var sender = new SimCommandSender(requests);

            requests.Hold();
            sender.CreateGroup(new[] { hero });
            sender.SetControlMode(hero, ControlMode.Manual);
            sim.Tick(3);
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, Is.EqualTo(Entity.Null), "held");
            Assert.That(sim.EntityManager.GetComponentData<Control>(hero).Mode, Is.EqualTo(ControlMode.Auto), "held");

            requests.Release();
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetComponentData<Control>(hero).Mode, Is.EqualTo(ControlMode.Manual));
            sender.RecallGroup(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            using var recalls = sim.EntityManager.CreateEntityQuery(typeof(RecallGroupRequest));
            Assert.That(recalls.CalculateEntityCount(), Is.EqualTo(1), "after the release requests are written as usual");
        }

        [Test]
        public void SentHire_IsProcessedBySimulation()
        {
            using var sim = new SimTestWorld();

            new SimCommandSender(new SimRequestWriter(sim.World)).Hire("a", new ContentId("warrior"));
            sim.Tick();

            Assert.That(sim.CountEntitiesWith<Character>(), Is.EqualTo(1));
        }

        [Test]
        public void SentCommands_DriveAGroupIntoALocationAndBack()
        {
            using var sim = new SimTestWorld();
            var sender = new SimCommandSender(new SimRequestWriter(sim.World));
            var hero = sim.Hire("a", "warrior");

            sender.CreateGroup(new[] { hero });
            sim.Tick();
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            sender.SendGroup(group, new ContentId("arena"));
            sender.ObserveGroup(group);
            sender.SetControlMode(hero, ControlMode.Manual);
            sim.Tick();
            sender.OrderMove(hero, sim.ToWorld("arena", new float2(1.5f, 4.5f)));
            sim.Tick(20);

            Assert.That(math.distance(sim.LocalPosition(hero), new float2(1.5f, 4.5f)), Is.LessThan(0.15f));
            sender.RecallGroup(group);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
        }

        [Test]
        public void TimestepSystem_FollowsConfig()
        {
            using var world = new World("Timestep");
            var fixedStep = world.GetOrCreateSystemManaged<FixedStepSimulationSystemGroup>();
            var initialization = world.GetOrCreateSystemManaged<InitializationSystemGroup>();
            var timestep = world.GetOrCreateSystemManaged<SimTimestepSystem>();
            initialization.AddSystemToUpdateList(timestep);
            var config = world.EntityManager.CreateEntity(typeof(SimConfig));
            world.EntityManager.SetComponentData(config, new TestConfig().CreateSimConfig());

            initialization.Update();
            Assert.That(fixedStep.Timestep, Is.EqualTo(0.1f).Within(1e-6f));

            // A rebaked config with another rate applies on the next frame.
            var faster = new TestConfig().CreateSimConfig();
            faster.TicksPerSecond = 20;
            world.EntityManager.SetComponentData(config, faster);
            initialization.Update();
            Assert.That(fixedStep.Timestep, Is.EqualTo(0.05f).Within(1e-6f));
        }

        private T Request<T>(EntityManager entityManager) where T : unmanaged, IComponentData
        {
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            return query.GetSingleton<T>();
        }

        private CreateGroupRequestMember OnlyMember(EntityManager entityManager)
        {
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<CreateGroupRequest>());
            var members = entityManager.GetBuffer<CreateGroupRequestMember>(query.GetSingletonEntity());
            Assert.That(members.Length, Is.EqualTo(1));
            return members[0];
        }
    }
}
