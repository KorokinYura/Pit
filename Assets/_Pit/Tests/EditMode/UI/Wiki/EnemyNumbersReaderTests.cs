using NUnit.Framework;
using Pit.Sim.Content;
using Pit.UI.Wiki;
using Unity.Entities;

namespace Pit.Tests.UI.Wiki
{
    public sealed class EnemyNumbersReaderTests
    {
        [Test]
        public void ContentNotBakedYet_IsAllZero()
        {
            using var world = new World("no content");
            world.EntityManager.CreateSingleton(new ContentDatabase());

            Assert.That(new EnemyNumbersReader(world).Of(new ContentId("rat")), Is.EqualTo(default(EnemyNumbers)));
        }
    }
}
