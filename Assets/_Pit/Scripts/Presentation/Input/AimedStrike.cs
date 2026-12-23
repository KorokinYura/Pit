using Pit.Sim.Combat;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// The player strikes with the aimed skill: a click in the world or its slot again. Where a wall stands in a shot's way
    /// (<see cref="AimedPlace.IsBlocked"/>, the red shape) nothing is sent, so nothing can come of it later: the reason is said
    /// in the simulation's words, and the aiming goes on. Anywhere else the skill is used and the aiming ends, whatever the
    /// simulation then says.
    /// </summary>
    public sealed class AimedStrike
    {
        private readonly Aiming _aiming;
        private readonly AimedPlaceReader _places;
        private readonly CharacterOrders _orders;
        private readonly Rejections _rejections;

        public AimedStrike(Aiming aiming, AimedPlaceReader places, CharacterOrders orders, Rejections rejections)
        {
            _aiming = aiming;
            _places = places;
            _orders = orders;
            _rejections = rejections;
        }

        /// <summary>Strikes at the ground under a screen point; false when nothing is aimed.</summary>
        public bool TryStrike(Vector2 screenPosition)
        {
            if (!_aiming.IsOn)
            {
                return false;
            }

            if (IsBlocked(screenPosition))
            {
                _rejections.Say(ShotLine.NotClear);
            }
            else
            {
                _aiming.Strike(screenPosition);
            }

            return true;
        }

        /// <summary>Strikes under the cursor; over the UI it does nothing and the aiming goes on.</summary>
        public void StrikeAtCursor()
        {
            if (!_aiming.IsOverUi)
            {
                TryStrike(_aiming.Cursor);
            }
        }

        /// <summary>
        /// Whether the shape is red with the cursor there, read as the shape's drawing reads it, from the character and the camera
        /// as they are on the screen: one ray, for a shot only. A tick may have taken the character away since the aiming was last
        /// synced; then nothing of it is read.
        /// </summary>
        private bool IsBlocked(Vector2 screenPosition)
        {
            return _orders.TakesOrders(_aiming.Character) && _places.TryRead(screenPosition, out var place) && place.IsBlocked;
        }
    }
}
