using Pit.Sim.Combat;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// The player strikes with the aimed skill: by a click in the world, and nothing else. A click that can't be a use sends
    /// nothing, so nothing can come of it later: the reason is said, and the aiming goes on. Aimed at a place that is where a wall
    /// stands in a shot's way (<see cref="AimedPlace.IsBlocked"/>, the red shape, said in the simulation's words); aimed at a unit,
    /// where the click names nobody (<see cref="AimedUnitReader"/>): the player picks the target, never the game. Otherwise the
    /// skill is used and the aiming ends, whatever the simulation then says.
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

            // A tick may have taken the character away since the aiming was last synced; then nothing of it is read.
            if (!_orders.TakesOrders(_aiming.Character))
            {
                _aiming.Lose();
            }
            else if (_aiming.Kind == AimKind.Unit)
            {
                StrikeUnit(screenPosition);
            }
            else
            {
                StrikePlace(screenPosition);
            }

            return true;
        }

        /// <summary>
        /// Whether the shape is red there is read as the shape's drawing reads it, from the character and the camera as they are on
        /// the screen: one ray, for a shot only.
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

        private void StrikeUnit(Vector2 screenPosition)
        {
            if (_units.TryRead(screenPosition, out var unit, out string? refusal))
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
