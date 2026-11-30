using NUnit.Framework;
using Pit.Core.Content;

namespace Pit.Core.Tests.Content;

public class ContentDbTests
{
    [Test] public void Lookup_ReturnsDef() => Assert.That(TestContent.Create().Enemy("rat").XpReward, Is.EqualTo(20));

    [Test] public void UnknownId_Throws() => Assert.That(() => TestContent.Create().Skill("nope"), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("nope"));

    [Test]
    public void DuplicateId_Throws()
    {
        var db = TestContent.Create();
        Assert.That(() => db.Add(db.Item("rat_tail")), Throws.ArgumentException);
    }
}
