using NUnit.Framework;
using Pit.Sim.Roster;
using Unity.Collections;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Roster
{
    /// <summary>A character's name: the trim and the empty check HireRule and the tavern window share.</summary>
    public sealed class CharacterNamesTests
    {
        [Test]
        public void Trim_SpacesOnly_Empty_NoAllocation()
        {
            var names = new CharacterNames();
            FixedString64Bytes spaces = "   ";
            FixedString64Bytes padded = "  Ann Marie ";
            FixedString64Bytes empty = default;

            Assert.That(names.Trim(spaces).Length, Is.EqualTo(0));
            Assert.That(names.IsEmpty(spaces), Is.True);
            Assert.That(names.IsEmpty(empty), Is.True);
            Assert.That(names.Trim(padded).ToString(), Is.EqualTo("Ann Marie"), "only the spaces around it go");
            Assert.That(names.IsEmpty(padded), Is.False);
            Assert.That(names.Trim(new FixedString64Bytes("Олег")).ToString(), Is.EqualTo("Олег"), "a name of several-byte letters stays whole");

            Assert.That(() => { names.Trim(padded); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { names.IsEmpty(spaces); }, Is.Not.AllocatingGCMemory());
        }
    }
}
