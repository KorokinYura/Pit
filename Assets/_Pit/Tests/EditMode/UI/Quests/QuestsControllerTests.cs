using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Quests;
using Pit.UI.Village;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Quests
{
    /// <summary>
    /// What the player does in the shipped quests window (decisions 32 to 39) and what it sends. The simulation's quests are
    /// the test content's: rat_hunt (kill 3 rats in the field, repeatable, 30 gold and a rage potion), king_slayer (needs
    /// rat_hunt), tail_collector (kill 2 rats, bring 3 rat tails, repeatable) and veteran (reach level 3); the log holds 5.
    /// A frame here syncs the rejections before the windows, as the presentation loop does before the UI's.
    /// </summary>
    public sealed class QuestsControllerTests
    {
        private const string NotTakenLine = "The quest was not taken.";
        private const string NotClaimedLine = "The quest was not claimed.";
        private InventoryStage _stage = null!;
        private EditModeInput? _input;
        private readonly System.Collections.Generic.List<Object> _copies = new System.Collections.Generic.List<Object>();

        private SimTestWorld Sim => _stage.Sim;

        private RecordingQuestSender Sent => _stage.Panel.QuestOrders;

        private UiConfig Config => _stage.Panel.Ui.Config;

        private WindowStack Windows => _stage.Panel.Windows;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
            try
            {
                // The quest log, the stash and the wallet exist from the first tick.
                _stage.Tick();
            }
            catch
            {
                _stage.Dispose();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _input?.Dispose();
            _input = null;
            _stage?.Dispose();
            _copies.ForEach(Object.DestroyImmediate);
            _copies.Clear();
        }

        [Test]
        public void OpenedByBoard_OnAvailable_ByKeyOrButton_OnTakenWhenAnyTaken()
        {
            new BuildingWindows(Windows, _stage.Panel.Assets).Open(BuildingKind.QuestBoard);
            Frame();
            Assert.That(View().Tab, Is.EqualTo(QuestsTab.Available), "the board");
            Windows.TryCloseFocused();

            _stage.Click(_stage.Panel.View.QuestsButton);
            Frame();
            Assert.That(Windows.IsOpen(WindowId.Quests), Is.True);
            Assert.That(View().Tab, Is.EqualTo(QuestsTab.Available), "the button with nothing taken");
            _stage.Click(_stage.Panel.View.QuestsButton);
            Frame();
            Assert.That(Windows.IsOpen(WindowId.Quests), Is.False, "the button toggles it");

            Sim.TakeQuest("rat_hunt");
            Frame();
            _stage.Click(_stage.Panel.View.QuestsButton);
            Frame();
            Assert.That(View().Tab, Is.EqualTo(QuestsTab.Taken), "the button with a quest taken");
            Windows.TryCloseFocused();

            _input = new EditModeInput();
            _stage.Panel.Controls.Start();
            _input.Press(Key.J);
            Frame();
            _input.Release();
            Assert.That(Windows.IsOpen(WindowId.Quests), Is.True, "J");
            Assert.That(View().Tab, Is.EqualTo(QuestsTab.Taken));
        }

        [Test]
        public void BoardClickedWhileOpenOnTaken_FrontAndAvailable()
        {
            Sim.TakeQuest("rat_hunt");
            Frame();
            var quests = OpenByButton();
            Assert.That(quests.Tab, Is.EqualTo(QuestsTab.Taken), "precondition");
            var stash = _stage.OpenStash();
            Assert.That(Windows.IsOpen(WindowId.Quests), Is.True, "precondition: both open");

            new BuildingWindows(Windows, _stage.Panel.Assets).Open(BuildingKind.QuestBoard);
            Frame();

            Assert.That(View(), Is.SameAs(quests), "the same window");
            Assert.That(quests.transform.GetSiblingIndex(), Is.GreaterThan(stash.transform.GetSiblingIndex()), "in front");
            Assert.That(quests.Tab, Is.EqualTo(QuestsTab.Available));
            Assert.That(Windows.IsOpen(WindowId.Stash), Is.True);
        }

        [Test]
        public void Take_SendsQuestId_HeldOneTick_ThenFromState()
        {
            var view = OpenOnBoard();
            var first = ChosenQuest(view);
            Assert.That(view.Take.interactable, Is.True, "precondition");

            _stage.Click(view.Take);
            Assert.That(Sent.Takes, Is.EqualTo(new[] { first }));
            Assert.That(view.Take.interactable, Is.False, "held");
            Frame();
            Assert.That(view.Take.interactable, Is.False, "held until a tick has run");
            _stage.Click(view.Take);
            Assert.That(Sent.Takes, Has.Count.EqualTo(1));

            Deliver();
            Tick();
            Assert.That(Sim.ActiveQuests.Select(quest => quest.QuestId), Is.EqualTo(new[] { first }));
            Assert.That(ChosenQuest(view), Is.Not.EqualTo(first), "it left Available: the first row is chosen");
            Assert.That(view.Take.interactable, Is.True, "decided by the state again");
            Assert.That(view.Message.text, Is.Empty, "taken: nothing to say");
        }

        /// <summary>Review Focus 2.</summary>
        [Test]
        public void Take_DoubleClickSameFrame_SendsOnce()
        {
            var view = OpenOnBoard();

            _stage.Click(view.Take);
            _stage.Click(view.Take);

            Assert.That(Sent.Takes, Has.Count.EqualTo(1));
        }

        /// <summary>Review Focus 2: two ticks ran in the frame, so the refusal's reason is gone; the button comes back all the same.</summary>
        [Test]
        public void Take_RefusalLostInMultiTickFrame_ButtonBackAfterTick()
        {
            var view = OpenOnBoard();
            var first = ChosenQuest(view);
            _stage.Click(view.Take);
            Sent.Clear();

            Sim.Tick();
            Tick();

            Assert.That(ChosenQuest(view), Is.EqualTo(first), "never taken");
            Assert.That(view.Take.interactable, Is.True, "the button is back");
            Assert.That(view.Message.text, Is.EqualTo(NotTakenLine));
            Assert.That(view.Message.color, Is.EqualTo(Config.WarningColor));
        }

        [Test]
        public void Take_LogFull_Off_TooltipSaysWhy()
        {
            Sim.TakeQuest("rat_hunt");
            SetMaxActive(1);
            var view = OpenOnBoard();

            Assert.That(view.Count.text, Is.EqualTo("Taken 1/1"));
            Assert.That(view.Count.color, Is.EqualTo(Config.WarningColor), "at the limit");
            Assert.That(ShownNames(view), Has.Length.GreaterThan(0), "still listed");
            Assert.That(view.Take.interactable, Is.False);
            _stage.Panel.Hover(view.Take);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo(QuestRefusals.LogFull));
            _stage.Click(view.Take);
            Assert.That(Sent.Count, Is.Zero);

            SetMaxActive(5);
            Frame();
            Assert.That(view.Count.text, Is.EqualTo("Taken 1/5"));
            Assert.That(view.Count.color, Is.EqualTo(Config.HotkeyColor));
            Assert.That(view.Take.interactable, Is.True);
        }

        /// <summary>Gray whether chosen or not, last, its Take off and saying the level; a level gained with the window open turns it on.</summary>
        [Test]
        public void Take_NeedsLevel_GrayLast_TooltipSaysTheLevel_OnOnceReached()
        {
            RestageWithLevel("rat_hunt", 6);
            Sim.SetLevel(_stage.Hero, 5);
            Tick();
            var view = OpenOnBoard();
            var gated = ShownRows(view).Last();
            Assert.That(gated.Quest, Is.EqualTo(Id("rat_hunt")), "after those that can be taken");
            Assert.That(gated.Name.color, Is.EqualTo(Config.DisabledTextColor));
            Assert.That(view.Take.interactable, Is.True, "precondition: another one is chosen");

            Choose(view, Id("rat_hunt"));
            Assert.That(gated.Name.color, Is.EqualTo(Config.DisabledTextColor), "chosen");
            Assert.That(view.Take.interactable, Is.False);
            _stage.Panel.Hover(view.Take);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo("Needs level 6"));
            _stage.Click(view.Take);
            Assert.That(Sent.Count, Is.Zero);

            Sim.SetLevel(_stage.Hero, 6);
            Tick();
            Assert.That(ChosenQuest(view), Is.EqualTo(Id("rat_hunt")), "still chosen");
            Assert.That(ShownRows(view).Single(row => row.Quest == Id("rat_hunt")).Name.color, Is.EqualTo(Config.TitleColor));
            Assert.That(view.Take.interactable, Is.True);
            _stage.Click(view.Take);
            Deliver();
            Tick();
            Assert.That(Sim.ActiveQuests.Single().QuestId, Is.EqualTo(Id("rat_hunt")));
        }

        /// <summary>The window's line says the level while such a quest is chosen, and only then; a refusal goes first.</summary>
        [Test]
        public void NeedsLevel_SaidOnTheLine_BehindARefusal_UntilAnotherIsChosenOrReached()
        {
            RestageWithLevel("rat_hunt", 6);
            Sim.SetLevel(_stage.Hero, 5);
            Tick();
            var view = OpenOnBoard();
            var other = ChosenQuest(view);
            Assert.That(view.Message.text, Is.Empty, "precondition: one that can be taken is chosen");

            Choose(view, Id("rat_hunt"));
            Assert.That((view.Message.text, view.Message.color), Is.EqualTo(("Needs level 6", Config.WarningColor)));
            Assert.That(view.Message.preferredWidth, Is.LessThanOrEqualTo(view.Message.rectTransform.rect.width), "in full");
            Choose(view, other);
            Assert.That(view.Message.text, Is.Empty, "another one chosen");

            _stage.Click(view.Take);
            Sent.Clear();
            Tick();
            Choose(view, Id("rat_hunt"));
            Assert.That(view.Message.text, Is.EqualTo(NotTakenLine), "a refusal first");
            for (int i = 0; i <= Config.RejectionSeconds + 1f; i++)
            {
                Frame();
            }

            Assert.That(view.Message.text, Is.EqualTo("Needs level 6"), "back after it");

            _stage.Click(view.Tabs[(int)QuestsTab.Completed]);
            Frame();
            Assert.That(view.Message.text, Is.Empty, "another tab");
            _stage.Click(view.Tabs[(int)QuestsTab.Available]);
            Frame();
            Assert.That(view.Message.text, Is.EqualTo("Needs level 6"));

            Sim.SetLevel(_stage.Hero, 6);
            Tick();
            Assert.That(ChosenQuest(view), Is.EqualTo(Id("rat_hunt")), "still chosen");
            Assert.That(view.Message.text, Is.Empty, "reached");
        }

        /// <summary>The highest character goes away with the window open: the next highest one counts.</summary>
        [Test]
        public void NeedsLevel_HighestCharacterGone_GrayAgain()
        {
            RestageWithLevel("rat_hunt", 6);
            var highest = Sim.Hire("Mira", "warrior");
            Sim.SetLevel(highest, 6);
            Tick();
            var view = OpenOnBoard();
            Choose(view, Id("rat_hunt"));
            Assert.That(view.Take.interactable, Is.True, "precondition: reached");

            Sim.EntityManager.DestroyEntity(highest);
            Tick();

            Assert.That(ChosenQuest(view), Is.EqualTo(Id("rat_hunt")), "still chosen");
            Assert.That(ShownRows(view).Last().Quest, Is.EqualTo(Id("rat_hunt")));
            Assert.That(ShownRows(view).Last().Name.color, Is.EqualTo(Config.DisabledTextColor));
            Assert.That(view.Take.interactable, Is.False);
            Assert.That(view.Message.text, Is.EqualTo("Needs level 6"));
        }

        /// <summary>Each quest says its own level, and a full log doesn't hide it.</summary>
        [Test]
        public void Take_NeedsLevel_EachItsOwn_AlsoWithAFullLog()
        {
            RestageWithLevel("rat_hunt", 6, "tail_collector", 7);
            SetMaxActive(0);
            var view = OpenOnBoard();
            foreach (var (quest, words) in new[] { ("rat_hunt", "Needs level 6"), ("tail_collector", "Needs level 7"), ("veteran", QuestRefusals.LogFull) })
            {
                Choose(view, Id(quest));
                _stage.Panel.Hover(view.Take);
                Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo(words), quest);
            }
        }

        /// <summary>A quest waiting for a level costs a steady frame nothing.</summary>
        [Test]
        public void NeedsLevel_SteadyFrames_NoAllocation()
        {
            RestageWithLevel("rat_hunt", 6);
            var view = OpenOnBoard();
            Choose(view, Id("rat_hunt"));
            Assert.That(view.Take.interactable, Is.False, "precondition");
            Assert.That(view.Message.text, Is.EqualTo("Needs level 6"), "precondition: said");
            var window = Windows.Open(WindowId.Quests);
            float now = 1f;
            for (int i = 0; i < 5; i++)
            {
                window.Refresh(now += 0.05f);
            }

            Assert.That(() => window.Refresh(now += 0.05f), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Claim_Off_TooltipSaysWhy_OnWhenEveryObjectiveMet_SendsTurnIn()
        {
            Sim.TakeQuest("veteran");
            var view = OpenByButton();
            Assert.That(ChosenQuest(view), Is.EqualTo(Id("veteran")));
            Assert.That(view.Claim.interactable, Is.False);
            _stage.Panel.Hover(view.Claim);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo("Not every objective is met."));
            _stage.Click(view.Claim);
            Assert.That(Sent.Count, Is.Zero);

            Sim.SetLevel(_stage.Hero, 3);
            Tick();
            Assert.That(view.Claim.interactable, Is.True, "met by the shown progress");
            _stage.Click(view.Claim);

            Assert.That(Sent.TurnIns, Is.EqualTo(new[] { Id("veteran") }));
            Assert.That(view.Claim.interactable, Is.False, "held");
            Assert.That(view.Abandon.interactable, Is.False, "the quest's buttons are held");
        }

        /// <summary>Review Focus 2.</summary>
        [Test]
        public void Claim_DoubleClick_SendsOnce()
        {
            var view = ReadyVeteran();

            _stage.Click(view.Claim);
            _stage.Click(view.Claim);
            Frame();
            _stage.Click(view.Claim);

            Assert.That(Sent.TurnIns, Has.Count.EqualTo(1));
        }

        [Test]
        public void Claim_SaysClaimed_RepeatableSecondTime_SaysClaimed()
        {
            ReadyRatHunt();
            var view = OpenByButton();

            _stage.Click(view.Claim);
            Deliver();
            Tick();
            Assert.That(view.Message.text, Is.EqualTo("Claimed: Rat hunt."));
            Assert.That(view.Message.color, Is.EqualTo(Config.SuccessColor));
            WaitOutMessage(view);

            ReadyRatHunt();
            Assert.That(Sim.CompletedQuests, Is.EqualTo(new[] { Id("rat_hunt") }), "completed once: the second claim adds nothing to it");
            _stage.Click(view.Claim);
            Deliver();
            Tick();
            Assert.That(view.Message.text, Is.EqualTo("Claimed: Rat hunt."), "said again");
        }

        /// <summary>Review Focus 1: the brought tails left the stash between the click and the tick.</summary>
        [Test]
        public void Claim_ItemLeftStashMeanwhile_RefusedReasonShown()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 3);
            Sim.TakeQuest("tail_collector");
            SetProgress("tail_collector", new int4(2, 0, 0, 0));
            Sim.Tick();
            var view = OpenByButton();
            Assert.That(view.Claim.interactable, Is.True, "precondition: ready");

            _stage.Click(view.Claim);
            Sim.Put(_stage.Stash, 0, "rat_tail", 1);
            Deliver();
            Tick();

            Assert.That(Sim.ActiveQuests.Select(quest => quest.QuestId), Is.EqualTo(new[] { Id("tail_collector") }), "not claimed");
            Assert.That(view.Message.text, Is.EqualTo(QuestRefusals.NotFinished));
            Assert.That(view.Message.color, Is.EqualTo(Config.WarningColor));
            Assert.That(view.Claim.interactable, Is.False, "the shown progress is short now");
            Assert.That(view.Lines.First(line => line.gameObject.activeSelf && line.Text.text.StartsWith("Bring")).Text.text, Is.EqualTo("Bring Rat tail to the stash: 1/3"));
        }

        [Test]
        public void Claim_RewardDoesNotFitStash_RefusedReasonShown_StillReady()
        {
            Sim.SetSingleton(new SharedStash { Capacity = 1 });
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            ReadyRatHunt();
            var view = OpenByButton();

            _stage.Click(view.Claim);
            Deliver();
            Tick();

            Assert.That(view.Message.text, Is.EqualTo("The stash is full."));
            Assert.That(view.Message.color, Is.EqualTo(Config.WarningColor));
            Assert.That(view.Claim.interactable, Is.True, "finished as before");
        }

        /// <summary>Review Focus 2: a refused claim leaves nothing that could say "Claimed" when the quest is claimed later.</summary>
        [Test]
        public void Claim_RefusedThenQuestDoneLater_NeverSaysClaimed()
        {
            var view = ReadyVeteran();
            _stage.Click(view.Claim);
            Sent.Clear();
            Tick();
            Assert.That(view.Message.text, Is.EqualTo(NotClaimedLine), "still taken, no reason of its own");

            Sim.TurnInQuest("veteran");
            for (int i = 0; i < 5; i++)
            {
                Frame();
                Assert.That(view.Message.text, Does.Not.StartWith("Claimed"));
            }
        }

        [Test]
        public void Refusal_OtherCommandsReasonSameTick_NotShown_GenericLineWhenNoOwn()
        {
            var view = OpenOnBoard();
            var first = ChosenQuest(view);
            _stage.Click(view.Take);
            Sent.Clear();
            _stage.Rejections.Say(ItemRefusals.DeadCharacter);
            Tick();
            Assert.That(_stage.Rejections.Reasons, Has.Member(ItemRefusals.DeadCharacter), "precondition: another order's reason this tick");
            Assert.That(view.Message.text, Is.EqualTo(NotTakenLine));
            WaitOutMessage(view);

            Sim.TakeQuest("veteran");
            Frame();
            Assert.That(ChosenQuest(view), Is.EqualTo(first), "precondition");
            _stage.Click(view.Take);
            SetMaxActive(1);
            Deliver();
            _stage.Rejections.Say(ItemRefusals.DeadCharacter);
            Tick();
            Assert.That(_stage.Rejections.Reasons.Last(), Is.EqualTo(ItemRefusals.DeadCharacter), "precondition: the last reason is another order's");
            Assert.That(view.Message.text, Is.EqualTo(QuestRefusals.LogFull), "its own system's word");
        }

        /// <summary>Every word of QuestRefusals is the window's own, so a new one can't be missed by the window's check.</summary>
        [Test]
        public void Refusal_EveryQuestRefusal_ShownAsOwn()
        {
            var words = typeof(QuestRefusals).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string))
                .Select(field => (string)field.GetRawConstantValue())
                .ToList();
            Assert.That(words, Has.Count.GreaterThanOrEqualTo(8), "precondition: the words are found");
            var view = OpenOnBoard();
            foreach (var word in words)
            {
                _stage.Click(view.Take);
                _stage.Rejections.Say(word);
                Tick();
                Assert.That(view.Message.text, Is.EqualTo(word), word);
                WaitOutMessage(view);
            }
        }

        [Test]
        public void Abandon_AsksFirst_YesSends_NotSaidClaimed()
        {
            Sim.TakeQuest("rat_hunt");
            var view = OpenByButton();
            var confirm = _stage.Parts.Confirm;

            _stage.Click(view.Abandon);
            Assert.That(confirm.IsOpen, Is.True);
            Assert.That(confirm.Title.text, Is.EqualTo("Abandon"));
            Assert.That(confirm.Question.text, Is.EqualTo("Abandon Rat hunt? Its progress is lost."));
            Assert.That(Sent.Count, Is.Zero, "asked first");

            _stage.Click(confirm.YesButton);
            Assert.That(Sent.Abandons, Is.EqualTo(new[] { Id("rat_hunt") }));
            Deliver();
            Tick();

            Assert.That(Sim.ActiveQuests, Is.Empty);
            Assert.That(view.Message.text, Is.Empty, "an abandon is no claim");
        }

        /// <summary>Review Focus 1.</summary>
        [Test]
        public void Abandon_ConfirmAfterQuestClaimed_SendsNothing()
        {
            var view = ReadyVeteran();
            var confirm = _stage.Parts.Confirm;
            _stage.Click(view.Abandon);
            Assert.That(confirm.IsOpen, Is.True, "precondition");

            Sim.TurnInQuest("veteran");
            Frame();
            Assert.That(confirm.IsOpen, Is.True, "the question stays while the window does");
            _stage.Click(confirm.YesButton);

            Assert.That(Sent.Count, Is.Zero);
        }

        [Test]
        public void ChosenQuestLeftTab_FirstRowChosen()
        {
            var view = OpenOnBoard();
            var rows = ShownRows(view);
            Assert.That(rows, Has.Length.GreaterThanOrEqualTo(2), "precondition");
            _stage.Click(rows[1].Button);
            Frame();
            var second = ChosenQuest(view);
            Assert.That(second, Is.EqualTo(rows[1].Quest));
            Assert.That((rows[0].Button.IsChosen, rows[1].Button.IsChosen), Is.EqualTo((false, true)));

            _stage.Click(view.Tabs[(int)QuestsTab.Completed]);
            _stage.Click(view.Tabs[(int)QuestsTab.Available]);
            Frame();
            Assert.That(ChosenQuest(view), Is.EqualTo(second), "each tab keeps its quest");

            Sim.TakeQuest(KeyOf(second));
            Frame();
            Assert.That(ChosenQuest(view), Is.EqualTo(ShownRows(view)[0].Quest), "the first row");
            Assert.That(ShownRows(view)[0].Button.IsChosen, Is.True);
        }

        [Test]
        public void EmptyTab_SaysSo_DetailsBlank_ButtonsHidden()
        {
            var view = OpenOnBoard();

            _stage.Click(view.Tabs[(int)QuestsTab.Taken]);
            Frame();
            AssertEmpty(view, "No quests taken.");
            _stage.Click(view.Tabs[(int)QuestsTab.Completed]);
            Frame();
            AssertEmpty(view, "No quests completed yet.");

            Sim.TakeQuest("rat_hunt");
            Sim.TakeQuest("tail_collector");
            Sim.TakeQuest("veteran");
            _stage.Click(view.Tabs[(int)QuestsTab.Available]);
            Frame();
            AssertEmpty(view, "No quests to take.");
        }

        /// <summary>A step of the training: no Abandon; no heading over no reward; the locations it opens are one.</summary>
        [Test]
        public void TrainingQuest_NoAbandon_RewardHeadingOnlyOverAReward()
        {
            using var stage = new InventoryStage(content: new ShippedContent().Create());
            stage.Tick();
            Begin("worth_teaching");
            stage.Panel.Windows.Open(WindowId.Quests);
            stage.Refresh();
            var view = stage.Panel.Ui.Canvas.GetComponentsInChildren<QuestsView>().Single();
            Assert.That((view.QuestName.text, view.Abandon.gameObject.activeSelf), Is.EqualTo(("Worth teaching", false)));
            Assert.That((view.RewardHeader.gameObject.activeSelf, Opens()), Is.EqualTo((false, "")));

            Begin("the_rat_king");
            Assert.That((view.RewardHeader.gameObject.activeSelf, Opens()), Is.EqualTo((true, "Opens Village")));

            Begin("without_thinking");
            Assert.That((view.RewardHeader.gameObject.activeSelf, Opens()), Is.EqualTo((true, "")));

            Begin("something_to_hold");
            var hire = ShownRewards(view).Single();
            Assert.That((hire.Name.text, hire.Amount.text, hire.Mark.gameObject.activeSelf), Is.EqualTo(("Free hire", "+1", true)));
            Assert.That(hire.Mark.sprite, Is.SameAs(view.RewardCharacters), "the character places' icon");
            Assert.That(Opens(), Is.EqualTo("Opens Fields"));

            void Begin(string quest)
            {
                var taken = stage.Sim.EntityManager.GetBuffer<ActiveQuest>(stage.Sim.QuestLogEntity);
                taken.Clear();
                taken.Add(new ActiveQuest { QuestId = new ContentId(quest) });
                stage.Refresh();
            }

            string Opens() => string.Concat(view.DetailsScroll.content.GetComponentsInChildren<TMP_Text>().Where(text => text.name == "Opens").Select(text => text.text));
        }

        [Test]
        public void Completed_NoButtons_NeedOnlyLines()
        {
            ReadyVeteran();
            Sim.TurnInQuest("veteran");
            var view = View();
            _stage.Click(view.Tabs[(int)QuestsTab.Completed]);
            Frame();

            Assert.That(ShownNames(view), Is.EqualTo(new[] { "Veteran" }));
            Assert.That(ShownLines(view), Is.EqualTo(new[] { "Reach level 3" }), "what it asked, the need only");
            Assert.That(ShownLines(view).Concat(new[] { view.QuestName.text }), Has.None.Contains("/"));
            Assert.That(new[] { view.Claim, view.Abandon, view.Take }.Select(button => button.gameObject.activeSelf), Has.All.False);
            Assert.That(ShownRewards(view).Select(row => (row.Name.text, row.Amount.text)), Is.EqualTo(new[] { ("Gold", "200") }), "what it gave");
        }

        [Test]
        public void RewardItem_TooltipAndCard_NoPadlock()
        {
            var view = OpenOnBoard();
            Choose(view, Id("rat_hunt"));
            var rewards = ShownRewards(view);
            Assert.That(rewards.Select(row => (row.Name.text, row.Amount.text)), Is.EqualTo(new[] { ("Gold", "30"), (_stage.Panel.Assets.ItemName(Id("rage_potion")), "1") }));
            Assert.That(rewards[0].Mark.gameObject.activeSelf, Is.True, "the gold's icon");
            Assert.That(rewards[0].Slot.Item.IsNone, Is.True, "no item: no tooltip, no card");

            _stage.Hover(rewards[1].Slot);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo(_stage.Panel.Assets.ItemName(Id("rage_potion"))));
            _stage.Click(rewards[1].Slot);
            _stage.Refresh();
            var card = _stage.Parts.Card;
            Assert.That(card.IsOpen, Is.True);
            Assert.That(card.Lock.gameObject.activeSelf, Is.False, "no padlock");
            _stage.Click(rewards[1].Slot);
            Assert.That(card.IsOpen, Is.False, "a second click closes it");
        }

        [Test]
        public void LongNames_CutWithEllipsis_FullNameTip()
        {
            const string LongName = "A quest with a name far too long for any row it is in";
            var catalog = Object.Instantiate(new ShippedContent().LoadCatalog());
            int index = catalog.Assets.FindIndex(asset => asset is QuestAsset && asset.name == "rat_hunt");
            var quest = (QuestAsset)Object.Instantiate(catalog.Assets[index]);
            quest.name = "rat_hunt";
            quest.DisplayName = LongName;
            catalog.Assets[index] = quest;
            _copies.Add(catalog);
            _copies.Add(quest);
            _stage.Dispose();
            _stage = null!;
            _stage = new InventoryStage(hasEnhancement: true, catalog: catalog);
            _stage.Tick();

            var view = OpenOnBoard();
            Choose(view, Id("rat_hunt"));
            var row = ShownRows(view).Single(shown => shown.Quest == Id("rat_hunt"));
            row.Name.ForceMeshUpdate();
            Assert.That(row.Name.text, Is.EqualTo(LongName));
            Assert.That(row.Name.isTextTruncated, Is.True, "cut");
            _stage.Panel.Hover(row.NameTip);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo(LongName), "whole in its tooltip");
            view.QuestName.ForceMeshUpdate();
            Assert.That(view.QuestName.isTextTruncated, Is.True, "cut in the details too");
            Assert.That(view.Repeatable.gameObject.activeSelf, Is.True, "rat_hunt is repeatable");
            var name = view.QuestName.rectTransform;
            Assert.That(name.anchoredPosition.x + name.rect.width, Is.LessThanOrEqualTo(view.DetailsScroll.viewport.rect.width - view.Repeatable.preferredWidth - 8f + 0.01f), "ends before Repeatable");
        }

        [Test]
        public void LeavingHubView_StaysOpen_OpeningStashOrShopKeepsIt_KindIsFree()
        {
            var view = OpenOnBoard();
            var window = (QuestsController)Windows.Open(WindowId.Quests);
            Assert.That(window.Kind, Is.EqualTo(WindowKind.Free));
            Assert.That(window.Character, Is.EqualTo(Entity.Null));

            _stage.OpenStash();
            Assert.That(Windows.IsOpen(WindowId.Quests), Is.True, "beside the stash");
            _stage.OpenShop();
            Assert.That((Windows.IsOpen(WindowId.Quests), Windows.IsOpen(WindowId.Stash), Windows.IsOpen(WindowId.Shop)), Is.EqualTo((true, false, true)), "beside the shop; the shop closed the stash");

            var group = Sim.CreateGroup(Sim.Hire("Mira", "warrior"));
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            Tick();
            Frame();
            Assert.That(_stage.Panel.Watched.IsHub, Is.False, "precondition: a location watched");
            Assert.That(Windows.IsOpen(WindowId.Shop), Is.False, "the shop closes off the hub view");
            Assert.That(Windows.IsOpen(WindowId.Quests), Is.True, "the quests window stays");
            Assert.That(view.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void Reopen_ListsAtTop_FirstRowsChosen_LineEmpty()
        {
            var view = OpenOnBoard();
            var rows = ShownRows(view);
            _stage.Click(rows[1].Button);
            _stage.Click(view.Take);
            Sent.Clear();
            Tick();
            Assert.That(view.Message.text, Is.Not.Empty, "precondition: a line said");
            view.ListScroll.content.anchoredPosition = new Vector2(0f, view.Pitch);
            view.DetailsScroll.content.anchoredPosition = new Vector2(0f, view.LineHeight);
            Windows.TryCloseFocused();

            var again = OpenOnBoard();

            Assert.That(again, Is.SameAs(view), "the pooled view");
            Assert.That(ChosenQuest(again), Is.EqualTo(ShownRows(again)[0].Quest), "the first row");
            Assert.That(again.Message.text, Is.Empty);
            Assert.That(again.ListScroll.content.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(again.DetailsScroll.content.anchoredPosition, Is.EqualTo(Vector2.zero));
            _stage.Click(again.Tabs[(int)QuestsTab.Taken]);
            _stage.Click(again.Tabs[(int)QuestsTab.Available]);
            Frame();
            Assert.That(ChosenQuest(again), Is.EqualTo(ShownRows(again)[0].Quest), "no tab keeps a choice of the last opening");
        }

        /// <summary>
        /// Milestone review (M5): with a quest taken, a steady frame of the open window (its read, the controller and the view)
        /// allocates nothing, over frames and ticks.
        /// </summary>
        [Test]
        public void Unchanged_NoAllocation()
        {
            Sim.TakeQuest("rat_hunt");
            var view = OpenByButton();
            Assert.That(ChosenQuest(view), Is.EqualTo(Id("rat_hunt")), "precondition: the taken quest shown");
            Tick();
            Tick();
            var window = Windows.Open(WindowId.Quests);
            var reader = _stage.Panel.Quests;
            float now = 1000f;
            window.Refresh(now += 0.05f);
            window.Refresh(now += 0.05f);

            for (int tick = 0; tick < 3; tick++)
            {
                Sim.Tick();
                Assert.That(() =>
                {
                    for (int i = 0; i < 10; i++)
                    {
                        reader.Read();
                        window.Refresh(now += 0.05f);
                    }
                }, Is.Not.AllocatingGCMemory(), $"steady after tick {tick}");
            }
        }

        /// <summary>A stage of its own whose test quests ask for these levels.</summary>
        private void RestageWithLevel(string quest, int level, string? other = null, int otherLevel = 0)
        {
            var content = new TestContent().Create();
            content.Quests.Find(candidate => candidate.Key == quest).RequiredLevel = level;
            if (other != null)
            {
                content.Quests.Find(candidate => candidate.Key == other).RequiredLevel = otherLevel;
            }

            _stage.Dispose();
            // A stage that fails to be made leaves nothing for the tear down to dispose again.
            _stage = null!;
            _stage = new InventoryStage(hasEnhancement: true, content: content);
            _stage.Tick();
        }

        private QuestsView OpenOnBoard()
        {
            Frame();
            new BuildingWindows(Windows, _stage.Panel.Assets).Open(BuildingKind.QuestBoard);
            Frame();
            return View();
        }

        private QuestsView OpenByButton()
        {
            Frame();
            if (!Windows.IsOpen(WindowId.Quests))
            {
                _stage.Click(_stage.Panel.View.QuestsButton);
            }

            Frame();
            return View();
        }

        /// <summary>Veteran taken by a hero of level 3: ready to claim, the window open on Taken.</summary>
        private QuestsView ReadyVeteran()
        {
            Sim.SetLevel(_stage.Hero, 3);
            Sim.TakeQuest("veteran");
            Sim.Tick();
            var view = OpenByButton();
            Assert.That(view.Claim.interactable, Is.True, "precondition: ready");
            return view;
        }

        /// <summary>Rat hunt taken with its three rats killed.</summary>
        private void ReadyRatHunt()
        {
            Sim.TakeQuest("rat_hunt");
            SetProgress("rat_hunt", new int4(3, 0, 0, 0));
            Sim.Tick();
            Frame();
        }

        private void SetProgress(string questKey, int4 progress)
        {
            var log = Sim.EntityManager.GetBuffer<ActiveQuest>(Sim.QuestLogEntity);
            for (int i = 0; i < log.Length; i++)
            {
                if (log[i].QuestId == Id(questKey))
                {
                    log[i] = new ActiveQuest { QuestId = log[i].QuestId, Progress = progress };
                }
            }
        }

        private void SetMaxActive(int max)
        {
            var config = Sim.GetSingleton<SimConfig>();
            config.MaxActiveQuests = max;
            Sim.SetSingleton(config);
            Frame();
        }

        /// <summary>What was sent, queued for the next tick as the real sender does.</summary>
        private void Deliver()
        {
            foreach (var quest in Sent.Takes)
            {
                Sim.Queue(new TakeQuestRequest { QuestId = quest });
            }

            foreach (var quest in Sent.Abandons)
            {
                Sim.Queue(new AbandonQuestRequest { QuestId = quest });
            }

            foreach (var quest in Sent.TurnIns)
            {
                Sim.Queue(new TurnInQuestRequest { QuestId = quest });
            }

            Sent.Clear();
        }

        /// <summary>A frame as the game's: the tick clock and the rejections first, then the UI's.</summary>
        private void Frame()
        {
            _stage.Panel.Clock.Observe(0f);
            _stage.Rejections.Sync();
            _stage.Refresh();
        }

        private void Tick()
        {
            Sim.Tick();
            Frame();
        }

        private void WaitOutMessage(QuestsView view)
        {
            for (int i = 0; i <= Config.RejectionSeconds + 1f; i++)
            {
                Frame();
            }

            Assert.That(view.Message.text, Is.Empty, "the line went");
        }

        private void Choose(QuestsView view, ContentId quest)
        {
            _stage.Click(ShownRows(view).Single(row => row.Quest == quest).Button);
            Frame();
        }

        private void AssertEmpty(QuestsView view, string text)
        {
            Assert.That(ShownRows(view), Is.Empty, text);
            Assert.That(view.Empty.gameObject.activeSelf, Is.True, text);
            Assert.That(view.Empty.text, Is.EqualTo(text));
            Assert.That(view.DetailsScroll.gameObject.activeSelf, Is.False, $"{text}: the details blank");
            Assert.That(new[] { view.Claim, view.Abandon, view.Take }.Select(button => button.gameObject.activeSelf), Has.All.False, $"{text}: no buttons");
        }

        private QuestsView View()
        {
            return _stage.Panel.Ui.Canvas.GetComponentsInChildren<QuestsView>().Single();
        }

        private ContentId ChosenQuest(QuestsView view)
        {
            return view.Chosen;
        }

        private QuestRowView[] ShownRows(QuestsView view)
        {
            return view.Rows.Where(row => row.gameObject.activeSelf).ToArray();
        }

        private string[] ShownNames(QuestsView view)
        {
            return ShownRows(view).Select(row => row.Name.text).ToArray();
        }

        private string[] ShownLines(QuestsView view)
        {
            return view.Lines.Where(line => line.gameObject.activeSelf).Select(line => line.Text.text).ToArray();
        }

        private RewardRowView[] ShownRewards(QuestsView view)
        {
            return view.Rewards.Where(row => row.gameObject.activeSelf).ToArray();
        }

        private string KeyOf(ContentId quest)
        {
            return new[] { "rat_hunt", "king_slayer", "tail_collector", "veteran" }.Single(key => Id(key) == quest);
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
