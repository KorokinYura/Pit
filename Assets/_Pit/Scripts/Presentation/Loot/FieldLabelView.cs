using Pit.Presentation.PixelFont;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.Presentation.Loot
{
    /// <summary>
    /// The drawn object of one name on the field: a <see cref="PixelText"/> over its plate. Plain data:
    /// <see cref="FieldLabelFactory"/> builds and writes it, whoever shows it sizes and places it.
    /// </summary>
    public sealed class FieldLabelView : IView
    {
        public FieldLabelView(GameObject root, PixelText text, SpriteRenderer plate)
        {
            Root = root;
            Text = text;
            Plate = plate;
        }

        /// <summary>The middle of the plate's lower edge, in the view root's space; scaled so that one unit is one em.</summary>
        public GameObject Root { get; }

        public PixelText Text { get; }

        public SpriteRenderer Plate { get; }

        /// <summary>The item and count a ground item's name was written for; a count of 0 before the first and for any other name.</summary>
        public ContentId ItemId { get; set; }

        public int Count { get; set; }

        /// <summary>The plate's width in font pixels.</summary>
        public float Width { get; set; }

        /// <summary>The place last written to <see cref="Root"/>; zero, as a new object's, before the first.</summary>
        public Vector3 Position { get; set; }
    }
}
