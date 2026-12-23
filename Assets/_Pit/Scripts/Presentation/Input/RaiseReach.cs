using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Whether the key of a slot that raises would raise a dead member with the cursor on its body: what the light on it goes by.
    /// Judged as the simulation judges the key (RaiseTargets.PickByHand): CombatRules.ReachOf from where the user stands in the
    /// newest tick, not from its drawn feet, which trail it. Reads the world only.
    /// </summary>
    public sealed class RaiseReach
    {
        private readonly EntityManager _entityManager;
        private readonly CharacterOrders _orders;
        private readonly EntityQuery _contentQuery;
        private readonly EntityQuery _rulesQuery;

        public RaiseReach(World world, CharacterOrders orders)
        {
            _entityManager = world.EntityManager;
            _orders = orders;
            // Owned by the world and disposed with it.
            _contentQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _rulesQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<CombatRules>());
        }

        /// <summary>
        /// The user takes the player's orders and has on its skill bar a skill that raises, or an item that does and that it still
        /// carries, whose requirements its gear meets (<see cref="SkillRequirements"/>) and whose reach covers the member's body.
        /// The cooldown and the mana don't matter: waiting cures them, as it doesn't a wrong weapon. The member is one of the
        /// user's group, as <see cref="Units.Bodies.TryPick"/> finds it.
        /// </summary>
        public bool WouldRaise(Entity user, Entity member)
        {
            if (!_orders.TakesOrders(user)
                || !TryFindPlace(member, out var place)
                || !_contentQuery.TryGetSingleton<ContentDatabase>(out var content)
                || !_rulesQuery.TryGetSingleton<CombatRules>(out var rules))
            {
                return false;
            }

            var body = new UnitBody(_entityManager.GetComponentData<LocalTransform>(user).Position.xy, _entityManager.GetComponentData<BodyRadius>(user).Value);
            var stats = _entityManager.GetComponentData<FinalStats>(user).Value;
            var requirements = default(SkillRequirements);
            var inventory = new InventoryEditor(_entityManager.GetBuffer<InventorySlot>(user, isReadOnly: true), content.Blob);
            ref var blob = ref content.Blob.Value;
            var gear = requirements.GearOf(_entityManager.GetBuffer<EquipmentSlot>(user, isReadOnly: true), ref blob);
            foreach (var slot in _entityManager.GetBuffer<SkillBarSlot>(user, isReadOnly: true))
            {
                var skillId = blob.UsedSkill(slot.SkillId, slot.ItemId);
                int index = skillId.IsNone ? -1 : blob.FindSkill(skillId);
                if (index < 0 || blob.Skills[index].Target != SkillTarget.FallenAlly)
                {
                    continue;
                }

                if ((slot.ItemId.IsNone || inventory.CountOf(slot.ItemId) > 0)
                    && requirements.AreMet(ref blob.Skills[index], gear)
                    && rules.ReachOf(ref blob.Skills[index], stats).IsInRange(body, new UnitBody(place, 0f)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Where a fallen member's body lies (a world position); false for one that lives, has no body or already gets up.</summary>
        private bool TryFindPlace(Entity member, out float2 place)
        {
            place = default;
            if (!_entityManager.HasComponent<Fallen>(member) || !_entityManager.IsComponentEnabled<Fallen>(member))
            {
                return false;
            }

            var body = _entityManager.GetComponentData<Fallen>(member).Body;
            if (!_entityManager.HasComponent<FallenBody>(body) || _entityManager.GetComponentData<FallenBody>(body).IsRising)
            {
                return false;
            }

            place = _entityManager.GetComponentData<LocalTransform>(body).Position.xy;
            return true;
        }
    }
}
