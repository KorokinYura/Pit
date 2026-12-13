using NUnit.Framework;
using Pit.Tests.Support;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    public sealed class PixelTextTests
    {
        private UiStage _ui = null!;

        [SetUp]
        public void CreateStage()
        {
            _ui = new UiStage();
        }

        [TearDown]
        public void DisposeStage()
        {
            _ui.Dispose();
        }

        /// <summary>
        /// TextMeshPro sizes its buffer for the text's characters, then counts one quad more for the ellipsis it puts in
        /// when the text doesn't fit. The ring had fitted the buffer to its own copies, leaving no room for that quad: the
        /// gold, then on the group panel, threw from the second text on (Task 14c's PlayMode failures).
        /// </summary>
        [Test]
        public void Ring_TextCutByEllipsis_InBufferFittedToRing_DrawsWithinBuffer()
        {
            // The gold itself: its place, its font and its ellipsis.
            var text = Object.Instantiate(_ui.Config.TopBarPrefab.Gold, _ui.Canvas.transform, false);
            text.GetComponent<PixelText>().Ring(Color.black);
            text.SetText("50");
            text.ForceMeshUpdate();
            int quads = text.textInfo.meshInfo[0].vertices.Length / 4;
            Assert.That(quads, Is.EqualTo(2 * 9), "the ring fitted the buffer to its copies");

            text.SetText(new string('8', quads));
            Assert.DoesNotThrow(() => text.ForceMeshUpdate());

            Assert.That(text.isTextTruncated, Is.True, "cut by the ellipsis");
            var mesh = text.textInfo.meshInfo[0];
            Assert.That(mesh.vertexCount, Is.LessThanOrEqualTo(mesh.vertices.Length), "drawn within the buffer");
            Assert.That(mesh.colors32[0], Is.EqualTo((Color32)Color.black), "still ringed");
        }
    }
}
