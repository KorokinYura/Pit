using NUnit.Framework;
using Pit.Core.Characters;

namespace Pit.Core.Tests.Characters;

public class SkillBarTests
{
    [Test] public void EmptySlot_CannotLoop() { var b = new SkillBar(); b.SetLooped(3, true); Assert.That(b.IsLooped(3), Is.False); }

    [Test] public void LoopedInOrder()
    {
        var b = new SkillBar(); b.Set(0, "a"); b.Set(2, "c"); b.Set(1, "b");
        b.SetLooped(2, true); b.SetLooped(0, true);
        Assert.That(b.LoopedSkillsInOrder(), Is.EqualTo(new[] { "a", "c" }));
    }

    [Test] public void SetNull_ClearsLoop()
    {
        var b = new SkillBar(); b.Set(0, "a"); b.SetLooped(0, true);
        b.Set(0, null);
        Assert.That(b.SkillAt(0), Is.Null);
        Assert.That(b.IsLooped(0), Is.False);
        b.Set(0, "a");
        Assert.That(b.IsLooped(0), Is.False);
    }
}
