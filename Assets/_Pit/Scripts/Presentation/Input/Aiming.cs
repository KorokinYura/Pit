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
    /// The player aims a skill with the mouse, one at a time: it waits here from the use of its slot, or of a consumable in the
    /// bag, to the strike, and the simulation knows nothing of it until then. It is aimed at a place (SkillBlob.IsAimed), and
    /// the strike sends the ground under the cursor as it is, which the simulation cuts to the skill's reach; or at a unit, for
    /// a skill used on one enemy or one ally (SkillBlob.TakesNamedUnit) or one that raises a dead member, and the strike sends
    /// that one. <see cref="AimedPlaceReader"/> and <see cref="AimedUnitReader"/> read what is drawn meanwhile, and
    /// <see cref="AimedStrike"/> decides whether a click strikes.
    /// </summary>
    public sealed class Aiming
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly CharacterOrders _orders;
        private readonly Controls _controls;
        private readonly WorldPointer _pointer;
        private readonly PresentationConfig _config;
        private readonly EntityQuery _contentQuery;
        private SkillBarSlot _seen;
        private float _now;
        private float _heldUntil;
        // The watched group as the aiming began.
        private Entity _group;

        public Aiming(World world, WatchedLocation watched, Selection selection, CharacterOrders orders, Controls controls, WorldPointer pointer, PresentationConfig config)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _selection = selection;
            _orders = orders;
            _controls = controls;
            _pointer = pointer;
            _config = config;
            // Owned by the world and disposed with it.
            _contentQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        public bool IsOn { get; private set; }

        /// <summary>Who aims; read only while <see cref="IsOn"/>, as <see cref="Slot"/>, <see cref="ItemId"/> and <see cref="SkillId"/>.</summary>
        public Entity Character { get; private set; }

        /// <summary>The skill-bar slot aimed, by its index in the whole bar; null for an item aimed from the bag (<see cref="ItemId"/>).</summary>
        public int? Slot { get; private set; }

        /// <summary>The item whose skill is aimed; none for a slot with a skill of its own.</summary>
        public ContentId ItemId => _seen.ItemId;

        /// <summary>The skill aimed: the slot's own, or the item's.</summary>
        public ContentId SkillId { get; private set; }

        /// <summary>What it is aimed at, <see cref="AimKind.Place"/> or <see cref="AimKind.Unit"/>; once it is over, the last one's.</summary>
        public AimKind Kind { get; private set; }

        /// <summary>Whom the aimed skill is for; once the aiming is over, the last one's.</summary>
        public SkillTarget Target { get; private set; }

        /// <summary>The aimed skill is never used on one who knows it (SkillBlob.SkipsItsKnowers); once the aiming is over, the last one's.</summary>
        public bool SkipsItsKnowers { get; private set; }

        /// <summary>
        /// Whether there is still something to aim at: for a skill that raises, while a body lies here that can be raised; any other
        /// is aimed with nobody near too, since units move. Read only while <see cref="IsOn"/>.
        /// </summary>
        public bool HasTarget => Target != SkillTarget.FallenAlly || _pointer.HasBodyToRaise();

        /// <summary>Where the mouse was this frame, in screen pixels.</summary>
        public Vector2 Cursor { get; private set; }

        /// <summary>The mouse was over the UI this frame, so it points at nothing in the world.</summary>
        public bool IsOverUi { get; private set; }

        /// <summary>
        /// Whose entry on the group panel the mouse is on, by what the panel said last (<see cref="PointAtMember"/>), whatever is
        /// aimed; <see cref="Entity.Null"/> for none.
        /// </summary>
        public Entity HoveredMember { get; private set; }

        /// <summary>
        /// Whether a left click on a member's entry is an aiming's: one at an ally or a dead member is on, or has just ended and
        /// holds the clicks that were meant for it (<see cref="HoldsClicks"/>).
        /// </summary>
        public bool TakesMembers => (IsOn || HoldsClicks) && Kind == AimKind.Unit && (Target == SkillTarget.Ally || Target == SkillTarget.FallenAlly);

        /// <summary>
        /// Whether left clicks on the world are held back: an aiming has just ended by a click or by itself, and what the player
        /// clicks now was meant for it (a double click, a click on its way).
        /// </summary>
        public bool HoldsClicks => _now < _heldUntil;

        /// <summary>The frame's time; call first in Update, before the frame's input. Real time: a hand is as fast at any game speed.</summary>
        public void Observe(float unscaledNow)
        {
            _now = unscaledNow;
        }

        /// <summary>The mouse is at a screen point this frame; both sampled in Update, where "over the UI" is valid.</summary>
        public void Point(Vector2 screenPosition, bool isOverUi)
        {
            Cursor = screenPosition;
            IsOverUi = isOverUi;
        }

        /// <summary>
        /// The mouse is on this member's entry on the group panel, or on none any more (<see cref="Entity.Null"/>). The panel tells
        /// it as the event system does, in Update, before the outline of the same frame is drawn.
        /// </summary>
        public void PointAtMember(Entity member)
        {
            HoveredMember = member;
        }

        /// <summary>
        /// Whether using the slot waits for the player to point: at a place, for a skill that is aimed (an item never goes to one),
        /// at an enemy or an ally, for one used on one of them, whoever is near, or at a dead member, for a skill or an item that
        /// raises one, while a body of the watched group lies here to point at.
        /// </summary>
        public bool IsAimed(in SkillBarSlot slot)
        {
            if (!TryFind(slot, out var content, out int skill))
            {
                return false;
            }

            ref var used = ref content.Blob.Value.Skills[skill];
            return KindOf(ref used) switch
            {
                AimKind.Place => slot.ItemId.IsNone,
                AimKind.Unit => used.Target != SkillTarget.FallenAlly || _pointer.HasBodyToRaise(),
                _ => false,
            };
        }

        /// <summary>
        /// Starts aiming a slot's skill, in place of the one aimed so far; <paramref name="seen"/> is what the player saw in the
        /// slot. Whoever asks has checked that the skill is aimed and can be used now; a character that takes no orders doesn't aim.
        /// </summary>
        public void Begin(Entity character, int slot, in SkillBarSlot seen)
        {
            Start(character, slot, seen);
        }

        /// <summary>The same for a consumable of the character's bag, on its bar or not.</summary>
        public void BeginFromBag(Entity character, ContentId itemId)
        {
            Start(character, null, new SkillBarSlot { ItemId = itemId });
        }

        /// <summary>This very item is being aimed from the character's bag.</summary>
        public bool IsFromBag(Entity character, ContentId itemId)
        {
            return IsOn && Character == character && Slot == null && ItemId == itemId;
        }

        /// <summary>This very slot is being aimed.</summary>
        public bool IsAt(Entity character, int slot)
        {
            return IsOn && Character == character && Slot == slot;
        }

        /// <summary>
        /// Uses the aimed skill at the ground under a screen point and ends the aiming; nothing when nothing is aimed. The player's
        /// clicks go through <see cref="AimedStrike"/>, which keeps the aiming where the shot is blocked.
        /// </summary>
        public void StrikePlace(Vector2 screenPosition)
        {
            if (TryEnd())
            {
                var place = _watched.Origin + _pointer.GroundAt(screenPosition);
                Send(new SkillAim { Kind = AimKind.Place, Place = place });
            }
        }

        /// <summary>Uses the aimed skill on a unit and ends the aiming; nothing when nothing is aimed. As above, through <see cref="AimedStrike"/>.</summary>
        public void StrikeUnit(Entity unit)
        {
            if (TryEnd())
            {
                Send(new SkillAim { Kind = AimKind.Unit, Unit = unit });
            }
        }

        /// <summary>
        /// Ends an aiming that can't go on, whatever the player did: a click may be on its way to it, so clicks are held back a
        /// moment (<see cref="HoldsClicks"/>).
        /// </summary>
        public void Lose()
        {
            TryEnd();
        }

        /// <summary>The player calls the aiming off: ends it and sends nothing; false when nothing is aimed.</summary>
        public bool TryCancel()
        {
            bool wasOn = IsOn;
            IsOn = false;
            return wasOn;
        }

        /// <summary>
        /// Ends the aiming when the character takes no orders any more or isn't the selected one, its slot holds something else,
        /// or a modal popup is open. Call after <see cref="Selection.Sync"/> of the same frame. What the bottom bar knows, the
        /// skill's cooldown, gear and mana and whether its item is left, it ends itself, and so it does without
        /// <see cref="HasTarget"/>.
        /// </summary>
        public void Sync()
        {
            if (!IsOn)
            {
                return;
            }

            bool takesOrders = _orders.TakesOrders(Character);
            if (_watched.Group != _group || (takesOrders && _selection.Selected != Character))
            {
                // The player went on to somebody else: the next click is for them.
                TryCancel();
            }
            else if (!takesOrders || _controls.IsModal || (Slot is int slot && !IsInSlot(slot)))
            {
                Lose();
            }
        }

        private void Start(Entity character, int? slot, in SkillBarSlot seen)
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
            Target = aimed.Target;
            SkipsItsKnowers = aimed.SkipsItsKnowers;
            _seen = seen;
            _group = _watched.Group;
            // From here on a click is this aiming's.
            _heldUntil = 0f;
            IsOn = true;
        }

        /// <summary>Sends the aimed use, from its slot or from the bag.</summary>
        private void Send(in SkillAim aim)
        {
            if (Slot is int slot)
            {
                _orders.UseSlot(Character, slot, _seen, aim);
            }
            else
            {
                _orders.UseBagItem(Character, ItemId, aim);
            }
        }

        /// <summary>Ends the aiming and holds back the clicks that follow; false when nothing is aimed.</summary>
        private bool TryEnd()
        {
            bool wasOn = TryCancel();
            if (wasOn)
            {
                _heldUntil = _now + _config.AimClickGuard;
            }

            return wasOn;
        }

        private bool IsInSlot(int slot)
        {
            var bar = _entityManager.GetBuffer<SkillBarSlot>(Character, isReadOnly: true);
            return slot < bar.Length && bar[slot].SkillId == _seen.SkillId && bar[slot].ItemId == _seen.ItemId;
        }

        /// <summary>What a skill used by hand is aimed at; None for one that goes at once.</summary>
        private AimKind KindOf(ref SkillBlob skill)
        {
            if (skill.IsAimed)
            {
                return AimKind.Place;
            }

            return skill.TakesNamedUnit || skill.Target == SkillTarget.FallenAlly ? AimKind.Unit : AimKind.None;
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
