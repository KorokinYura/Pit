using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// The player aims a skill with the mouse: a skill that goes to a place (SkillBlob.IsAimed) waits here from its slot's use
    /// to the strike, one at a time, and the simulation knows nothing of it until then. A strike sends the ground under the
    /// cursor as it is: the simulation cuts it to the skill's reach. <see cref="AimedPlaceReader"/> reads what is drawn
    /// meanwhile, and <see cref="AimedStrike"/> decides whether a click there strikes. It also says which enemy or
    /// which dead member's body the cursor names for a skill that takes one.
    /// </summary>
    public sealed class Aiming
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly CharacterOrders _orders;
        private readonly Controls _controls;
        private readonly WorldPointer _pointer;
        private readonly EntityQuery _contentQuery;
        private SkillBarSlot _seen;

        public Aiming(World world, WatchedLocation watched, Selection selection, CharacterOrders orders, Controls controls, WorldPointer pointer)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _selection = selection;
            _orders = orders;
            _controls = controls;
            _pointer = pointer;
            // Owned by the world and disposed with it.
            _contentQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        public bool IsOn { get; private set; }

        /// <summary>Who aims; read only while <see cref="IsOn"/>, as <see cref="Slot"/> and <see cref="SkillId"/>.</summary>
        public Entity Character { get; private set; }

        /// <summary>The skill-bar slot aimed, by its index in the whole bar.</summary>
        public int Slot { get; private set; }

        public ContentId SkillId => _seen.SkillId;

        /// <summary>Where the mouse was this frame, in screen pixels.</summary>
        public Vector2 Cursor { get; private set; }

        /// <summary>The mouse was over the UI this frame, so it points at nothing in the world.</summary>
        public bool IsOverUi { get; private set; }

        /// <summary>The mouse is at a screen point this frame; both sampled in Update, where "over the UI" is valid.</summary>
        public void Point(Vector2 screenPosition, bool isOverUi)
        {
            Cursor = screenPosition;
            IsOverUi = isOverUi;
        }

        /// <summary>Whether using the slot needs a place: its skill is aimed. An item never is.</summary>
        public bool IsAimed(in SkillBarSlot slot)
        {
            if (!slot.ItemId.IsNone || !TryFind(slot, out var content, out int skill))
            {
                return false;
            }

            return content.Blob.Value.Skills[skill].IsAimed;
        }

        /// <summary>
        /// Starts aiming a slot's skill, in place of the one aimed so far; <paramref name="seen"/> is what the player saw in the
        /// slot. Whoever asks has checked that the skill is aimed and can be used now; a character that takes no orders doesn't aim.
        /// </summary>
        public void Begin(Entity character, int slot, in SkillBarSlot seen)
        {
            if (!_orders.TakesOrders(character))
            {
                return;
            }

            Character = character;
            Slot = slot;
            _seen = seen;
            IsOn = true;
        }

        /// <summary>This very slot is being aimed.</summary>
        public bool IsAt(Entity character, int slot)
        {
            return IsOn && Character == character && Slot == slot;
        }

        /// <summary>
        /// Uses the aimed skill at the ground under a screen point and ends the aiming; nothing when nothing is aimed. The player's
        /// clicks and keys go through <see cref="AimedStrike"/>, which keeps the aiming where the shot is blocked.
        /// </summary>
        public void Strike(Vector2 screenPosition)
        {
            if (TryCancel())
            {
                var place = _watched.Origin + _pointer.GroundAt(screenPosition);
                _orders.UseSlot(Character, Slot, _seen, new SkillAim { Kind = AimKind.Place, Place = place });
            }
        }

        /// <summary>Ends the aiming and sends nothing; false when nothing is aimed.</summary>
        public bool TryCancel()
        {
            bool wasOn = IsOn;
            IsOn = false;
            return wasOn;
        }

        /// <summary>
        /// Whom the cursor names for a slot's skill, an item's included: the enemy under it, for one that takes an enemy
        /// (SkillBlob.TakesNamedEnemy), or the dead member whose body is under it, for one that raises
        /// (<see cref="SkillTarget.FallenAlly"/>); none over the UI, over nothing of that kind and for any other slot.
        /// </summary>
        public SkillAim AimAtUnit(in SkillBarSlot slot)
        {
            if (IsOverUi || !TryFind(slot, out var content, out int index))
            {
                return default;
            }

            ref var skill = ref content.Blob.Value.Skills[index];
            if (skill.Target == SkillTarget.FallenAlly)
            {
                return TryPickFallen(out var member) ? new SkillAim { Kind = AimKind.Unit, Unit = member } : default;
            }

            if (!skill.TakesNamedEnemy)
            {
                return default;
            }

            var hit = _pointer.Pick(Cursor);
            return hit.Kind == PointerHitKind.Enemy ? new SkillAim { Kind = AimKind.Unit, Unit = hit.Unit } : default;
        }

        /// <summary>
        /// The dead member of the watched group whose body is under the cursor, whom a slot that raises names; none over the UI.
        /// The one answer for the key and for the outline that shows it beforehand (<see cref="RaiseHighlight"/>).
        /// </summary>
        public bool TryPickFallen(out Entity member)
        {
            member = Entity.Null;
            return !IsOverUi && _pointer.TryPickBody(Cursor, out member);
        }

        /// <summary>
        /// Ends the aiming when the character takes no orders any more or isn't the selected one, its slot holds something else,
        /// or a modal popup is open. Call after <see cref="Selection.Sync"/> of the same frame. What the bottom bar knows, the
        /// skill's cooldown, gear and mana, it ends itself.
        /// </summary>
        public void Sync()
        {
            if (IsOn && (_controls.IsModal || _selection.Selected != Character || !_orders.TakesOrders(Character) || !IsInSlot()))
            {
                IsOn = false;
            }
        }

        private bool IsInSlot()
        {
            var bar = _entityManager.GetBuffer<SkillBarSlot>(Character, isReadOnly: true);
            return Slot < bar.Length && bar[Slot].SkillId == _seen.SkillId && bar[Slot].ItemId == _seen.ItemId;
        }

        /// <summary>The skill the slot uses, its own or its item's, by its index in the content; false for an empty slot and without content.</summary>
        private bool TryFind(in SkillBarSlot slot, out ContentDatabase content, out int skill)
        {
            skill = -1;
            if (!_contentQuery.TryGetSingleton(out content))
            {
                return false;
            }

            ref var blob = ref content.Blob.Value;
            var skillId = blob.UsedSkill(slot.SkillId, slot.ItemId);
            if (!skillId.IsNone)
            {
                skill = blob.FindSkill(skillId);
            }

            return skill >= 0;
        }
    }
}
