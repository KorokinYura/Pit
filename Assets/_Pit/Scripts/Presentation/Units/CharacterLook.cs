using System;
using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>How a character is drawn, as <see cref="UnitStyler.ChooseCharacter"/> chose it. Its gear is valid until the next choice.</summary>
    public readonly ref struct CharacterLook
    {
        public readonly BodyLook Body;
        /// <summary>The body's color.</summary>
        public readonly Color Tint;
        /// <summary>What each layer shows over the body, by <see cref="UnitLayer"/> value.</summary>
        public readonly ReadOnlySpan<WornGear> Gear;

        public CharacterLook(BodyLook body, Color tint, ReadOnlySpan<WornGear> gear)
        {
            Body = body;
            Tint = tint;
            Gear = gear;
        }
    }
}
