using NUnit.Framework;
using Pit.Tests.Support;
using Pit.UI.Common;

namespace Pit.Tests.UI
{
    public sealed class UiScaleTests
    {
        [TestCase(1080, 540, 2)]
        [TestCase(768, 540, 1)]
        [TestCase(2160, 540, 4)]
        [TestCase(400, 540, 1)]
        [TestCase(1440, 540, 2)]
        public void UiScale_WholeNumber_AtLeastOne(int height, int reference, int expected)
        {
            using var stage = new UiStage();
            stage.Config.ReferenceHeight = reference;

            Assert.That(new UiScale(stage.Config, stage.Scaler).ScaleFor(height), Is.EqualTo(expected));
        }

        [Test]
        public void Sync_ScalesTheCanvasWhenTheHeightChanges()
        {
            using var stage = new UiStage();
            var scale = new UiScale(stage.Config, stage.Scaler);

            scale.Sync(1080);
            Assert.That(stage.Scaler.scaleFactor, Is.EqualTo(2f));
            scale.Sync(2160);
            Assert.That(stage.Scaler.scaleFactor, Is.EqualTo(4f));
            stage.Scaler.scaleFactor = 7f;
            scale.Sync(2160);
            Assert.That(stage.Scaler.scaleFactor, Is.EqualTo(7f), "the same height writes nothing");
        }
    }
}
