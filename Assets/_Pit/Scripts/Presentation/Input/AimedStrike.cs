using Pit.Sim.Combat;
using Pit.Sim.Content;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// The player strikes with the aimed skill: a click in the world or its slot again. A click that can't be a use sends nothing,
    /// so nothing can come of it later: the reason is said, and the aiming goes on. Aimed at a place that is where a wall stands
    /// in a shot's way (<see cref="AimedPlace.IsBlocked"/>, the red shape, said in the simulation's words), for its slot too;
    /// aimed at a unit, where the click names nobody (<see cref="AimedUnitReader"/>). Its slot again is used at once there, for the
    /// simulation to pick somebody, except over a body it can't raise, since a raising costs a scroll or a long cast. Otherwise the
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

            if (!TakesOrders())
            {
                _aiming.Lose();
            }
            else if (_aiming.Kind == AimKind.Unit)
            {
                StrikeUnit(screenPosition);
            }
            else
            {
                StrikePlace(screenPosition, isClick: true);
            }

            return true;
        }

        /// <summary>
        /// The aimed slot again: strikes the ground under the cursor, and over the UI does nothing and the aiming goes on; or uses
        /// the slot on whom a click there would take, preferred and not binding (<see cref="SkillAim.IsPreferred"/>), over a body it
        /// can't raise only says why, and else, also over the UI, uses it with nobody named.
        /// </summary>
        public void StrikeAtCursor()
        {
            if (_aiming.IsOn && _aiming.Kind == AimKind.Unit)
            {
                StrikeUnitAtCursor();
            }
            else if (_aiming.IsOn && !_aiming.IsOverUi)
            {
                if (TakesOrders())
                {
                    StrikePlace(_aiming.Cursor, isClick: false);
                }
                else
                {
                    _aiming.TryCancel();
                }
            }
        }

        /// <summary>
        /// Whether the shape is red there is read as the shape's drawing reads it, from the character and the camera as they are on
        /// the screen: one ray, for a shot only.
        /// </summary>
        private void StrikePlace(Vector2 screenPosition, bool isClick)
        {
            if (_places.TryRead(screenPosition, out var place) && place.IsBlocked)
            {
                _rejections.Say(ShotLine.NotClear);
            }
            else
            {
                _aiming.StrikePlace(screenPosition, isClick);
            }
        }

        private void StrikeUnitAtCursor()
        {
            var named = Entity.Null;
            string? refusal = null;
            if (!_aiming.IsOverUi && TakesOrders())
            {
                _units.TryRead(_aiming.Cursor, out named, out refusal);
            }

            if (refusal != null && _aiming.Target == SkillTarget.FallenAlly)
            {
                _rejections.Say(refusal);
            }
            else
            {
                _aiming.StrikeUnit(named, isPreferred: true);
            }
        }

        private void StrikeUnit(Vector2 screenPosition)
        {
            if (_units.TryRead(screenPosition, out var unit, out string? refusal))
            {
                _aiming.StrikeUnit(unit, isPreferred: false);
            }
            else
            {
                _rejections.Say(refusal ?? _units.NobodyThere);
            }
        }

        /// <summary>A tick may have taken the character away since the aiming was last synced; then nothing of it is read.</summary>
        private bool TakesOrders()
        {
            return _orders.TakesOrders(_aiming.Character);
        }
    }
}
