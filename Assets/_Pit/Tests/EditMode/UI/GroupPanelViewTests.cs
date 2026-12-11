using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.UI.GroupPanel;
using TMPro;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    public sealed class GroupPanelViewTests
    {
        private GroupPanelStage _stage = null!;

        [SetUp]
        public void CreateStage()
        {
            _stage = new GroupPanelStage();
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        [Test]
        public void Entries_FollowSnapshot_ReusedNotRebuilt()
        {
            _stage.Refresh();
            Assert.That(_stage.Shown, Is.Empty);

            var first = _stage.CreateGroup(2);
            var second = _stage.CreateGroup(3);
            _stage.Refresh();
            var entries = _stage.Shown;
            Assert.That(entries.Select(entry => entry.Group), Is.EqualTo(new[] { first, second }));
            Assert.That(_stage.MembersOf(entries[1]).Select(entry => entry.Drawn.Character), Is.EqualTo(Enumerable.Range(0, 3).Select(i => _stage.Member(second, i))));
            Assert.That(_stage.MembersOf(entries[0]).Select(entry => entry.Name.text), Is.EqualTo(new[] { "hero0", "hero1" }));

            _stage.Sim.Disband(first);
            _stage.Refresh();
            Assert.That(_stage.Shown, Is.EqualTo(new[] { entries[0] }), "the first entry shows the other group");
            Assert.That(entries[0].Group, Is.EqualTo(second));
            Assert.That(_stage.MembersOf(entries[0]).Select(entry => entry.Name.text), Is.EqualTo(new[] { "hero2", "hero3", "hero4" }));

            _stage.Sim.MoveMember(_stage.Member(second, 0), Entity.Null);
            _stage.CreateGroup(1);
            _stage.Refresh();
            Assert.That(_stage.Shown, Is.EqualTo(entries), "both again, none made anew");
            Assert.That(_stage.View.Groups, Has.Count.EqualTo(2));
            Assert.That(_stage.MembersOf(entries[0]).Select(entry => entry.Name.text), Is.EqualTo(new[] { "hero3", "hero4" }));
            Assert.That(_stage.MembersOf(entries[1]), Has.Length.EqualTo(1));
        }

        [Test]
        public void DeadMark_CombatIcon_WatchedFrame_Shown()
        {
            var away = _stage.CreateGroup(2, "arena");
            _stage.CreateGroup(1);
            _stage.Sim.Rename(away, "Scouts");
            _stage.Refresh();
            var entry = _stage.Shown[0];
            var home = _stage.Shown[1];
            Assert.That(entry.Name.text, Is.EqualTo("Scouts"));
            Assert.That(home.Place.text, Is.EqualTo("Hub"));
            Assert.That(entry.Place.text, Is.Not.Empty.And.Not.EqualTo("Hub"));
            AssertLook(entry, isWatched: false, inCombat: false);

            var rat = _stage.Sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            _stage.Sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = _stage.Member(away, 0) });
            _stage.Sim.RequestDamage(_stage.Member(away, 1), 100000);
            _stage.Sim.Observe(away);
            _stage.Refresh();
            AssertLook(entry, isWatched: true, inCombat: true);
            AssertLook(home, isWatched: false, inCombat: false);
            var members = _stage.MembersOf(entry);
            Assert.That(members.Select(member => member.Dead.enabled), Is.EqualTo(new[] { false, true }));
            Assert.That(members.Select(member => member.HealthFill.fillAmount), Is.EqualTo(new[] { 1f, 0f }));

            _stage.Sim.Recall(away);
            _stage.Refresh();
            AssertLook(entry, isWatched: false, inCombat: false);
            Assert.That(entry.Place.text, Is.EqualTo("Hub"));
            Assert.That(members[1].Dead.enabled, Is.False);
        }

        [Test]
        public void HealthBar_ShowsTheShare()
        {
            var group = _stage.CreateGroup(1, "arena");
            _stage.Sim.RequestDamage(_stage.Member(group, 0), 7);
            _stage.Sim.Tick();
            _stage.Refresh();

            var member = _stage.MembersOf(_stage.Shown[0])[0];
            Assert.That(member.Drawn.Health, Is.LessThan(member.Drawn.MaxHealth));
            Assert.That(member.HealthFill.fillAmount, Is.EqualTo((float)member.Drawn.Health / member.Drawn.MaxHealth));
        }

        [Test]
        public void Place_InTheTextColor()
        {
            _stage.CreateGroup(1);
            _stage.Refresh();

            Assert.That(_stage.Shown[0].Place.color, Is.EqualTo(_stage.Ui.Config.TextColor));
        }

        [Test]
        public void IconButtons_SayWhatTheyDo()
        {
            foreach (var (button, name) in new[] { (_stage.View.HubButton, "Hub"), (_stage.View.GroupsButton, "Groups") })
            {
                _stage.Hover(button);
                Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True, name);
                Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(name));
                Assert.That(_stage.Tooltip.Description.text, Is.Not.Empty, name);
                var panel = (RectTransform)_stage.View.transform;
                var tooltip = (RectTransform)_stage.Tooltip.transform;
                Assert.That(tooltip.TransformPoint(tooltip.rect.min).x, Is.GreaterThanOrEqualTo(panel.TransformPoint(panel.rect.max).x), "right of the panel");

                _stage.Leave(button);
                Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, name);
            }
        }

        [Test]
        public void UnchangedSnapshot_WritesNothing()
        {
            var group = _stage.CreateGroup(2, "arena");
            _stage.Refresh();
            var entry = _stage.Shown[0];
            var members = _stage.MembersOf(entry);
            // Marks any write would undo.
            entry.Name.text = "mark";
            entry.Place.text = "mark";
            entry.Frame.sprite = entry.Watched;
            foreach (var member in members)
            {
                member.Name.text = "mark";
                member.HealthFill.fillAmount = 0.123f;
                member.Dead.enabled = true;
            }

            _stage.Refresh();
            Assert.That(members[0].HealthFill.fillAmount, Is.EqualTo(0.123f), "the same snapshot");

            _stage.Sim.RequestDamage(_stage.Member(group, 0), 7);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(members[0].HealthFill.fillAmount, Is.Not.EqualTo(0.123f), "what changed is drawn");
            Assert.That(members[1].HealthFill.fillAmount, Is.EqualTo(0.123f), "the rest is not written");
            Assert.That(members.Select(member => member.Name.text), Has.All.EqualTo("mark"));
            Assert.That(members.Select(member => member.Dead.enabled), Has.All.True);
            Assert.That(entry.Name.text, Is.EqualTo("mark"));
            Assert.That(entry.Place.text, Is.EqualTo("mark"));
            Assert.That(entry.Frame.sprite, Is.SameAs(entry.Watched));
        }

        [Test]
        public void ManyGroups_Scrolls_FitsAt768()
        {
            var canvas = (RectTransform)_stage.Ui.Canvas.transform;
            canvas.sizeDelta = new Vector2(1366f, 768f);
            for (int i = 0; i < 12; i++)
            {
                _stage.CreateGroup(4);
            }

            _stage.Refresh();
            LayOut();
            var scroll = _stage.View.Scroll;
            var panel = Bounds(_stage.View);
            var screen = Bounds(canvas);
            Assert.That(panel.xMin - screen.xMin, Is.EqualTo(4f).Within(0.01f));
            Assert.That(panel.width, Is.EqualTo(128f).Within(0.01f));
            Assert.That(screen.yMax - panel.yMax, Is.EqualTo(4f).Within(0.01f));
            Assert.That(panel.yMin - screen.yMin, Is.EqualTo(_stage.BarHeight + 4f).Within(0.01f));

            Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height), "they don't fit, so they scroll");
            Assert.That(scroll.verticalScrollbar.gameObject.activeInHierarchy, Is.True);
            var view = Bounds(scroll.viewport);
            Assert.That(view.xMin >= panel.xMin && view.xMax <= panel.xMax && view.yMin >= panel.yMin - 0.01f, Is.True, "the list is inside the panel");
            foreach (var entry in _stage.Shown)
            {
                Assert.That(Bounds(entry).xMin, Is.GreaterThanOrEqualTo(view.xMin - 0.01f));
                Assert.That(Bounds(entry).xMax, Is.LessThanOrEqualTo(view.xMax + 0.01f));
            }

            scroll.verticalNormalizedPosition = 0f;
            Assert.That(Bounds(_stage.Shown[11]).yMin, Is.GreaterThanOrEqualTo(view.yMin - 0.5f), "the last one can be reached");
        }

        /// <summary>As a drag of the scrollbar does: the list stops on a whole unit, so its texts stay on whole pixels.</summary>
        [Test]
        public void Scrolled_ListOnWholePixels()
        {
            for (int i = 0; i < 12; i++)
            {
                _stage.CreateGroup(4);
            }

            _stage.Refresh();
            LayOut();
            foreach (float place in new[] { 0.37f, 0.371f, 0.9f })
            {
                _stage.View.Scroll.verticalNormalizedPosition = place;

                float y = _stage.View.Scroll.content.anchoredPosition.y;
                Assert.That(y, Is.GreaterThan(10f), "precondition: scrolled");
                Assert.That(y, Is.EqualTo(Mathf.Round(y)), $"at {place}");
            }
        }

        [Test]
        public void GroupPanel_NoAllocationSteadyState()
        {
            var away = _stage.CreateGroup(4, "arena");
            _stage.CreateGroup(4);
            _stage.Sim.Observe(away);
            var hurt = _stage.Member(away, 1);
            RefreshFrames(hurt, 60);

            Assert.That(() => RefreshFrames(hurt, 40), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Hover_TooltipBesideThePanel_FollowsTheMember_GoneWithIt()
        {
            var group = _stage.CreateGroup(2, "arena");
            _stage.Refresh();
            LayOut();
            var member = _stage.MembersOf(_stage.Shown[0])[1];
            var tooltip = _stage.Tooltip;

            _stage.Hover(member);
            Assert.That(tooltip.gameObject.activeSelf, Is.True);
            Assert.That(tooltip.Name.text, Is.EqualTo("hero1"));
            int max = member.Drawn.MaxHealth;
            Assert.That(tooltip.Description.text, Is.EqualTo($"{member.Drawn.ClassName}, level 1\nHealth: {max} / {max}"));
            Assert.That(Bounds(tooltip).xMin, Is.GreaterThanOrEqualTo(Bounds(_stage.View).xMax));

            _stage.Sim.RequestDamage(_stage.Member(group, 1), 7);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(member.Drawn.Health, Is.LessThan(max));
            Assert.That(tooltip.Description.text, Does.EndWith($"Health: {member.Drawn.Health} / {max}"));
            _stage.Sim.RequestDamage(_stage.Member(group, 1), 100000);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(tooltip.Description.text, Does.EndWith("\nDead"));

            _stage.Sim.Recall(group);
            _stage.Sim.Disband(group);
            _stage.Refresh();
            Assert.That(tooltip.gameObject.activeSelf, Is.False);

            _stage.CreateGroup(1);
            _stage.Refresh();
            var other = _stage.MembersOf(_stage.Shown[0])[0];
            _stage.Hover(other);
            Assert.That(tooltip.gameObject.activeSelf, Is.True);
            ExecuteEvents.Execute(other.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
            Assert.That(tooltip.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void LongTexts_StayInTheirBoxes()
        {
            var group = _stage.CreateGroup(2, "arena");
            _stage.Sim.Rename(group, "The long and winding name");
            var rat = _stage.Sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            _stage.Sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = _stage.Member(group, 0) });
            _stage.Sim.EntityManager.SetComponentData(_stage.Member(group, 0), new CharacterName { Value = "A hero with a name far too long" });
            _stage.Sim.Tick();
            _stage.Refresh();
            LayOut();
            var entry = _stage.Shown[0];
            Assert.That(entry.Combat.enabled, Is.True, "precondition: the line is at its fullest");

            Assert.That(Bounds(entry.Name).xMax, Is.LessThan(Bounds(entry.Place).xMin));
            Assert.That(Bounds(entry.Place).xMax, Is.LessThan(Bounds(entry.Combat).xMin));
            Assert.That(Bounds(entry.Place).width, Is.LessThanOrEqualTo(_stage.Ui.Config.GroupPlaceWidth));
            var name = _stage.MembersOf(entry)[0].Name;
            Assert.That(Bounds(name).xMax, Is.LessThan(Bounds(entry).xMax));
            foreach (var text in new[] { entry.Name, entry.Place, name })
            {
                Assert.That(text.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis), text.name);
                Assert.That(text.textWrappingMode, Is.EqualTo(TextWrappingModes.NoWrap), text.name);
            }

            name.ForceMeshUpdate();
            Assert.That(name.textInfo.characterInfo.Take(name.textInfo.characterCount).Select(info => info.character), Does.Contain('…'));
        }

        /// <summary>At scale 1 a canvas unit is a pixel: a glyph off it would draw unevenly.</summary>
        [Test]
        public void Texts_LieOnWholePixels()
        {
            _stage.CreateGroup(1);
            _stage.Refresh();
            LayOut();
            var entry = _stage.Shown[0];
            foreach (string value in new[] { "Hub", "i", "Group 11", "Cellar" })
            {
                foreach (var text in new[] { entry.Name, entry.Place, _stage.MembersOf(entry)[0].Name })
                {
                    text.SetText(value);
                    text.ForceMeshUpdate();
                    var vertices = text.mesh.vertices;
                    for (int i = 0; i < vertices.Length; i += 4)
                    {
                        if (vertices[i] == vertices[i + 2])
                        {
                            continue;
                        }

                        var point = _stage.View.transform.InverseTransformPoint(text.transform.TransformPoint(vertices[i]));
                        Assert.That(point.x, Is.EqualTo(Mathf.Round(point.x)).Within(0.05f), $"{text.name} '{value}' x");
                        Assert.That(point.y, Is.EqualTo(Mathf.Round(point.y)).Within(0.05f), $"{text.name} '{value}' y");
                    }
                }
            }
        }

        /// <summary>The sizes the art manifest's group panel block says.</summary>
        [Test]
        public void Layout_AsTheManifestSays()
        {
            var layout = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["groupPanel"]!;
            var entryLayout = layout["entry"]!;
            var config = _stage.Ui.Config;
            _stage.CreateGroup(2);
            _stage.CreateGroup(1);
            _stage.Refresh();
            LayOut();

            Assert.That(config.GroupPanelWidth, Is.EqualTo((float)layout["w"]!));
            Assert.That(config.GroupPanelMargin, Is.EqualTo((float)layout["x"]!));
            Assert.That(config.GroupEntrySpacing, Is.EqualTo((float)entryLayout["gap"]!));
            var entries = _stage.Shown;
            Assert.That(Bounds(entries[0]).yMin - Bounds(entries[1]).yMax, Is.EqualTo(config.GroupEntrySpacing).Within(0.01f));
            var members = _stage.MembersOf(entries[0]);
            Assert.That(Bounds(members[0]).height, Is.EqualTo((float)entryLayout["member"]!["h"]!).Within(0.01f));
            Assert.That(Bounds(members[0]).yMin - Bounds(members[1]).yMax, Is.EqualTo((float)entryLayout["member"]!["gap"]!).Within(0.01f));
            Assert.That(Bounds(members[0]).xMin - Bounds(entries[0]).xMin, Is.EqualTo((float)entryLayout["padding"]!).Within(0.01f));
        }

        private void AssertLook(GroupEntryView entry, bool isWatched, bool inCombat)
        {
            Assert.That(entry.Frame.sprite, Is.SameAs(isWatched ? entry.Watched : entry.Plain));
            Assert.That(entry.Combat.enabled, Is.EqualTo(inCombat));
        }

        /// <summary>Frames in which one member's health changes.</summary>
        private void RefreshFrames(Entity member, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _stage.Sim.EntityManager.SetComponentData(member, new Health { Current = 1 + i % 10 });
                _stage.Refresh();
            }
        }

        private void LayOut()
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_stage.View.Scroll.content);
        }

        private Rect Bounds(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
