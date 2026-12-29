using TMPro;
using UnityEngine;

namespace Pit.Presentation.PixelFont
{
    /// <summary>A text over the field, made by <see cref="PixelTextFactory"/>: an em of its font is one unit, so the scale of the object it sizes is an em's height.</summary>
    public sealed class PixelText
    {
        private readonly Transform _sized;
        // The scale last written; 0 before the first.
        private float _scale;

        /// <param name="sized">The object that <see cref="Resize"/> scales: the text's own, or one that holds it.</param>
        public PixelText(TextMeshPro mesh, Transform sized)
        {
            Mesh = mesh;
            _sized = sized;
        }

        public TextMeshPro Mesh { get; }

        /// <summary>
        /// Writes the words and builds their mesh. Words wider than <paramref name="width"/> font pixels go into two lines, broken at the
        /// space that leaves the wider one narrowest; the second stands where a single one would. Without a space they stay in one.
        /// </summary>
        public void Write(string words, int width)
        {
            Mesh.text = words;
            Mesh.ForceMeshUpdate();
            int space = MiddleSpace((float)width / Mesh.font.faceInfo.pointSize);
            if (space >= 0)
            {
                Mesh.text = $"{words.Substring(0, space)}\n{words.Substring(space + 1)}";
                Mesh.ForceMeshUpdate();
            }
        }

        /// <summary>The index of the space to break the one line at; -1 when it is no wider than this or has none.</summary>
        private int MiddleSpace(float width)
        {
            var characters = Mesh.textInfo.characterInfo;
            int last = Mesh.textInfo.characterCount - 1;
            int middle = -1;
            float narrowest = last >= 0 ? characters[last].xAdvance - characters[0].origin : 0f;
            if (narrowest <= width)
            {
                return middle;
            }

            for (int i = 1; i < last; i++)
            {
                float wider = Mathf.Max(characters[i].origin - characters[0].origin, characters[last].xAdvance - characters[i].xAdvance);
                if (characters[i].character == ' ' && wider < narrowest)
                {
                    narrowest = wider;
                    middle = characters[i].index;
                }
            }

            return middle;
        }

        /// <summary>Written only when it changes: TextMeshPro uploads a built mesh again when its scale does, so a text gets its scale before its mesh.</summary>
        public void Resize(float scale)
        {
            if (_scale == scale)
            {
                return;
            }

            _scale = scale;
            _sized.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
