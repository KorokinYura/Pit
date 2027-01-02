using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Roster;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Npc;
using Pit.UI.Quests;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Npc
{
    /// <summary>
    /// The shipped window of an NPC over a guard with two quests, "report" and "letter", each asking for a rat tail from the stash.
    /// The hero stands beside the guard with its group watched; a talk is written as the simulation keeps it.
    /// </summary>
    public sealed class NpcWindowTests
    {
        private const string Report = NpcContent.Quest;
        private const string Letter = "letter";
        private const string GuardName = "Sergeant Test";
        private readonly List<Object> _created = new List<Object>();
        private NpcContent _npcs = null!;
        private InventoryStage _stage = null!;
        private QuestAsset _report = null!;
        private QuestAsset _letter = null!;
        private Entity _guard;

        private SimTestWorld Sim => _stage.Sim;

        private RecordingQuestSender Sent => _stage.Panel.QuestOrders;

        private WindowStack Windows => _stage.Panel.Windows;

        private Entity Hero => _stage.Hero;

        private bool IsOpen => Windows.IsOpen(WindowId.Npc);

        [SetUp]
        public void SetUp()
        {
            CreateStage(0);
        }

        /// <param name="letterLevel">The level the letter asks for.</param>
        /// <param name="letterTails">The rat tails it asks for; with more than one also for a potion.</param>
        private void CreateStage(int letterLevel, int letterTails = 1)
        {
            _npcs = new NpcContent();
            var content = _npcs.Create();
            var letter = _npcs.AddQuest(content, Letter, NpcContent.Guard);
            letter.RequiredLevel = letterLevel;
            letter.Objectives[0].Count = letterTails;
            if (letterTails > 1)
            {
                letter.Objectives.Add(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.BringItems, Item = NpcContent.Reward, Count = 1 });
            }

            var catalog = Object.Instantiate(new ShippedContent().LoadCatalog());
            _created.Add(catalog);
            var guard = Create<NpcAsset>(NpcContent.Guard);
            guard.DisplayName = GuardName;
            _report = CreateQuest(Report, "Report", guard);
            _letter = CreateQuest(Letter, "Letter", guard);
            var arena = _npcs.CreateArenaAsset(guard);
            _created.Add(arena);
            catalog.Assets.AddRange(new ScriptableObject[] { arena, _report, _letter });
            _stage = new InventoryStage(catalog: catalog, content: content);
            try
            {
                var group = Sim.CreateGroup(Hero);
                Sim.SendGroup(group, NpcContent.Arena);
                Sim.Observe(group);
                _guard = _npcs.Find(Sim);
                Sim.Teleport(Hero, NpcContent.Place - new float2(1f, 0f));
                Frame();
            }
            catch
            {
                TearDown();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            // A stage that fails to be made leaves nothing to dispose again.
            _stage = null!;
            _created.ForEach(Object.DestroyImmediate);
            _created.Clear();
        }

        [Test]
        public void Talk_OpensTheWindowOnce()
        {
            Assert.That(IsOpen, Is.False, "precondition");

            Talk();
            Assert.That(IsOpen, Is.True);
            Assert.That(View().Frame.Title.text, Is.EqualTo(GuardName));

            Windows.TryCloseFocused();
            Tick();
            Assert.That(IsOpen, Is.False, "the same talk opens it no more");

            Talk();
            Assert.That(IsOpen, Is.True, "the next one does");
        }

        /// <summary>A talk kept from before the interface came opens nothing.</summary>
        [Test]
        public void FirstReading_OpensNothing()
        {
            using var stage = new InventoryStage(content: _npcs.Create());
            var group = stage.Sim.CreateGroup(stage.Hero);
            stage.Sim.SendGroup(group, NpcContent.Arena);
            stage.Sim.Observe(group);
            stage.Sim.Teleport(stage.Hero, NpcContent.Place - new float2(1f, 0f));
            stage.Sim.SetSingleton(new LastTalk { Number = 5, Character = stage.Hero, Npc = _npcs.Find(stage.Sim) });

            stage.Refresh();

            Assert.That(stage.Panel.Talk.Number, Is.EqualTo(5u), "precondition: it was read");
            Assert.That(stage.Panel.Talk.Character, Is.EqualTo(Entity.Null));
            Assert.That(stage.Panel.Windows.IsOpen(WindowId.Npc), Is.False);
        }

        [Test]
        public void TalkOfAnotherGroup_OpensNothing()
        {
            Sim.Observe(Entity.Null);

            Talk();

            Assert.That(IsOpen, Is.False);
        }

        [Test]
        public void NothingToSay_OpensNothing()
        {
            _report.OfferLines.Clear();
            _letter.OfferLines.Clear();

            Talk();

            Assert.That(IsOpen, Is.False);
        }

        /// <summary>Line after line; the reward and Take only under the last one.</summary>
        [Test]
        public void Offer_LineAfterLine_ThenTake()
        {
            Talk();
            var view = View();
            Assert.That((view.QuestName.text, view.Words.text), Is.EqualTo(("Report", "Report offer 1")));
            Assert.That(Buttons(view), Is.EqualTo((true, false, false)));
            Assert.That((view.RewardHeader.gameObject.activeSelf, ShownRewards(view)), Is.EqualTo((false, 0)));

            _stage.Click(view.Next);
            Assert.That(view.Words.text, Is.EqualTo("Report offer 2"));
            Assert.That(Buttons(view), Is.EqualTo((false, true, false)));
            Assert.That((view.RewardHeader.gameObject.activeSelf, ShownRewards(view)), Is.EqualTo((true, 1)));

            _stage.Click(view.Take);
            _stage.Click(view.Take);
            // Drawn anew before the order's tick.
            Frame();
            _stage.Click(view.Take);
            Assert.That(Sent.Takes, Is.EqualTo(new[] { new ContentId(Report) }), "once");
            Assert.That(Sent.Characters, Is.EqualTo(new[] { Hero }), "for who came up");
            Assert.That(view.Take.interactable, Is.False, "held");
        }

        /// <summary>What it asks stands between the words and the reward, a line of room on each side, under the offer's last line only.</summary>
        [Test]
        public void Offer_LastLine_SaysWhatItAsks()
        {
            Talk();
            var view = View();
            Assert.That(ShownObjectives(view), Is.Empty, "more to say");

            _stage.Click(view.Next);

            var line = ShownObjectives(view).Single();
            Assert.That(line.text, Is.EqualTo("Bring Rat tail to the stash: 1"));
            Assert.That(line.rectTransform.anchoredPosition.y, Is.EqualTo(view.Words.rectTransform.anchoredPosition.y - ((view.Words.textInfo.lineCount + 1) * view.LineHeight)));
            Assert.That(view.RewardHeader.rectTransform.anchoredPosition.y, Is.EqualTo(line.rectTransform.anchoredPosition.y - (2f * view.LineHeight)));
        }

        /// <summary>A taken quest's lines count along while the window stands there, a met one in its color; its claim says none.</summary>
        [Test]
        public void TakenQuest_SaysItsProgress_Live()
        {
            TearDown();
            CreateStage(0, 3);
            Sim.EntityManager.GetBuffer<CompletedQuest>(Sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId(Report) });
            Sim.TakeQuest(Letter, Hero);
            Sim.Give(Sim.Stash, NpcContent.Reward, 1);
            Sim.Tick();
            Talk();
            var view = View();
            Assert.That(view.Words.text, Is.EqualTo("Letter met"), "precondition");
            string potion = _stage.Panel.Assets.ItemName(new ContentId(NpcContent.Reward));
            Assert.That(ShownObjectives(view).Select(line => line.text), Is.EqualTo(new[] { "Bring Rat tail to the stash: 0/3", $"Bring {potion} to the stash: 1/1" }));
            Assert.That(ShownObjectives(view).Select(line => line.color), Is.EqualTo(new[] { _stage.Panel.Ui.Config.TextColor, _stage.Panel.Ui.Config.SuccessColor }));

            Sim.Give(Sim.Stash, "rat_tail", 2);
            Tick();
            Assert.That(ShownObjectives(view)[0].text, Is.EqualTo("Bring Rat tail to the stash: 2/3"));

            Sim.Give(Sim.Stash, "rat_tail", 1);
            Tick();
            Assert.That(view.Words.text, Is.EqualTo("Letter done 1"), "precondition");
            Assert.That(ShownObjectives(view), Is.Empty);
        }

        /// <summary>Both offers have one line, so the second one's Take stands where the first one's was clicked: the double click takes only the first.</summary>
        [Test]
        public void OneLineOffers_DoubleClickOnTake_TakesOnlyTheFirst()
        {
            _report.OfferLines.RemoveAt(1);
            _letter.OfferLines.RemoveAt(1);
            Talk();
            _stage.Click(View().Take);
            Deliver();
            Assert.That((View().QuestName.text, View().Take.gameObject.activeSelf), Is.EqualTo(("Letter", true)), "precondition");

            _stage.Click(View().Take);
            Assert.That(Sent.Takes, Is.Empty, "the same double click");

            Frame();
            _stage.Click(View().Take);
            Assert.That(Sent.Takes, Is.EqualTo(new[] { new ContentId(Letter) }), "a click after a moment");
        }

        /// <summary>What it asks for is in the stash already, so its Claim stands where its Take was clicked: the double click doesn't claim it unread.</summary>
        [Test]
        public void OneLineOffer_MetAlready_DoubleClickOnTake_DoesNotClaim()
        {
            _report.OfferLines.RemoveAt(1);
            _report.DoneLines.RemoveAt(1);
            Sim.Give(Sim.Stash, "rat_tail", 1);
            Talk();
            _stage.Click(View().Take);
            Deliver();
            Assert.That((View().QuestName.text, View().Claim.gameObject.activeSelf), Is.EqualTo(("Report", true)), "precondition");

            _stage.Click(View().Claim);
            Assert.That(Sent.TurnIns, Is.Empty, "the same double click");

            Frame();
            _stage.Click(View().Claim);
            Assert.That(Sent.TurnIns, Is.EqualTo(new[] { new ContentId(Report) }), "a click after a moment");
        }

        [Test]
        public void OneLineClaims_DoubleClickOnClaim_ClaimsOnlyTheFirst()
        {
            _report.DoneLines.RemoveAt(1);
            _letter.DoneLines.RemoveAt(1);
            Sim.TakeQuest(Letter, Hero);
            Finish(Report);
            Sim.Give(Sim.Stash, "rat_tail", 1);
            Sim.Tick();
            Talk();
            _stage.Click(View().Claim);
            Deliver();
            Assert.That((View().QuestName.text, View().Claim.gameObject.activeSelf), Is.EqualTo(("Letter", true)), "precondition");

            _stage.Click(View().Claim);
            Assert.That(Sent.TurnIns, Is.Empty, "the same double click");

            Frame();
            _stage.Click(View().Claim);
            Assert.That(Sent.TurnIns, Is.EqualTo(new[] { new ContentId(Letter) }), "a click after a moment");
        }

        /// <summary>After the first quest is taken the guard goes on to the second, and with that taken too it has nothing new to say.</summary>
        [Test]
        public void Taken_GoesOnToTheNextOffer_ThenCloses()
        {
            Talk();
            TakeShown();
            var view = View();
            Assert.That((view.QuestName.text, view.Words.text), Is.EqualTo(("Letter", "Letter offer 1")));
            Assert.That(view.Message.text, Is.Empty);

            TakeShown();

            Assert.That(IsOpen, Is.False);
        }

        [Test]
        public void Claim_SaysItsLines_SendsTheClaim_ThenTheNextOffer()
        {
            Finish(Report);
            Talk();
            var view = View();
            Assert.That((view.QuestName.text, view.Words.text), Is.EqualTo(("Report", "Report done 1")));
            _stage.Click(view.Next);
            Assert.That(view.Words.text, Is.EqualTo("Report done 2"));
            Assert.That(Buttons(view), Is.EqualTo((false, false, true)));

            _stage.Click(view.Claim);
            Assert.That(Sent.TurnIns, Is.EqualTo(new[] { new ContentId(Report) }));
            Assert.That(Sent.Characters, Is.EqualTo(new[] { Hero }));
            Deliver();

            Assert.That((view.QuestName.text, view.Words.text), Is.EqualTo(("Letter", "Letter offer 1")));
            Assert.That(view.Message.text, Is.EqualTo("Claimed: Report."));
        }

        /// <summary>With nothing left to say it stays, "Claimed" under its last words, past the line's own time, until the character walks off.</summary>
        [Test]
        public void LastClaim_StaysWithClaimed_NoButtons()
        {
            ClaimTheLast();

            for (int i = 0; i < 20; i++)
            {
                Tick();
            }

            Assert.That(IsOpen, Is.True);
            var view = View();
            Assert.That((view.Words.text, view.Message.text), Is.EqualTo(("Report done 2", "Claimed: Report.")));
            Assert.That(Buttons(view), Is.EqualTo((false, false, false)));

            Sim.Teleport(Hero, NpcContent.Place - new float2(4f, 0f));
            Tick();
            Assert.That(IsOpen, Is.False);
        }

        /// <summary>A quest that comes up while the window stands there is said at once.</summary>
        [Test]
        public void AfterTheLastClaim_ANewQuest_IsOffered()
        {
            ClaimTheLast();
            Assert.That(Buttons(View()), Is.EqualTo((false, false, false)), "precondition");

            Sim.EntityManager.GetBuffer<CompletedQuest>(Sim.QuestLogEntity).RemoveAt(0);
            Tick();

            Assert.That((View().QuestName.text, View().Words.text), Is.EqualTo(("Letter", "Letter offer 1")));
            Assert.That(Buttons(View()), Is.EqualTo((true, false, false)));
            TakeShown();
            Assert.That(IsOpen, Is.False, "over with the take, as any other");
        }

        /// <summary>A new talk begins anew: with nothing to say the window of the last claim closes, else it says it.</summary>
        [Test]
        public void AfterTheLastClaim_ANewTalk_BeginsAnew([Values] bool hasQuest)
        {
            ClaimTheLast();
            Assert.That(IsOpen, Is.True, "precondition");
            if (hasQuest)
            {
                Sim.EntityManager.GetBuffer<CompletedQuest>(Sim.QuestLogEntity).RemoveAt(0);
                Sim.Tick();
            }

            Talk();

            Assert.That(IsOpen, Is.EqualTo(hasQuest));
            if (hasQuest)
            {
                Assert.That(View().Words.text, Is.EqualTo("Letter offer 1"));
            }
        }

        /// <summary>A claim before is no reason to stay: after the take that ends the talk it closes.</summary>
        [Test]
        public void ClaimThenLastTake_Closes()
        {
            Finish(Report);
            Talk();
            _stage.Click(View().Next);
            _stage.Click(View().Claim);
            Deliver();
            Assert.That(View().QuestName.text, Is.EqualTo("Letter"), "precondition");

            TakeShown();

            Assert.That(IsOpen, Is.False);
        }

        /// <summary>Another group's character comes up to the guard while the player reads: the window is the watched one's.</summary>
        [Test]
        public void ArrivalOfAnUnwatchedGroup_ChangesNothing()
        {
            var other = Sim.Hire("other", "warrior");
            var group = Sim.CreateGroup(other);
            Sim.SendGroup(group, NpcContent.Arena);
            Sim.SetControlMode(other, ControlMode.Manual);
            Sim.Teleport(other, new float2(9f, 1.5f));
            Sim.Observe(group);
            Sim.OrderManualApproach(other, _guard);
            Sim.Observe(Sim.EntityManager.GetComponentData<GroupMember>(Hero).Group);
            Frame();
            Talk();
            _stage.Click(View().Next);
            Sim.SetControlMode(Hero, ControlMode.Manual);
            Sim.EnableSystem<CharacterDecisionSystem>();

            bool hasArrived = false;
            for (int i = 0; i < 60 && !hasArrived; i++)
            {
                Sim.Tick();
                hasArrived = Sim.Events<TalkedEvent>().Length > 0;
                Frame();
            }

            Assert.That(hasArrived, Is.True, "precondition");
            Assert.That(IsOpen, Is.True);
            Assert.That(View().Words.text, Is.EqualTo("Report offer 2"));
            Assert.That(_stage.Panel.Talk.Character, Is.EqualTo(Hero));
        }

        /// <summary>Every tooltip of the window is attached: hovering it throws nothing, and a reward says what it is.</summary>
        [Test]
        public void EveryTipHovered_ThrowsNothing()
        {
            Talk();
            _stage.Click(View().Next);
            var view = View();
            var tips = view.GetComponentsInChildren<PointerTip>();
            Assert.That(tips, Is.SupersetOf(new PointerTip[] { view.TitleTip, view.TakeTip }));
            foreach (var tip in tips)
            {
                Assert.DoesNotThrow(() => tip.OnPointerEnter(new UnityEngine.EventSystems.PointerEventData(null)), $"{tip.transform.parent.name}/{tip.name}");
                tip.Leave();
            }

            _stage.Hover(view.Rewards.Single(reward => reward.gameObject.activeSelf).Slot);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.True);
        }

        /// <summary>The refusal is read beside the done lines, which stay, and the claim goes through once there is room.</summary>
        [Test]
        public void Claim_BagFull_RefusalShown_TheLinesStay()
        {
            Finish(Report);
            FillBag();
            Talk();
            var view = View();
            _stage.Click(view.Next);

            _stage.Click(view.Claim);
            Deliver();

            Assert.That(view.Message.text, Is.EqualTo(QuestRefusals.BagFull));
            Assert.That(view.Message.preferredWidth, Is.LessThanOrEqualTo(view.Message.rectTransform.rect.width), "in full");
            Assert.That((view.QuestName.text, view.Words.text), Is.EqualTo(("Report", "Report done 2")));
            Assert.That((Buttons(view), view.Claim.interactable), Is.EqualTo(((false, false, true), true)));

            Sim.Unload(Hero);
            _stage.Click(view.Claim);
            Deliver();
            Assert.That(Sim.CompletedQuests, Is.EqualTo(new[] { new ContentId(Report) }));
            Assert.That(view.QuestName.text, Is.EqualTo("Letter"));
        }

        [Test]
        public void LogFull_OffersButTakeIsOff_SayingWhy()
        {
            var config = Sim.GetSingleton<SimConfig>();
            config.MaxActiveQuests = 0;
            Sim.SetSingleton(config);
            Talk();
            var view = View();
            _stage.Click(view.Next);

            Assert.That((Buttons(view), view.Take.interactable), Is.EqualTo(((false, true, false), false)));
            view.TakeTip.OnPointerEnter(new UnityEngine.EventSystems.PointerEventData(null));
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.True);
            _stage.Click(view.Take);
            Assert.That(Sent.Takes, Is.Empty);
        }

        /// <summary>A taken quest is what a new talk is about when nothing is new: its lines, no order.</summary>
        [Test]
        public void TakenQuest_ItsMetLines_NoOrder()
        {
            Sim.TakeQuest(Report, Hero);
            Sim.TakeQuest(Letter, Hero);

            Talk();

            var view = View();
            Assert.That((view.QuestName.text, view.Words.text), Is.EqualTo(("Report", "Report met")));
            Assert.That(Buttons(view), Is.EqualTo((false, false, false)));
            Assert.That(ShownRewards(view), Is.Zero);
        }

        [Test]
        public void TakenQuestFinishedMeanwhile_GoesOnToItsClaim()
        {
            Sim.TakeQuest(Report, Hero);
            Sim.TakeQuest(Letter, Hero);
            Talk();

            Sim.Give(Sim.Stash, "rat_tail", 1);
            Tick();

            Assert.That(View().Words.text, Is.EqualTo("Report done 1"));
        }

        [Test]
        public void NewTalk_BeginsAnew()
        {
            Talk();
            _stage.Click(View().Next);

            Talk();

            Assert.That(View().Words.text, Is.EqualTo("Report offer 1"));
        }

        public enum End
        {
            Walked,
            Died,
            Unwatched,
        }

        [Test]
        public void Closes_WhenTheTalkCannotGoOn([Values] End end)
        {
            Talk();
            switch (end)
            {
                case End.Walked:
                    Sim.Teleport(Hero, NpcContent.Place - new float2(4f, 0f));
                    break;
                case End.Died:
                    Sim.RequestDamage(Hero, 100_000);
                    break;
                default:
                    Sim.Observe(Entity.Null);
                    break;
            }

            Tick();

            Assert.That(IsOpen, Is.False);
        }

        /// <summary>The pooled view keeps nothing of the last talk.</summary>
        [Test]
        public void Reopened_FromItsStart_NoMessage()
        {
            RefuseAClaim();
            Windows.TryCloseFocused();

            Talk();

            Assert.That((View().Words.text, View().Message.text), Is.EqualTo(("Report done 1", "")));
        }

        [Test]
        public void Forget_LeavesNothingOfTheTalk()
        {
            RefuseAClaim();
            var view = View();

            view.Forget();

            Assert.That((view.QuestName.text, view.Words.text, view.Message.text), Is.EqualTo(("", "", "")));
            Assert.That(Buttons(view), Is.EqualTo((false, false, false)));
        }

        [Test]
        public void Unchanged_NoAllocation()
        {
            Talk();
            _stage.Click(View().Next);
            Frame();
            Frame();

            Assert.That(() =>
            {
                _stage.Panel.Talks.Sync();
                Windows.Refresh(0f);
            }, Is.Not.AllocatingGCMemory());
        }

        /// <summary>
        /// Whatever a shipped NPC says needs no scroll bar: a line of an offer, the last one with what the quest asks and gives, its words
        /// while the quest is taken, and the thanks with the reward. Only the rat king's rewards leave no room for its words: the player
        /// scrolls to them, and the words are seen at once.
        /// </summary>
        [Test]
        public void ShippedQuests_EveryLine_Fits()
        {
            Talk();
            var view = View();
            var assets = _stage.Panel.Assets;
            using var shipped = new SimTestWorld(new ShippedContent().Create(), ticks: 1);
            var reader = new QuestsReader(shipped.World, assets);
            reader.Read();
            var quests = reader.Snapshot.Value.Quests.Where(quest => !quest.Giver.IsNone).ToList();
            var tooLong = new List<string>();

            foreach (var quest in quests)
            {
                Assert.That(assets.TryGetQuest(quest.Id, out var words), Is.True);
                Draw(quest, words!.OfferLines, isOffer: true, isTaken: false);
                Draw(quest, words.MetLines.Count > 0 ? words.MetLines : words.OfferLines, isOffer: false, isTaken: true);
                Draw(quest, words.DoneLines, isOffer: false, isTaken: false);
            }

            Assert.That(quests, Has.Count.GreaterThan(3), "precondition: Marta's and Hask's at least");
            Assert.That(tooLong, Is.Empty);

            void Draw(QuestFacts quest, IReadOnlyList<string> lines, bool isOffer, bool isTaken)
            {
                for (int i = 0; i < lines.Count; i++)
                {
                    bool isLast = i == lines.Count - 1;
                    view.DrawWords(quest, lines[i], isLast && !isTaken, isTaken || (isLast && isOffer), isTaken, default);
                    // Laid out anew in the place made for it.
                    view.Words.ForceMeshUpdate();
                    bool isOnlyWords = quest.Id == new ContentId("the_rat_king");
                    float height = isOnlyWords ? (1 + view.Words.textInfo.lineCount) * view.LineHeight : view.Scroll.content.rect.height;
                    if (view.Words.isTextOverflowing || height > view.Scroll.viewport.rect.height)
                    {
                        tooLong.Add(lines[i]);
                    }
                }
            }
        }

        /// <summary>The quests window shows the guard's quest with who gives it, and only lets it be abandoned.</summary>
        [Test]
        public void QuestsWindow_SaysWhoGivesIt_OnlyAbandon([Values] bool isReady)
        {
            if (isReady)
            {
                Finish(Report);
            }
            else
            {
                Sim.TakeQuest(Report, Hero);
            }

            Frame();
            Windows.Open(WindowId.Quests);
            Frame();
            var view = _stage.Panel.Ui.Canvas.GetComponentsInChildren<QuestsView>().Single();
            Assert.That(view.Chosen, Is.EqualTo(new ContentId(Report)), "precondition");

            Assert.That(view.Description.text, Is.EqualTo($"From {GuardName}, Arena\nReport description."));
            Assert.That((view.Claim.gameObject.activeSelf, view.Abandon.gameObject.activeSelf, view.Take.gameObject.activeSelf), Is.EqualTo((false, true, false)));
            Assert.That(((RectTransform)view.Abandon.transform).anchoredPosition, Is.EqualTo(((RectTransform)view.Claim.transform).anchoredPosition), "no hole at the right");
            Assert.That(_stage.Panel.View.QuestsMark.gameObject.activeSelf, Is.EqualTo(isReady), "the mark counts it");

            _stage.Click(view.Tabs[(int)QuestsTab.Available]);
            Frame();
            _stage.Click(view.Rows.Single(row => row.gameObject.activeSelf && row.Quest == new ContentId(Letter)).Button);
            Frame();
            Assert.That(view.Take.gameObject.activeSelf, Is.False);
            view.TakeClicked!.Invoke();
            Assert.That(Sent.Takes, Is.Empty);
        }

        /// <summary>Who gives it and where costs a steady frame nothing.</summary>
        [Test]
        public void QuestsWindow_SteadyFrames_NoAllocation()
        {
            Sim.TakeQuest(Report, Hero);
            Frame();
            var window = Windows.Open(WindowId.Quests);
            Frame();
            Assert.That(_stage.Panel.Ui.Canvas.GetComponentsInChildren<QuestsView>().Single().Chosen, Is.EqualTo(new ContentId(Report)), "precondition");
            float now = 1f;
            for (int i = 0; i < 5; i++)
            {
                window.Refresh(now += 0.05f);
            }

            Assert.That(() => window.Refresh(now += 0.05f), Is.Not.AllocatingGCMemory());
        }

        /// <summary>It has no Take whose tooltip could say the level: the quests window's line does.</summary>
        [Test]
        public void QuestsWindow_NeedsLevel_SaysTheLevel()
        {
            TearDown();
            CreateStage(6);
            Windows.Open(WindowId.Quests);
            var view = _stage.Panel.Ui.Canvas.GetComponentsInChildren<QuestsView>().Single();
            _stage.Click(view.Tabs[(int)QuestsTab.Available]);
            Frame();
            var row = view.Rows.Single(shown => shown.gameObject.activeSelf && shown.Quest == new ContentId(Letter));
            _stage.Click(row.Button);
            Frame();

            Assert.That(row.Name.color, Is.EqualTo(_stage.Panel.Ui.Config.DisabledTextColor));
            Assert.That(view.Take.gameObject.activeSelf, Is.False);
            Assert.That(view.Message.text, Is.EqualTo("Needs level 6"));

            Sim.SetLevel(Hero, 6);
            Tick();
            Assert.That(view.Chosen, Is.EqualTo(new ContentId(Letter)), "still chosen");
            Assert.That(view.Message.text, Is.Empty);
        }

        /// <summary>Every word a take or a claim can be refused with is the window's own; an abandon isn't ordered here.</summary>
        [Test]
        public void Refusal_EveryWordOfATakeOrAClaim_ShownAsOwn()
        {
            var words = typeof(QuestRefusals).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string))
                .Select(field => (string)field.GetRawConstantValue())
                .Where(word => word != QuestRefusals.Training)
                .ToList();
            Assert.That(words, Has.Count.GreaterThanOrEqualTo(8), "precondition: the words are found");
            Talk();
            var view = View();
            _stage.Click(view.Next);
            foreach (var word in words)
            {
                _stage.Click(view.Take);
                Sent.Clear();
                _stage.Rejections.Say(word);
                Tick();
                Assert.That(view.Message.text, Is.EqualTo(word), word);
            }
        }

        /// <summary>The hero talks to the guard, and the frame that shows it.</summary>
        private void Talk()
        {
            Sim.SetSingleton(new LastTalk { Number = Sim.GetSingleton<LastTalk>().Number + 1, Character = Hero, Npc = _guard });
            Frame();
        }

        /// <summary>The quest taken, and what it asks for in the stash.</summary>
        private void Finish(string quest)
        {
            Sim.TakeQuest(quest, Hero);
            Sim.Give(Sim.Stash, "rat_tail", 1);
            Sim.Tick();
        }

        /// <summary>The letter is done already, first in the log, and the report's claim leaves the guard nothing to say.</summary>
        private void ClaimTheLast()
        {
            Sim.EntityManager.GetBuffer<CompletedQuest>(Sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId(Letter) });
            Finish(Report);
            Talk();
            _stage.Click(View().Next);
            _stage.Click(View().Claim);
            Deliver();
        }

        private void FillBag()
        {
            int slots = Sim.EntityManager.GetBuffer<InventorySlot>(Hero).Length;
            for (int i = 0; i < slots; i++)
            {
                Sim.EntityManager.GetBuffer<InventorySlot>(Hero).ElementAt(i) = default;
                Sim.Put(_stage.Bag, i, "leather_cap", 1);
            }
        }

        /// <summary>A moment after the offer came, through it to its Take, and the tick that takes it.</summary>
        private void TakeShown()
        {
            Frame();
            var view = View();
            _stage.Click(view.Next);
            _stage.Click(view.Take);
            Deliver();
        }

        /// <summary>What was sent, handled by a tick as the real sender's requests are, and its frame.</summary>
        private void Deliver()
        {
            foreach (var quest in Sent.Takes)
            {
                Sim.Queue(new TakeQuestRequest { QuestId = quest, Character = Hero });
            }

            foreach (var quest in Sent.TurnIns)
            {
                Sim.Queue(new TurnInQuestRequest { QuestId = quest, Character = Hero });
            }

            Sent.Clear();
            Tick();
        }

        /// <summary>The report is claimed with a full bag: its refusal stands in the window.</summary>
        private void RefuseAClaim()
        {
            Finish(Report);
            FillBag();
            Talk();
            _stage.Click(View().Next);
            _stage.Click(View().Claim);
            Deliver();
            Assert.That(View().Message.text, Is.Not.Empty, "precondition");
        }

        private void Tick()
        {
            Sim.Tick();
            Frame();
        }

        /// <summary>As the game's: the tick clock and the rejections first, then the UI's.</summary>
        private void Frame()
        {
            _stage.Panel.Clock.Observe(0f);
            _stage.Rejections.Sync();
            _stage.Refresh();
        }

        private NpcView View()
        {
            return _stage.Panel.Ui.Canvas.GetComponentsInChildren<NpcView>().Single();
        }

        private (bool Next, bool Take, bool Claim) Buttons(NpcView view)
        {
            return (view.Next.gameObject.activeSelf, view.Take.gameObject.activeSelf, view.Claim.gameObject.activeSelf);
        }

        /// <summary>The lines of what the quest asks, from the top.</summary>
        private List<TMP_Text> ShownObjectives(NpcView view)
        {
            return view.Scroll.content.GetComponentsInChildren<TMP_Text>().Where(text => text.name == "Objective").OrderByDescending(text => text.rectTransform.anchoredPosition.y).ToList();
        }

        private int ShownRewards(NpcView view)
        {
            return view.Rewards.Count(reward => reward.gameObject.activeSelf);
        }

        private QuestAsset CreateQuest(string key, string name, NpcAsset giver)
        {
            var quest = Create<QuestAsset>(key);
            quest.DisplayName = name;
            quest.Description = $"{name} description.";
            quest.Giver = giver;
            quest.OfferLines.AddRange(new[] { $"{name} offer 1", $"{name} offer 2" });
            quest.MetLines.Add($"{name} met");
            quest.DoneLines.AddRange(new[] { $"{name} done 1", $"{name} done 2" });
            return quest;
        }

        private T Create<T>(string key) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = key;
            _created.Add(asset);
            return asset;
        }
    }
}
