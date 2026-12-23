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
    /// The player aims a skill with the mouse, one at a time: it waits here from its slot's use to the strike, and the
    /// simulation knows nothing of it until then. It is aimed at a place (SkillBlob.IsAimed), and the strike sends the ground
    /// under the cursor as it is, which the simulation cuts to the skill's reach; or at a unit, for a skill or an item that raises
    /// a dead member, and the strike sends that member or nobody. <see cref="AimedPlaceReader"/> and <see cref="AimedUnitReader"/>
    /// read what is drawn meanwhile, and <see cref="AimedStrike"/> decides whether a click strikes. It also says which enemy
    /// the cursor names for a skill on one enemy, which isn't aimed.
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

        /// <summary>The skill the slot uses: its own, or its item's.</summary>
        public ContentId SkillId { get; private set; }

        /// <summary>What it is aimed at, <see cref="AimKind.Place"/> or <see cref="AimKind.Unit"/>; read only while <see cref="IsOn"/>.</summary>
        public AimKind Kind { get; private set; }

        /// <summary>
        /// Whether there is still something to aim at: for a unit, while a body lies here that can be raised; read only while
        /// <see cref="IsOn"/>.
        /// </summary>
        public bool HasTarget => Kind != AimKind.Unit || _pointer.HasBodyToRaise();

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

        /// <summary>
        /// Whether using the slot waits for the player to point: at a place, for a skill that is aimed (an item never goes to one),
        /// or at a dead member, for a skill or an item that raises one, while a body of the watched group lies here to point at.
        /// </summary>
        public bool IsAimed(in SkillBarSlot slot)
        {
            if (!TryFind(slot, out var content, out int skill))
            {
                return false;
            }

            return KindOf(ref content.Blob.Value.Skills[skill]) switch
            {
                AimKind.Place => slot.ItemId.IsNone,
                AimKind.Unit => _pointer.HasBodyToRaise(),
                _ => false,
            };
        }

        /// <summary>
        /// Starts aiming a slot's skill, in place of the one aimed so far; <paramref name="seen"/> is what the player saw in the
        /// slot. Whoever asks has checked that the skill is aimed and can be used now; a character that takes no orders doesn't aim.
        /// </summary>
        public void Begin(Entity character, int slot, in SkillBarSlot seen)
        {
            if (!_orders.TakesOrders(character) || !TryFind(seen, out var content, out int skill))
            {
                return;
            }

            ref var aimed = ref content.Blob.Value.Skills[skill];
            Character = character;
            Slot = slot;
            SkillId = aimed.Id;
            Kind = KindOf(ref aimed);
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
        public void StrikePlace(Vector2 screenPosition)
        {
            if (TryCancel())
            {
                var place = _watched.Origin + _pointer.GroundAt(screenPosition);
                _orders.UseSlot(Character, Slot, _seen, new SkillAim { Kind = AimKind.Place, Place = place });
            }
        }

        /// <summary>
        /// Uses the aimed skill on a unit, or with nobody named (<see cref="Entity.Null"/>), for the simulation to pick, and ends
        /// the aiming; nothing when nothing is aimed. As above, through <see cref="AimedStrike"/>.
        /// </summary>
        public void StrikeUnit(Entity unit)
        {
            if (TryCancel())
            {
                _orders.UseSlot(Character, Slot, _seen, unit == Entity.Null ? default : new SkillAim { Kind = AimKind.Unit, Unit = unit });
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
        /// Whom the cursor names for a slot that is used at once, an item's skill included: the enemy under it, for a skill that
        /// takes one (SkillBlob.TakesNamedEnemy); none over the UI, over anything else and for any other slot.
        /// </summary>
        public SkillAim AimAtUnit(in SkillBarSlot slot)
        {
            if (IsOverUi || !TryFind(slot, out var content, out int skill) || !content.Blob.Value.Skills[skill].TakesNamedEnemy)
            {
                return default;
            }

            var hit = _pointer.Pick(Cursor);
            return hit.Kind == PointerHitKind.Enemy ? new SkillAim { Kind = AimKind.Unit, Unit = hit.Unit } : default;
        }

        /// <summary>
        /// Ends the aiming when the character takes no orders any more or isn't the selected one, its slot holds something else,
        /// or a modal popup is open. Call after <see cref="Selection.Sync"/> of the same frame. What the bottom bar knows, the
        /// skill's cooldown, gear and mana and whether its item is left, it ends itself, and so it does without
        /// <see cref="HasTarget"/>.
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

        /// <summary>What a skill used by hand is aimed at; None for one that goes at once.</summary>
        private AimKind KindOf(ref SkillBlob skill)
        {
            if (skill.IsAimed)
            {
                return AimKind.Place;
            }

            return skill.Target == SkillTarget.FallenAlly ? AimKind.Unit : AimKind.None;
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
