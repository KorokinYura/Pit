using System.Text;
using NUnit.Framework;
using Pit.UI.Common;

namespace Pit.Tests.UI
{
    /// <summary>
    /// TMP ends a noparse at any closing tag named noparse, whatever its case, a space or a value after the name
    /// ("&lt;/noparse &gt;", "&lt;/NOPARSE x&gt;", "&lt;/noparse=1&gt;"): words holding one are split after "&lt;/nopars" by a
    /// closed and reopened noparse, so it is no tag (Task 8 review).
    /// </summary>
    public sealed class RawTextTests
    {
        [TestCase("plain", "<noparse>plain</noparse>")]
        [TestCase("a</noparse>b", "<noparse>a</nopars</noparse><noparse>e>b</noparse>")]
        [TestCase("a</noparse >b", "<noparse>a</nopars</noparse><noparse>e >b</noparse>")]
        [TestCase("a</noparse=1>b", "<noparse>a</nopars</noparse><noparse>e=1>b</noparse>")]
        [TestCase("a</NOPARSE x>b</NoParse", "<noparse>a</NOPARS</noparse><noparse>E x>b</NoPars</noparse><noparse>e</noparse>")]
        public void Append_SplitsEveryNoparseEnd(string words, string written)
        {
            Assert.That(default(RawText).Append(new StringBuilder("x"), words).ToString(), Is.EqualTo("x" + written));
        }

        [Test]
        public void Append_Empty_WritesNothing()
        {
            Assert.That(default(RawText).Append(new StringBuilder("x"), "").ToString(), Is.EqualTo("x"));
        }

        [TestCase("Slash", "Slash")]
        [TestCase("a<b", "<noparse>a<b</noparse>")]
        [TestCase("a</noparse x>", "<noparse>a</nopars</noparse><noparse>e x></noparse>")]
        public void AppendName_NoparseOnlyWithAMarkupStart(string name, string written)
        {
            Assert.That(default(RawText).AppendName(new StringBuilder(), name).ToString(), Is.EqualTo(written));
        }
    }
}
