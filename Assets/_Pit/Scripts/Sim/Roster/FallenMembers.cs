using Pit.Sim.Locations;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Records, into a command buffer, a member's fall and its return. CharacterFactory adds Fallen disabled at hire; from
    /// then on this is the only code that enables or disables Fallen and makes or destroys bodies, except
    /// GroupRestorer.RestoreFallen, which after a load restores Fallen.Tick with no body (the body comes with the group's
    /// send). Built in OnUpdate from a read-only Fallen lookup.
    /// </summary>
    public struct FallenMembers
    {
        private EntityCommandBuffer _commands;
        private ComponentLookup<Fallen> _fallen;

        public FallenMembers(EntityCommandBuffer commands, ComponentLookup<Fallen> fallen)
        {
            _commands = commands;
            _fallen = fallen;
        }

        /// <summary>
        /// The character falls at <paramref name="tick"/>, its body lying at <paramref name="position"/> in the location; a
        /// member on its way back to its group is on its way no more. A death passes the current tick; a group sent right
        /// after a load passes its dead member's restored tick, so the wait for Rejoin goes on.
        /// </summary>
        public void Fall(Entity character, uint tick, int locationIndex, float2 position)
        {
            var body = _commands.CreateEntity();
            _commands.AddComponent(body, new FallenBody { Character = character });
            _commands.AddComponent(body, LocalTransform.FromPosition(new float3(position, 0f)));
            _commands.AddSharedComponent(body, new LocationId { Index = locationIndex });
            // A command buffer's new entity is valid from record time and stored as is, with no remap at playback:
            // https://docs.unity3d.com/Packages/com.unity.entities@6.6/manual/systems-entity-command-buffers.html
            _commands.SetComponent(character, new Fallen { Tick = tick, Body = body });
            _commands.SetComponentEnabled<Fallen>(character, true);
            _commands.SetComponentEnabled<Rejoining>(character, false);
        }

        /// <summary>The fallen character's body lies in another place now, in another location too; its fall and its rise go on.</summary>
        public void Move(Entity character, int locationIndex, float2 position)
        {
            var body = _fallen[character].Body;
            _commands.SetSharedComponent(body, new LocationId { Index = locationIndex });
            _commands.SetComponent(body, LocalTransform.FromPosition(new float3(position, 0f)));
        }

        /// <summary>The character is fallen no more; its body, if it has one (none right after a load), is gone.</summary>
        public void Raise(Entity character)
        {
            var fallen = _fallen[character];
            if (fallen.Body != Entity.Null)
            {
                _commands.DestroyEntity(fallen.Body);
            }

            _commands.SetComponent(character, new Fallen { Tick = fallen.Tick });
            _commands.SetComponentEnabled<Fallen>(character, false);
        }
    }
}
