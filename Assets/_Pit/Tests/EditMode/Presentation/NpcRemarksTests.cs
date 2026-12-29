using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.PixelFont;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using TMPro;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// What the outpost's soldiers say. A soldier who speaks by chance stands on the field's cell (5, 5), and the two from across the
    /// road to the closed village, who always do, on (14, 5) and (14, 7); the hero comes up to them and leaves again.
    /// </summary>
    public sealed class NpcRemarksTests
    {
        private const string Soldier = "soldier";
        private const string Guard = "soldier_road";
        private const string OtherGuard = "soldier_shield_road";
        private const string Village = "hub";
        private readonly float2 _away = new float2(1.5f, 15.5f);
        private readonly float2 _bySoldier = new float2(5.5f, 7.5f);
        private readonly float2 _byGuard = new float2(14.5f, 3.5f);
        private readonly float2 _byBothGuards = new float2(12.5f, 6.5f);

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private RosterReader _roster = null!;
        private NpcRemarks _remarks = null!;
        private Entity _hero;
        private Entity _group;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            var content = new TestContent().Create();
            var field = content.Locations.Find(location => location.Key == "field");
            field.Npcs.Add(new NpcDefinition { Key = Soldier, Cell = new int2(5, 5), Faces = new float2(-1f, 0f) });
            field.Npcs.Add(new NpcDefinition { Key = Guard, Cell = new int2(14, 5), Faces = new float2(-1f, 0f) });
            field.Npcs.Add(new NpcDefinition { Key = OtherGuard, Cell = new int2(14, 7), Faces = new float2(-1f, 0f) });
            field.Passages.Add(new PassageDefinition { Position = _byBothGuards, Area = new PassageArea { Min = _byBothGuards, Size = new float2(1f, 1f) }, Target = Village });
            _sim = new SimTestWorld(content);
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _rig.Config.InCombatSeconds = 0f;
            _rig.Config.RemarkChance = 1f;
            _frame = new PresentationFrame(_sim, _rig);
            _roster = _rig.CreateRoster(_sim, _frame.Clock);
            _remarks = CreateRemarks(1);
            _hero = _sim.Hire("hero", "warrior");
            _group = _sim.CreateGroup(_hero);
            _sim.SendGroup(_group, "field");
            _sim.CloseLocation(Village);
            _sim.Observe(_group);
            LookAt(new float2(10f, 7f));
            Go(_away);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _remarks.Dispose();
            _frame.Dispose();
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void SomebodyNear_HearsOneOfItsRemarks_ForItsSeconds()
        {
            Assert.That(_remarks.Shown, Is.Empty, "precondition: nobody is near");

            Go(_bySoldier);
            Assert.That(RemarksOf(Soldier), Does.Contain(_remarks.Shown));
            Assert.That(Drawn().text.Replace('\n', ' '), Is.EqualTo(_remarks.Shown));
            Go(_bySoldier, 3.9f);
            Assert.That(_remarks.Shown, Is.Not.Empty);
            Go(_bySoldier, 0.2f);
            Assert.That(_remarks.Shown, Is.Empty);
            Assert.That(Texts().Where(text => text.isActiveAndEnabled), Is.Empty);
        }

        /// <summary>Three cells from middle to middle.</summary>
        [Test]
        public void Distance([Values(2.9f, 3.1f)] float distance)
        {
            Go(new float2(5.5f, 5.5f + distance));

            Assert.That(_remarks.Shown.Length > 0, Is.EqualTo(distance < 3f));
        }

        /// <summary>One in three times that somebody comes near, on the average; whoever stays near is no new visitor.</summary>
        [Test]
        public void Chance_IsRolledOnceForAnEntry()
        {
            const int Entries = 300;
            _rig.Config.RemarkChance = 1f / 3f;
            _rig.Config.RemarkSeconds = 0f;
            _rig.Config.RemarkSilenceSeconds = 0f;
            int heard = 0;
            for (int i = 0; i < Entries; i++)
            {
                Go(_bySoldier);
                heard += _remarks.Shown.Length > 0 ? 1 : 0;
                Go(_away);
            }

            Assert.That(heard, Is.InRange(70, 130));

            _rig.Config.RemarkChance = 0f;
            Go(_bySoldier);
            _rig.Config.RemarkChance = 1f;
            for (int i = 0; i < 5; i++)
            {
                Go(_bySoldier);
                Assert.That(_remarks.Shown, Is.Empty, "the entry was rolled already");
            }
        }

        [Test]
        public void Silence_AfterItsRemark()
        {
            Go(_bySoldier);
            Go(_away, 5f);

            Go(_bySoldier, 50f);
            Assert.That(_remarks.Shown, Is.Empty, "55 seconds after");

            Go(_away, 6f);
            Assert.That(_remarks.Shown, Is.Empty);
            Go(_bySoldier);
            Assert.That(_remarks.Shown, Is.Not.Empty, "more than 60 seconds after");
        }

        /// <summary>A look at another place and back doesn't make it speak again.</summary>
        [Test]
        public void Silence_OutlastsAnotherLocation_TheTextDoesNot()
        {
            _sim.OpenLocation(Village);
            Go(_bySoldier);

            _sim.Observe(Entity.Null);
            Frame(0.1f);
            Assert.That(_remarks.Shown, Is.Empty, "it went with its place");

            _sim.Observe(_group);
            Go(_bySoldier);
            Assert.That(_remarks.Shown, Is.Empty);
        }

        [Test]
        public void SameRemark_NeverTwiceInARow([Values(Soldier, Guard)] string npc)
        {
            _rig.Config.RemarkSilenceSeconds = 0f;
            var place = npc == Soldier ? _bySoldier : _byGuard;
            var heard = new List<string>();
            for (int i = 0; i < 40; i++)
            {
                Go(place);
                heard.Add(_remarks.Shown);
                Go(_away, 5f);
            }

            Assert.That(heard, Has.None.Empty);
            Assert.That(heard.Zip(heard.Skip(1), (first, second) => first == second), Has.None.True);
            Assert.That(heard.Distinct(), Is.EquivalentTo(RemarksOf(npc)), "all of them, in time");
        }

        /// <summary>The two guards know the same words: over many visits none are heard twice in a row, whoever says them.</summary>
        [Test]
        public void SameWords_NeverTwiceInARow_FromTwoGuards()
        {
            _rig.Config.RemarkSilenceSeconds = 0f;
            Assert.That(RemarksOf(Guard), Is.EqualTo(RemarksOf(OtherGuard)), "precondition");
            var heard = new List<string>();
            for (int i = 0; i < 20; i++)
            {
                Go(_byBothGuards);
                heard.Add(_remarks.Shown);
                Go(_byBothGuards, 5f);
                heard.Add(_remarks.Shown);
                Go(_away, 5f);
            }

            Assert.That(heard, Has.None.Empty);
            Assert.That(heard.Zip(heard.Skip(1), (first, second) => first == second), Has.None.True);
        }

        /// <summary>
        /// Both guards are called at once: one speaks, the other after it, since somebody is still there. One who speaks by chance
        /// doesn't wait.
        /// </summary>
        [Test]
        public void OneAtATime_AnAlwaysNpcWaitsItsTurn([Values] bool isLeaving)
        {
            _rig.Config.RemarkChance = 0f;
            Go(_byBothGuards);
            string first = _remarks.Shown;
            Assert.That(first, Is.Not.Empty, "whatever the chance");
            Assert.That(Texts().Count(text => text.isActiveAndEnabled), Is.EqualTo(1));

            Go(_byBothGuards, 3f);
            Assert.That(_remarks.Shown, Is.EqualTo(first));

            if (isLeaving)
            {
                Go(_away, 0.5f);
            }

            float drawnAt = Drawn().transform.position.y;
            Go(isLeaving ? _away : _byBothGuards, 1.1f);
            Assert.That(_remarks.Shown.Length > 0, Is.EqualTo(!isLeaving));
            if (!isLeaving)
            {
                Assert.That(Drawn().transform.position.y, Is.Not.EqualTo(drawnAt), "over the other's head");
            }

            Go(isLeaving ? _away : _byBothGuards, 5f);
            Go(isLeaving ? _away : _byBothGuards, 70f);
            Assert.That(_remarks.Shown, Is.Empty, "each once for one who stays");
        }

        /// <summary>The road is open, so nobody says it is closed: neither guard, one who was waiting to speak included. The soldier speaks on.</summary>
        [Test]
        public void RoadOpened_ItsGuardsSayNothingMore()
        {
            Go(_byBothGuards);
            Assert.That(RemarksOf(Guard), Does.Contain(_remarks.Shown), "precondition: closed, the other waits");

            _sim.OpenLocation(Village);
            Go(_byBothGuards, 5f);
            Assert.That(_remarks.Shown, Is.Empty, "the one who waited");
            Go(_away, 70f);
            Go(_byBothGuards);
            Assert.That(_remarks.Shown, Is.Empty, "a new visit");

            Go(_away);
            Go(_bySoldier);
            Assert.That(RemarksOf(Soldier), Does.Contain(_remarks.Shown));
        }

        /// <summary>The soldier's visitor comes while a guard speaks: he says nothing, then or later, since that visit was rolled.</summary>
        [Test]
        public void ByChance_AnEntryDuringAnotherRemark_IsMissed()
        {
            Go(_byGuard);
            Assert.That(RemarksOf(Guard), Does.Contain(_remarks.Shown), "precondition");
            _rig.Config.RemarkDistance = 30f;
            for (int i = 0; i < 10; i++)
            {
                Go(_byGuard, 2f);
                Assert.That(RemarksOf(Soldier), Does.Not.Contain(_remarks.Shown), $"step {i}");
            }
        }

        /// <summary>In a fight nobody speaks; afterwards only the guard, who always does, and only while somebody is there.</summary>
        [Test]
        public void NoneInAFight([Values(Soldier, Guard)] string npc)
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(18.5f, 18.5f));
            var place = npc == Soldier ? _bySoldier : _byGuard;
            for (int i = 0; i < 3; i++)
            {
                _sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = _hero });
                Go(place, 1f);
                Assert.That(_roster.Snapshot.Value.Groups[0].InCombat, Is.True, "precondition");
                Assert.That(_remarks.Shown, Is.Empty);
            }

            _sim.EntityManager.SetComponentData(rat, new EnemyTarget());
            Go(place, 1f);
            Go(place, 1f);

            Assert.That(_remarks.Shown.Length > 0, Is.EqualTo(npc == Guard));
        }

        [Test]
        public void DeadCharacter_HearsNothing()
        {
            _sim.Teleport(_hero, _byGuard);
            _sim.RequestDamage(_hero, 100_000);

            Frame(0.1f);
            Frame(0.1f);

            Assert.That(_sim.EntityManager.HasComponent<ManualOrder>(_hero), Is.False, "precondition: dead");
            Assert.That(_remarks.Shown, Is.Empty);
        }

        [Test]
        public void OffTheScreen_SaysNothing_UntilItIsSeen()
        {
            _rig.Scene.Camera.orthographicSize = 1f;
            LookAt(new float2(5.5f, 15.5f));
            Go(_byGuard);
            Assert.That(_remarks.Shown, Is.Empty);

            LookAt(new float2(14.5f, 5.5f));
            Go(_byGuard);
            Assert.That(_remarks.Shown, Is.Not.Empty);
        }

        /// <summary>Only somebody who comes near is a visitor: one who stands there while the camera comes is none, and the entry off the screen was missed.</summary>
        [Test]
        public void ByChance_CameraMovesToASoldierWithAVisitor_SaysNothing()
        {
            _rig.Scene.Camera.orthographicSize = 1f;
            LookAt(new float2(5.5f, 15.5f));
            Go(_bySoldier);
            Assert.That(_remarks.Shown, Is.Empty, "precondition: off the screen");

            LookAt(new float2(5.5f, 5.5f));
            Go(_bySoldier);
            Assert.That(_remarks.Shown, Is.Empty);

            Go(_away);
            Go(_bySoldier);
            Assert.That(_remarks.Shown, Is.Not.Empty, "a new visit");
        }

        /// <summary>At each edge of the screen the whole text is on it, over the head where there is room.</summary>
        [Test]
        public void StaysOnTheScreen([Values(-1, 0, 1)] int x, [Values(-1, 0, 1)] int y)
        {
            var camera = _rig.Scene.Camera;
            camera.orthographicSize = 4f;
            LookAt(new float2(14.5f, 5.5f));
            var feet = _frame.Npcs.Visible.Single(npc => npc.DefinitionId == new ContentId(Guard)).View.Position;
            // The soldier a little inside that edge.
            camera.transform.position -= new Vector3(x * (4f * camera.aspect - 0.1f), y * 3.9f, 0f);

            Go(_byGuard);

            var text = Drawn();
            var screen = _rig.Scene.ScreenRect();
            var bounds = text.renderer.bounds;
            Vector2 low = _rig.Scene.ViewRoot.InverseTransformPoint(bounds.min);
            Vector2 high = _rig.Scene.ViewRoot.InverseTransformPoint(bounds.max);
            Assert.That(screen.xMin <= low.x && screen.yMin <= low.y && high.x <= screen.xMax && high.y <= screen.yMax, Is.True, $"{low} to {high} in {screen}");
            if (x == 0 && y == 0)
            {
                Assert.That(text.transform.localPosition.x, Is.EqualTo(feet.x).Within(0.02f));
                Assert.That(text.transform.localPosition.y, Is.GreaterThan(feet.y + 0.8f), "over its head");
            }
        }

        /// <summary>The same remark on one line and, too wide for the config, on two: about as wide as each other, centered, the lower one where the single one stood.</summary>
        [Test]
        public void LongRemark_InTwoLines_GrowsUpwards()
        {
            _rig.Config.RemarkWidth = 1000;
            Go(_bySoldier);
            string said = _remarks.Shown;
            var single = Drawn();
            Assert.That(single.textInfo.lineCount, Is.EqualTo(1), "not too wide");
            var place = single.transform.localPosition;
            float baseline = single.textInfo.lineInfo[0].baseline;
            Go(_away);
            _remarks.Dispose();

            _rig.Config.RemarkWidth = 125;
            // The same seed, so the same words.
            _remarks = CreateRemarks(1);
            Go(_bySoldier);
            Assert.That(_remarks.Shown, Is.EqualTo(said), "precondition");

            var text = Drawn();
            var info = text.textInfo;
            Assert.That(info.lineCount, Is.EqualTo(2));
            Assert.That(text.text.Replace('\n', ' '), Is.EqualTo(said), "broken between words");
            Assert.That(text.transform.localPosition, Is.EqualTo(place));
            Assert.That(info.lineInfo[1].baseline, Is.EqualTo(baseline).Within(1e-4f), "the lower line keeps its place");
            float fontPixels = _rig.Config.FieldFont.faceInfo.pointSize;
            float gap = (info.lineInfo[0].baseline - info.lineInfo[1].baseline) * fontPixels;
            Assert.That(gap, Is.GreaterThanOrEqualTo(fontPixels).And.EqualTo(Mathf.Round(gap)).Within(1e-3f), "the other above it, whole pixels on");
            var (upper, lower) = (LineOf(text, 0), LineOf(text, 1));
            Assert.That(Mathf.Max(upper.Width, lower.Width) * fontPixels, Is.LessThanOrEqualTo(125f));
            Assert.That(Mathf.Abs(upper.Width - lower.Width) * fontPixels, Is.LessThan(30f), "about as wide as each other");
            Assert.That(upper.Middle, Is.EqualTo(lower.Middle).Within(0.6f / fontPixels));
        }

        /// <summary>Whoever spoke in between, a soldier doesn't come back to what it said last.</summary>
        [Test]
        public void OwnLastRemark_NotNext_ThoughAnotherSpokeBetween()
        {
            _rig.Config.RemarkSilenceSeconds = 0f;
            var heard = new List<string>();
            for (int i = 0; i < 30; i++)
            {
                Go(_bySoldier);
                heard.Add(_remarks.Shown);
                Go(_away, 5f);
                Go(_byGuard);
                Assert.That(RemarksOf(Guard), Does.Contain(_remarks.Shown), "precondition");
                Go(_away, 5f);
            }

            Assert.That(heard, Has.None.Empty);
            Assert.That(heard.Zip(heard.Skip(1), (first, second) => first == second), Has.None.True);
        }

        [Test]
        public void Text_InTheFieldsFont_OutlinedOverTheNumbers()
        {
            Go(_bySoldier);

            var text = Drawn();
            Assert.That(text.font, Is.SameAs(_rig.Config.FieldFont));
            Assert.That(text.fontSharedMaterial.shader, Is.SameAs(_rig.Config.NumberShader));
            Assert.That((text.renderer.sortingLayerName, text.renderer.sortingOrder), Is.EqualTo((_rig.Config.OverlayLayer, _rig.Config.RemarkOrder)));
        }

        /// <summary>The shipped values the plan names.</summary>
        [Test]
        public void ShippedConfig()
        {
            var config = new ShippedPresentation().LoadConfig();

            Assert.That((config.RemarkDistance, config.RemarkSeconds, config.RemarkSilenceSeconds), Is.EqualTo((3f, 4f, 60f)));
            Assert.That(config.RemarkChance, Is.EqualTo(1f / 3f).Within(1e-4f));
            Assert.That(config.RemarkOrder, Is.GreaterThan(config.NumberOrder));
            Assert.That(config.RemarkColor.grayscale, Is.GreaterThan(config.NumberOutlineColor.grayscale + 0.5f), "it reads on its outline");
            Assert.That(config.RemarkSize, Is.Positive);
        }

        [Test]
        public void NobodyNear_NoAllocation()
        {
            Go(_away);
            Go(_away);
            _sim.Tick();
            _frame.Observe(++_now);

            Assert.That(() => _remarks.Sync(_now), Is.Not.AllocatingGCMemory());
        }

        private NpcRemarks CreateRemarks(uint seed)
        {
            return new NpcRemarks(_frame.Watched, _frame.Npcs, _frame.Passages, _frame.Units, _frame.Clock, _roster, _rig.Looks, _rig.Assets, _rig.Scene, _rig.Config, new PixelTextFactory(_rig.Config), _rig.Destroyer, seed);
        }

        /// <summary>The hero is there this many seconds later, one tick on.</summary>
        private void Go(float2 place, float seconds = 0.1f)
        {
            _sim.Teleport(_hero, place);
            Frame(seconds);
        }

        private void Frame(float seconds)
        {
            _now += seconds;
            _sim.Tick();
            _frame.Observe(_now);
            _frame.Sync(_now);
            _roster.Read();
            _remarks.Sync(_now);
        }

        private void LookAt(float2 place)
        {
            var middle = _rig.Scene.ViewRoot.TransformPoint(_frame.Projection.ToView(place));
            _rig.Scene.Camera.transform.position = new Vector3(middle.x, middle.y, -10f);
        }

        private List<string> RemarksOf(string npc)
        {
            Assert.That(_rig.Assets.TryGetNpc(new ContentId(npc), out var asset), Is.True, "precondition");
            return asset!.Remarks;
        }

        private (float Width, float Middle) LineOf(TextMeshPro text, int line)
        {
            var characters = text.textInfo.characterInfo.Take(text.textInfo.characterCount).Where(character => character.lineNumber == line && character.isVisible).ToArray();
            float left = characters[0].origin;
            float right = characters[^1].xAdvance;
            return (right - left, 0.5f * (left + right));
        }

        private TextMeshPro Drawn()
        {
            return Texts().Single(text => text.isActiveAndEnabled);
        }

        private TextMeshPro[] Texts()
        {
            return _rig.Scene.ViewRoot.GetComponentsInChildren<TextMeshPro>(true).Where(text => text.name == "NpcRemark").ToArray();
        }
    }
}
