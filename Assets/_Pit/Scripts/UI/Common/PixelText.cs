using TMPro;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// Keeps the glyphs of the single-line text beside it on whole canvas units, which centering by half an odd width
    /// breaks, and can ring them with a color, one unit wide. Not for texts of several lines: it shifts all glyphs by what
    /// the first one is off by, and a centered line is off by its own amount.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class PixelText : MonoBehaviour
    {
        private const int QuadVertices = 4;
        // The text itself and its ring: the eight copies around it.
        private const int Copies = 9;

        private TMP_Text? _text;
        private Color32 _ringColor;
        private bool _isRinged;

        /// <summary>Draws a ring of this color round every glyph from now on.</summary>
        public void Ring(Color color)
        {
            _ringColor = color;
            _isRinged = true;
            if (_text != null)
            {
                _text.SetVerticesDirty();
            }
        }

        private void OnEnable()
        {
            _text = GetComponent<TMP_Text>();
            _text.OnPreRenderText += OnMeshMade;
        }

        private void OnDisable()
        {
            if (_text != null)
            {
                _text.OnPreRenderText -= OnMeshMade;
            }
        }

        /// <summary>Before each upload of the text's mesh, which TextMeshPro has just filled anew.</summary>
        private void OnMeshMade(TMP_TextInfo info)
        {
            ref var mesh = ref info.meshInfo[0];
            // A text cut by the ellipsis counts one quad more than TextMeshPro sized the buffer for, which can end right
            // there once the ring has sized it. TextMeshPro wrote nothing past the buffer; vertexCount stays as counted.
            // When the buffer ends exactly there, the ellipsis quad it counted is lost: neither drawn nor ringed.
            int count = Mathf.Min(mesh.vertexCount, mesh.vertices.Length);
            if (count == 0)
            {
                return;
            }

            Settle(mesh.vertices, count);
            if (_isRinged)
            {
                AddRing(ref mesh, count);
            }
        }

        private void Settle(Vector3[] vertices, int count)
        {
            // The font's glyphs are whole units apart, so what the first one is off by, all are.
            var off = new Vector3(Mathf.Round(vertices[0].x) - vertices[0].x, Mathf.Round(vertices[0].y) - vertices[0].y, 0f);
            for (int i = 0; i < count; i++)
            {
                vertices[i] += off;
            }
        }

        private void AddRing(ref TMP_MeshInfo mesh, int count)
        {
            int total = count * Copies;
            if (mesh.vertices.Length < total)
            {
                mesh.ResizeMeshInfo(total / QuadVertices);
            }

            var ringColor = _ringColor;
            ringColor.a = mesh.colors32[0].a;
            // The last copy, the text itself, is drawn over the others. The first one is written in place, so it goes last.
            for (int copy = Copies - 1; copy >= 0; copy--)
            {
                bool isText = copy == Copies - 1;
                var offset = isText ? Vector3.zero : OffsetOf(copy);
                for (int i = 0; i < count; i++)
                {
                    int target = copy * count + i;
                    mesh.vertices[target] = mesh.vertices[i] + offset;
                    mesh.uvs0[target] = mesh.uvs0[i];
                    mesh.uvs2[target] = mesh.uvs2[i];
                    mesh.colors32[target] = isText ? mesh.colors32[i] : ringColor;
                }
            }

            mesh.vertexCount = total;
        }

        /// <summary>The eight steps around a point.</summary>
        private Vector3 OffsetOf(int copy)
        {
            int cell = copy < 4 ? copy : copy + 1;
            return new Vector3(cell % 3 - 1, cell / 3 - 1, 0f);
        }
    }
}
