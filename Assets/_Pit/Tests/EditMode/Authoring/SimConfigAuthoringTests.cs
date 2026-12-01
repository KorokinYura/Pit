using NUnit.Framework;
using Pit.Authoring;
using Pit.Tests.Support;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;

namespace Pit.Tests.Authoring
{
    /// <summary>The authoring defaults are the plan's values, the same ones the tests run with.</summary>
    public sealed class SimConfigAuthoringTests
    {
        private GameObject? _gameObject;
        private SimConfigAuthoring _authoring = null!;
        private readonly TestConfig _expected = new TestConfig();

        [SetUp]
        public void CreateAuthoring()
        {
            _gameObject = new GameObject("config");
            _authoring = _gameObject.AddComponent<SimConfigAuthoring>();
        }

        [TearDown]
        public void DestroyAuthoring()
        {
            Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void Defaults_MatchTestConfig()
        {
            Assert.That(_authoring.CreateSimConfig(), Is.EqualTo(_expected.CreateSimConfig()));
            Assert.That(_authoring.CreateStatRules(), Is.EqualTo(_expected.CreateStatRules()));
            Assert.That(_authoring.CreateCombatRules(), Is.EqualTo(_expected.CreateCombatRules()));
            Assert.That(_authoring.CreateEffectRules(), Is.EqualTo(_expected.CreateEffectRules()));
            Assert.That(_authoring.CreateLevelingRules(), Is.EqualTo(_expected.CreateLevelingRules()));
            Assert.That(_authoring.CreateMovementRules(), Is.EqualTo(_expected.CreateMovementRules()));
            Assert.That(_authoring.CreateDecisionRules(), Is.EqualTo(_expected.CreateDecisionRules()));
        }

        [Test]
        public void PhysicsStep_HasNoGravity()
        {
            var step = _authoring.CreatePhysicsStep();
            Assert.That(step.Gravity, Is.EqualTo(float3.zero));
            Assert.That(step.SimulationType, Is.EqualTo(SimulationType.UnityPhysics));
        }

        [Test]
        public void ZeroSeed_StillGivesValidRandom()
        {
            _authoring.RandomSeed = 0;
            Assert.That(_authoring.CreateRandom().Value.state, Is.Not.EqualTo(0u));
        }
    }
}
