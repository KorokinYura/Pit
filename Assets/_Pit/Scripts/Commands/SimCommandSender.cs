using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Commands
{
    /// <summary>
    /// Creates request entities in the simulation world on the main thread. Each call is a structural change and so a
    /// sync point for running jobs, which is fine for the rare commands a player gives.
    /// </summary>
    public sealed class SimCommandSender : ISimCommandSender
    {
        private readonly World _world;

        public SimCommandSender(World world)
        {
            _world = world;
        }

        public void Hire(FixedString64Bytes name, ContentId classId)
        {
            Send(new HireCharacterRequest { Name = name, ClassId = classId });
        }

        public void CreateGroup(IReadOnlyList<Entity> characters)
        {
            var entityManager = _world.EntityManager;
            var request = entityManager.CreateEntity(typeof(CreateGroupRequest), typeof(CreateGroupRequestMember));
            var members = entityManager.GetBuffer<CreateGroupRequestMember>(request);
            foreach (var character in characters)
            {
                members.Add(new CreateGroupRequestMember { Character = character });
            }
        }

        public void DisbandGroup(Entity group)
        {
            Send(new DisbandGroupRequest { Group = group });
        }

        public void SendGroup(Entity group, ContentId locationId)
        {
            Send(new SendGroupRequest { Group = group, LocationId = locationId });
        }

        public void RecallGroup(Entity group)
        {
            Send(new RecallGroupRequest { Group = group });
        }

        public void RejoinGroup(Entity group)
        {
            Send(new RejoinGroupRequest { Group = group });
        }

        public void ObserveGroup(Entity group)
        {
            Send(new ObserveGroupRequest { Group = group });
        }

        public void OrderMove(Entity character, float2 position)
        {
            Send(new ManualMoveRequest { Character = character, Position = position });
        }

        public void OrderAttack(Entity character, Entity target)
        {
            Send(new ManualAttackRequest { Character = character, Target = target });
        }

        public void SetControlMode(Entity character, ControlMode mode)
        {
            Send(new SetControlModeRequest { Character = character, Mode = mode });
        }

        private void Send<T>(T request) where T : unmanaged, IComponentData
        {
            var entity = _world.EntityManager.CreateEntity(ComponentType.ReadWrite<T>());
            _world.EntityManager.SetComponentData(entity, request);
        }
    }
}
