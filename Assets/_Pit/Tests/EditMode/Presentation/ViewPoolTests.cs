using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class ViewPoolTests
    {
        private const int MostMade = 10010;

        private readonly List<FakeView> _made = new List<FakeView>();
        private ViewPool<FakeView> _pool = null!;

        [SetUp]
        public void CreatePool()
        {
            _made.Clear();
            _pool = new ViewPool<FakeView>(Create, new ViewDestroyer());
        }

        [TearDown]
        public void DisposePool()
        {
            _pool.Dispose();
        }

        [Test]
        public void Prewarm_MakesHiddenViews_GetTakesThem()
        {
            const int count = 3;

            _pool.Prewarm(count);

            Assert.That(_made, Has.Count.EqualTo(count));
            Assert.That(_made.Any(view => view.Root.activeSelf), Is.False, "hidden");
            var taken = Enumerable.Range(0, count).Select(_ => _pool.Get()).ToList();
            Assert.That(taken, Is.EquivalentTo(_made), "each of them once, and none made");
            Assert.That(taken.All(view => view.Root.activeSelf), Is.True, "shown when taken");
        }

        [Test]
        public void Prewarm_Twice_KeepsCount()
        {
            _pool.Prewarm(3);
            _pool.Prewarm(3);
            Assert.That(_made, Has.Count.EqualTo(3));

            _pool.Prewarm(1);
            Assert.That(_made.All(view => view.Root != null), Is.True, "never fewer than before");

            _pool.Prewarm(5);
            Assert.That(_made, Has.Count.EqualTo(5));
        }

        /// <summary>The count is of hidden views: one in use is not there for the next hit.</summary>
        [Test]
        public void Prewarm_WithATakenView_LeavesItShownAndDoesNotCountIt()
        {
            var taken = _pool.Get();

            _pool.Prewarm(2);

            Assert.That(taken.Root.activeSelf, Is.True);
            Assert.That(_made, Has.Count.EqualTo(3));
            Assert.That(_made.Count(view => !view.Root.activeSelf), Is.EqualTo(2));
        }

        /// <summary>The pool keeps 10000 views at most and destroys the rest: the prewarm still ends.</summary>
        [Test]
        public void Prewarm_PastThePoolsSize_Ends()
        {
            const int count = 10001;

            _pool.Prewarm(count);

            Assert.That(_made, Has.Count.EqualTo(count));
        }

        [Test]
        public void Dispose_AfterPrewarm_DestroysAll()
        {
            _pool.Prewarm(3);
            _pool.Get();

            _pool.Dispose();

            Assert.That(_made, Has.Count.EqualTo(3), "precondition: the taken one is of them");
            Assert.That(_made.All(view => view.Root == null), Is.True);
        }

        private FakeView Create()
        {
            // Fails a prewarm that never ends, instead of hanging the run.
            Assert.That(_made, Has.Count.LessThan(MostMade));
            var view = new FakeView(new GameObject("View"));
            _made.Add(view);
            return view;
        }

        private sealed class FakeView : IView
        {
            public FakeView(GameObject root)
            {
                Root = root;
            }

            public GameObject Root { get; }
        }
    }
}
