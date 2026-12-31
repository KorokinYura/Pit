using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Npc;
using Pit.UI.Quests;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Quests
{
    /// <summary>The shipped quests window's layout: it fits the smallest canvas, its list and its details scroll by whole rows and lines.</summary>
    public sealed class QuestsViewTests
    {
        private const int ManyQuests = 20;
        private static readonly string[] RewardKeys = { "rage_potion", "heal_potion", "bandage", "crystal", "iron_ore", "coal", "leather", "treated_leather" };
        private readonly Vector2 _smallestCanvas = new Vector2(960f, 540f);
        private readonly List<Object> _copies = new List<Object>();
        private InventoryStage _stage = null!;

        private RectTransform Canvas => (RectTransform)_stage.Panel.Ui.Canvas.transform;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
            _stage.Tick();
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _copies.ForEach(Object.DestroyImmediate);
            _copies.Clear();
        }

        /// <summary>Review Focus 4: every tab at 960x540, right of the group panel, between the bars, with the widest texts the content and the manifest have.</summary>
        [Test]
        public void FitsAtSmallestCanvas_EveryTab_WidestContentTexts()
        {
            var sim = _stage.Sim;
            sim.SetLevel(_stage.Hero, 3);
            sim.TakeQuest("veteran");
            sim.TurnInQuest("veteran");
            sim.TakeQuest("tail_collector");
            sim.TakeQuest("rat_hunt");
            Canvas.sizeDelta = _smallestCanvas;
            _stage.Refresh();
            _stage.Click(_stage.Panel.View.QuestsButton);
            _stage.Refresh();
            var view = View();

            foreach (var tab in new[] { QuestsTab.Taken, QuestsTab.Available, QuestsTab.Completed })
            {
                _stage.Click(view.Tabs[(int)tab]);
                _stage.Refresh();
                LayOut();
                var screen = Bounds(Canvas);
                var frame = Bounds(view.Frame);
                Assert.That(Holds(screen, frame), Is.True, $"{tab}: on the screen");
                Assert.That(frame.yMin, Is.GreaterThanOrEqualTo(screen.yMin + _stage.Panel.BarHeight), $"{tab}: above the bottom bar");
                Assert.That(frame.yMax, Is.LessThanOrEqualTo(Bounds(_stage.Panel.TopBar).yMin), $"{tab}: under the top bar");
                Assert.That(frame.xMin, Is.GreaterThanOrEqualTo(Bounds(_stage.Panel.View).xMax), $"{tab}: right of the group panel");
                Assert.That(frame.xMax, Is.EqualTo(screen.xMax).Within(0.01f), $"{tab}: at the right edge");
                var parts = new Component[] { view.Frame.Title, view.Frame.CloseButton, view.Count, view.ListScroll, view.ListScroll.verticalScrollbar, view.DetailsScroll.transform.parent, view.DetailsScroll, view.DetailsScroll.verticalScrollbar, view.Message, view.Claim, view.Abandon, view.Take, view.Empty };
                foreach (var part in parts.Concat(view.Tabs))
                {
                    Assert.That(Holds(frame, Bounds(part)), Is.True, $"{tab}: {part.name}");
                }

                foreach (var row in view.Rows.Where(row => row.gameObject.activeSelf))
                {
                    Assert.That(Holds(Bounds(view.ListScroll.viewport), Bounds(row)), Is.True, $"{tab}: {row.Name.text}");
                    Assert.That(Holds(Bounds(row), Bounds(row.Mark)), Is.True, $"{tab}: the mark in its row");
                }

                foreach (var line in view.Lines.Where(line => line.gameObject.activeSelf))
                {
                    Assert.That(Bounds(line).xMax, Is.LessThanOrEqualTo(Bounds(view.DetailsScroll.viewport).xMax + 0.01f), $"{tab}: {line.Text.text}");
                }

                foreach (var reward in view.Rewards.Where(row => row.gameObject.activeSelf))
                {
                    Assert.That(Bounds(reward).width, Is.LessThanOrEqualTo(Bounds(view.DetailsScroll.viewport).width + 0.01f), $"{tab}: {reward.Name.text}");
                }
            }

            // The widest texts: the count at two digits each, the longest refusal and claim line, the empty texts, the labels.
            AssertFits(view.Count, "Taken 99/99");
            AssertFits(view.Message, QuestRefusals.NeedsQuest);
            string longest = _stage.Panel.Assets.QuestIds.Select(_stage.Panel.Assets.QuestName).OrderByDescending(name => name.Length).First();
            AssertFits(view.Message, $"Claimed: {longest}.");
            foreach (string empty in new[] { "No quests taken.", "No quests to take.", "No quests completed yet." })
            {
                AssertFits(view.Empty, empty);
            }

            foreach (var label in view.TabLabels)
            {
                AssertFits(label, label.text);
            }

            foreach (var button in new[] { view.Claim, view.Abandon, view.Take })
            {
                AssertFits(button.Label, button.Label.text);
            }
        }

        /// <summary>At its full count, the longest it gets.</summary>
        [Test]
        public void ShippedObjectives_FitTheirLine()
        {
            Restage(Catalog(), new ShippedContent().Create());
            var line = OpenTaken("two_is_a_company").Lines[0];
            var npc = _stage.Panel.Ui.Config.WindowPrefabs.Single(window => window.Id == WindowId.Npc).Prefab.GetComponent<NpcView>();
            Assert.That(npc.RewardHeader.rectTransform.rect.width, Is.GreaterThanOrEqualTo(line.Text.rectTransform.rect.width), "an NPC's window has the room too");
            var lines = new QuestLines(_stage.Panel.Assets);
            var quests = _stage.Panel.Quests.Snapshot.Value.Quests;
            Assert.That(quests, Is.Not.Empty, "precondition");

            foreach (var objective in quests.SelectMany(quest => quest.Objectives))
            {
                AssertFits(line.Text, lines.AppendObjective(new StringBuilder(), objective, objective.Count, true).ToString());
            }
        }

        /// <summary>The list's names stand evenly, whatever letters they have, and their glyphs on whole units.</summary>
        [Test]
        public void RowNames_OnOneHeight_OnWholeUnits()
        {
            _stage.Refresh();
            _stage.Panel.Windows.Open(WindowId.Quests);
            _stage.Refresh();
            var name = View().Rows[0].Name;
            var assets = _stage.Panel.Assets;
            var names = assets.QuestIds.Select(assets.QuestName).Concat(new[] { "Jumpy pig", "aeon", "Till" }).ToList();
            Assert.That(names, Has.Some.Contains("y").And.Some.Contains("s"), "precondition");

            var baselines = new List<float>();
            foreach (string shown in names)
            {
                name.SetText(shown);
                name.ForceMeshUpdate(true);
                var first = name.textInfo.characterInfo[0];
                var corner = name.textInfo.meshInfo[0].vertices[first.vertexIndex];
                Assert.That(corner.y, Is.EqualTo(Mathf.Round(corner.y)).Within(0.001f), shown);
                Assert.That(corner.x, Is.EqualTo(Mathf.Round(corner.x)).Within(0.001f), shown);
                baselines.Add(Mathf.Round((corner.y - first.vertex_BL.position.y + first.baseLine) * 100f));
            }

            Assert.That(baselines.Distinct().Count(), Is.EqualTo(1), string.Join(", ", names.Zip(baselines, (shown, height) => $"{shown} {height}")));
        }

        /// <summary>"From Marta, Fields": who gives it and where that one stands, on one line.</summary>
        [Test]
        public void ShippedGivers_SaidWithTheirLocation_FitTheirLine()
        {
            Restage(Catalog(), new ShippedContent().Create());
            var view = OpenTaken("nobodys_dogs");
            Assert.That(FirstLine(view), Is.EqualTo("From Marta, Fields"));
            OpenTaken("report_to_the_sergeant");
            Assert.That(FirstLine(view), Is.EqualTo("From Sergeant Bruna, Outpost"));

            var given = _stage.Panel.Quests.Snapshot.Value.Quests.Where(quest => !quest.Giver.IsNone).Select(quest => quest.Id).ToList();
            foreach (var asset in new ShippedContent().LoadCatalog().Assets.OfType<QuestAsset>().Where(quest => given.Contains(new ContentId(quest.name))))
            {
                OpenTaken(asset.name);
                Assert.That(view.Chosen, Is.EqualTo(new ContentId(asset.name)), "precondition");
                AssertFits(view.Description, FirstLine(view));
            }
        }

        [Test]
        public void GiverInTheVillage_SaidWithoutIt()
        {
            Restage(Catalog(), new ShippedContent().Create());
            var view = OpenTaken("nobodys_dogs");
            var facts = new QuestFacts(new ContentId("nobodys_dogs"), false, new QuestObjective[0], 0, new QuestReward[0], 0, new ContentId("marta"));

            view.DrawDetails(new QuestFacts[0], -1, default, 0);
            view.DrawDetails(new[] { facts }, 0, new QuestRow(0, QuestState.Taken, default), 1);

            Assert.That(FirstLine(view), Is.EqualTo("From Marta"));
        }

        /// <summary>The line doesn't say that the dead and other groups don't count.</summary>
        [Test]
        public void VisitLine_TooltipSaysWhoCounts_HireLineNothing()
        {
            Restage(Catalog(), new ShippedContent().Create());
            var view = OpenTaken("two_is_a_company");

            _stage.Panel.Hover(view.Lines[0].Tip);
            Assert.That(_stage.Panel.Tooltip.gameObject.activeSelf, Is.False);

            _stage.Panel.Hover(view.Lines[1].Tip);
            Assert.That(Tip().Body, Is.EqualTo("Living characters of one group, there at the same time."));
        }

        /// <summary>Review Focus 4: a row given another quest under a still pointer says that one's name, and nothing once emptied.</summary>
        [Test]
        public void Row_AnotherQuestUnderStillPointer_TooltipFollows()
        {
            string longName = new string('W', 60);
            var row = OpenOnBoard().Rows[0];
            row.Show(new ContentId("one"), longName + "1", QuestState.Takeable, false);
            _stage.Panel.Hover(row.NameTip);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo(longName + "1"), "precondition: cut, whole in its tooltip");

            row.Show(new ContentId("two"), longName + "2", QuestState.Takeable, false);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo(longName + "2"));

            row.Forget();
            Assert.That(_stage.Panel.Tooltip.gameObject.activeSelf, Is.False, "an emptied row says nothing");
        }

        /// <summary>The same for an objective's line, whose hint changes with it, or alone.</summary>
        [Test]
        public void ObjectiveLine_AnotherObjectiveUnderStillPointer_TooltipFollows()
        {
            string longLine = new string('W', 60);
            var line = OpenOnBoard().Lines.First(shown => shown.gameObject.activeSelf);
            line.Show(new StringBuilder(longLine + "1"), Color.white, "one");
            _stage.Panel.Hover(line.Tip);
            Assert.That(Tip(), Is.EqualTo((longLine + "1", "one")), "precondition: cut, whole in its tooltip");

            line.Show(new StringBuilder(longLine + "2"), Color.white, "two");
            Assert.That(Tip(), Is.EqualTo((longLine + "2", "two")));

            line.Show(new StringBuilder(longLine + "2"), Color.white, "three");
            Assert.That(Tip(), Is.EqualTo((longLine + "2", "three")), "only the hint");

            line.Show(new StringBuilder(), Color.white, "");
            Assert.That(_stage.Panel.Tooltip.gameObject.activeSelf, Is.False, "an emptied line says nothing");
        }

        [Test]
        public void LongList_ScrollsByWholeRows_OnlyShownRowsHaveViews()
        {
            var content = new TestContent().Create();
            var catalog = Catalog();
            for (int i = 0; i < ManyQuests; i++)
            {
                string key = $"quest_{i:00}";
                content.Quests.Add(new QuestDefinition { Key = key, Objectives = new List<QuestObjectiveDefinition> { new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Kill, Enemy = "rat", Count = 1 } }, RewardGold = 1 });
                var asset = ScriptableObject.CreateInstance<QuestAsset>();
                asset.name = key;
                asset.DisplayName = $"Quest {i}";
                catalog.Assets.Add(asset);
                _copies.Add(asset);
            }

            Restage(catalog, content);
            var view = OpenOnBoard();
            int rows = _stage.Panel.Ui.Config.QuestRows;
            int count = _stage.Panel.Quests.Snapshot.Value.Available.Count;
            Assert.That(count, Is.EqualTo(ManyQuests + 3), "precondition: a long list");

            Assert.That(view.Rows, Has.Count.EqualTo(rows), "only the shown rows have views");
            Assert.That(view.ListScroll.content.GetComponentsInChildren<QuestRowView>(true), Has.Length.EqualTo(rows + 1), "and the template");
            Assert.That(view.Rows.Count(row => row.gameObject.activeSelf), Is.EqualTo(rows));
            Assert.That(view.ListScroll.Step, Is.EqualTo(view.Pitch));
            Assert.That(view.ListScroll.content.sizeDelta.y, Is.EqualTo(count * view.Pitch), "the scroll covers every row");

            view.ListScroll.content.anchoredPosition = new Vector2(0f, 5 * view.Pitch);
            _stage.Refresh();
            var available = _stage.Panel.Quests.Snapshot.Value.Available;
            var quests = _stage.Panel.Quests.Snapshot.Value.Quests;
            Assert.That(view.Rows.Select(row => row.Quest), Is.EqualTo(available.Skip(5).Take(rows).Select(row => quests[row.Quest].Id)), "by whole rows");
            LayOut();
            foreach (var row in view.Rows)
            {
                Assert.That(Holds(Bounds(view.ListScroll.viewport), Bounds(row)), Is.True, $"{row.Name.text} shown whole");
            }

            view.ListScroll.content.anchoredPosition = new Vector2(0f, count * view.Pitch);
            _stage.Refresh();
            Assert.That(view.ListScroll.content.anchoredPosition.y, Is.EqualTo((count - rows) * view.Pitch), "no empty row under the last");
            Assert.That(view.Rows.Last().Quest, Is.EqualTo(quests[available[count - 1].Quest].Id));
        }

        [Test]
        public void LongDetails_ScrollByWholeLines_ManyRewardsScrollToo()
        {
            var content = new TestContent().Create();
            var hunt = content.Quests.Single(quest => quest.Key == "rat_hunt");
            hunt.RewardItems = RewardKeys.Select(key => new QuestRewardDefinition { Item = key, Count = 2 }).ToList();
            var catalog = Catalog();
            int index = catalog.Assets.FindIndex(asset => asset is QuestAsset && asset.name == "rat_hunt");
            var asset = (QuestAsset)Object.Instantiate(catalog.Assets[index]);
            asset.name = "rat_hunt";
            asset.Description = string.Join(" ", Enumerable.Repeat("The rats are back in the field and the village wants them gone before the harvest.", 5));
            catalog.Assets[index] = asset;
            _copies.Add(asset);
            Restage(catalog, content);

            var view = OpenOnBoard();
            _stage.Click(view.Rows.Single(row => row.gameObject.activeSelf && row.Quest == new ContentId("rat_hunt")).Button);
            _stage.Refresh();
            LayOut();

            float line = view.LineHeight;
            var column = view.DetailsScroll.content;
            float viewport = view.DetailsScroll.viewport.rect.height;
            Assert.That(line, Is.EqualTo(12f));
            Assert.That(view.DetailsScroll.Step, Is.EqualTo(line));
            Assert.That(column.sizeDelta.y % line, Is.Zero, "whole lines");
            Assert.That(column.sizeDelta.y, Is.GreaterThan(viewport), "longer than its viewport");
            var info = view.Description.textInfo;
            Assert.That(info.lineCount, Is.GreaterThan(2), "wrapped");
            Assert.That(info.lineInfo[0].baseline - info.lineInfo[1].baseline, Is.EqualTo(line).Within(0.01f), "on 12 px lines");

            var rewards = view.Rewards.Where(row => row.gameObject.activeSelf).ToArray();
            Assert.That(rewards, Has.Length.EqualTo(1 + RewardKeys.Length), "the gold and every item");
            foreach (var reward in rewards)
            {
                var rect = (RectTransform)reward.transform;
                Assert.That(-rect.anchoredPosition.y % line, Is.Zero, $"{reward.Name.text} on a line");
                Assert.That(rect.rect.height, Is.EqualTo(3 * line));
            }

            var last = (RectTransform)rewards.Last().transform;
            Assert.That(-last.anchoredPosition.y + last.rect.height, Is.EqualTo(column.sizeDelta.y), "the rewards end the column");
            column.anchoredPosition = new Vector2(0f, column.sizeDelta.y - viewport);
            _stage.Refresh();
            LayOut();
            Assert.That(Holds(Bounds(view.DetailsScroll.viewport), Bounds(last)), Is.True, "the last reward scrolled into view");

            _stage.Click(view.Rows.First(row => row.gameObject.activeSelf && row.Quest == new ContentId("veteran")).Button);
            _stage.Refresh();
            Assert.That(view.DetailsScroll.content.anchoredPosition, Is.EqualTo(Vector2.zero), "another quest from its top");
            Assert.That(view.DetailsScroll.content.sizeDelta.y, Is.LessThanOrEqualTo(viewport), "a short one fits");
        }

        /// <summary>A new read of the same quest writes only the objective lines that changed; the rest of the column stays as laid out.</summary>
        [Test]
        public void Details_NewProgress_WritesOnlyChangedLines()
        {
            _stage.Sim.TakeQuest("tail_collector");
            _stage.Refresh();
            _stage.Click(_stage.Panel.View.QuestsButton);
            _stage.Refresh();
            var view = View();
            Assert.That(view.Chosen, Is.EqualTo(new ContentId("tail_collector")), "precondition");
            var kill = view.Lines[0].Text;
            var bring = view.Lines[1].Text;
            Assert.That(kill.text, Is.EqualTo("Kill Rat: 0/2"), "precondition");
            view.Description.text = "untouched";
            view.QuestName.text = "untouched";
            view.Rewards[0].Name.text = "untouched";
            bring.text = "untouched";

            var log = _stage.Sim.EntityManager.GetBuffer<ActiveQuest>(_stage.Sim.QuestLogEntity);
            log[0] = new ActiveQuest { QuestId = log[0].QuestId, Progress = new Unity.Mathematics.int4(2, 0, 0, 0) };
            _stage.Sim.Tick();
            _stage.Refresh();

            Assert.That(kill.text, Is.EqualTo("Kill Rat: 2/2"), "the changed line");
            Assert.That(kill.color, Is.EqualTo(_stage.Panel.Ui.Config.SuccessColor), "met");
            Assert.That(bring.text, Is.EqualTo("untouched"), "an unchanged line is not written");
            Assert.That(view.Description.text, Is.EqualTo("untouched"), "no new layout");
            Assert.That(view.QuestName.text, Is.EqualTo("untouched"));
            Assert.That(view.Rewards[0].Name.text, Is.EqualTo("untouched"));
        }

        private (string Name, string Body) Tip()
        {
            return (_stage.Panel.Tooltip.Name.text, _stage.Panel.Tooltip.Description.text);
        }

        /// <summary>The first line under the quest's name.</summary>
        private string FirstLine(QuestsView view)
        {
            return view.Description.text.Split('\n')[0];
        }

        private QuestsView OpenTaken(string quest)
        {
            var taken = _stage.Sim.EntityManager.GetBuffer<ActiveQuest>(_stage.Sim.QuestLogEntity);
            taken.Clear();
            taken.Add(new ActiveQuest { QuestId = new ContentId(quest) });
            _stage.Refresh();
            _stage.Panel.Windows.Open(WindowId.Quests);
            _stage.Refresh();
            return View();
        }

        private QuestsView OpenOnBoard()
        {
            _stage.Refresh();
            _stage.Panel.Windows.Open(WindowId.Quests);
            _stage.Refresh();
            var view = View();
            _stage.Click(view.Tabs[(int)QuestsTab.Available]);
            _stage.Refresh();
            return view;
        }

        /// <summary>A catalog of its own, with the shipped assets in it, that a test may change.</summary>
        private ContentCatalog Catalog()
        {
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            catalog.Assets = new List<ScriptableObject>(new ShippedContent().LoadCatalog().Assets);
            _copies.Add(catalog);
            return catalog;
        }

        private void Restage(ContentCatalog catalog, ContentDefinitions content)
        {
            _stage.Dispose();
            // A stage that fails to be made leaves nothing for the tear down to dispose again.
            _stage = null!;
            _stage = new InventoryStage(hasEnhancement: true, catalog: catalog, content: content);
            _stage.Tick();
        }

        private void AssertFits(TMP_Text text, string value)
        {
            string shown = text.text;
            text.SetText(value);
            text.ForceMeshUpdate();
            Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width), value);
            text.SetText(shown);
        }

        private QuestsView View()
        {
            return _stage.Panel.Ui.Canvas.GetComponentsInChildren<QuestsView>().Single();
        }

        private void LayOut()
        {
            new UiLayout(_stage.Panel.Ui.Canvas).LayOut();
        }

        private Rect Bounds(Component part)
        {
            return new UiLayout(_stage.Panel.Ui.Canvas).BoundsOf(part);
        }

        private bool Holds(Rect box, Rect part)
        {
            const float Slack = 0.01f;
            return part.xMin >= box.xMin - Slack && part.xMax <= box.xMax + Slack && part.yMin >= box.yMin - Slack && part.yMax <= box.yMax + Slack;
        }
    }
}
