using Pit.Sim.Combat;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// The player strikes with the aimed skill: by a click in the world, or on a member's entry on the group panel while the
    /// skill is for an ally or a dead member, and nothing else. A click that can't be a use sends nothing, so nothing can come of
    /// it later: the reason is said, and the aiming goes on. Aimed at a place that is where, within the range, a wall stands in a
    /// shot's way (<see cref="AimedPlace.IsBlocked"/>, the red shape, said in the simulation's words); aimed at a unit, where the
    /// click names nobody (<see cref="AimedUnitReader"/>): the player picks the target, never the game. Otherwise the skill is
    /// used and the aiming ends, whatever the simulation then says.
    /// </summary>
    public sealed class AimedStrike
    {
        private readonly Aiming _aiming;
        private readonly AimedPlaceReader _places;
        private readonly AimedUnitReader _units;
        private readonly CharacterOrders _orders;
        private readonly Rejections _rejections;

        public AimedStrike(Aiming aiming, AimedPlaceReader places, AimedUnitReader units, CharacterOrders orders, Rejections rejections)
        {
            _aiming = aiming;
            _places = places;
            _units = units;
            _orders = orders;
            _rejections = rejections;
        }

        /// <summary>
        /// A click at a screen point strikes the ground there, or the unit there that the slot names. False when nothing is aimed; true
        /// also when it only said why not, so the click does nothing else.
        /// </summary>
        public bool TryStrike(Vector2 screenPosition)
        {
            if (!_aiming.IsOn)
            {
                return false;
            }

            if (!CanStrike())
            {
                return true;
            }

            if (_aiming.Kind == AimKind.Unit)
            {
                StrikeUnit(_units.TryRead(screenPosition, out var unit, out string? refusal), unit, refusal);
            }
            else
            {
                StrikePlace(screenPosition);
            }

            return true;
        }

        /// <summary>
        /// A click on a member's entry on the group panel strikes that member as a click on its figure does. False when the click is
        /// not an aiming's (<see cref="Aiming.TakesMembers"/>); true also when it only said why not, and for one held back because it
        /// was meant for the aiming that has just ended, so the click does nothing else.
        /// </summary>
        public bool TryStrikeMember(Entity member)
        {
            if (!_aiming.TakesMembers)
            {
                return false;
            }

            if (_aiming.IsOn && CanStrike())
            {
                StrikeUnit(_units.TryRead(member, out var unit, out string? refusal), unit, refusal);
            }

            return true;
        }

        /// <summary>
        /// Whether the aiming character still takes orders; the aiming ends when it doesn't. A tick may have taken it away since the
        /// aiming was last synced; then nothing of it is read.
        /// </summary>
        private bool CanStrike()
        {
            bool takesOrders = _orders.TakesOrders(_aiming.Character);
            if (!takesOrders)
            {
                _aiming.Lose();
            }

            return takesOrders;
        }

        /// <summary>
        /// Whether the shape is red there is read as the shape's drawing reads it, from the character and the camera as they are on
        /// the screen: one ray, for a skill that needs a line, within its range only.
        /// </summary>
        private void StrikePlace(Vector2 screenPosition)
        {
            if (_places.TryRead(screenPosition, out var place) && place.IsBlocked)
            {
                _rejections.Say(ShotLine.NotClear);
            }
            else
            {
                _aiming.StrikePlace(screenPosition);
            }
        }

        /// <summary>By the reader's answer: strikes whom the click names, or says why it names nobody.</summary>
        private void StrikeUnit(bool isNamed, Entity unit, string? refusal)
        {
            if (isNamed)
            {
                _aiming.StrikeUnit(unit);
            }
            else
            {
                _rejections.Say(refusal ?? _units.NobodyThere);
            }
        }
    }
}
