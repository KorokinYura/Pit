using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Tavern;
using Pit.UI.Village;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Tavern
{
    /// <summary>
    /// What the player does on the shipped tavern window's Looks tab (decision 53) and what it sends. A frame here syncs the
    /// rejections before the windows, as the presentation loop does; what Apply sends is delivered to the simulation by hand.
    /// </summary>
    public sealed class TavernLooksTests
    {
        // The canvas units a portrait draws a world unit with.
        private const float UnitsPerWorldUnit = 128f;

        private readonly List<Object> _copies = new List<Object>();
        private GroupPanelStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        private RecordingCharacterSender Sent => _stage.CharacterOrders;

        private UiConfig Config => _stage.Ui.Config;

        private WindowStack Windows => _stage.Windows;

        private Pit.UI.Common.ConfirmDialog Confirm => _stage.Parts.Confirm;

        [SetUp]
        public void SetUp()
        {
            var (catalog, content) = new TavernContent().Create(_copies);
            _stage = null!;
            try
            {
                _stage = new GroupPanelStage(hasWindows: true, catalog: catalog, content: content);
                Frame();
            }
            catch
            {
                // NUnit runs no TearDown after a SetUp that threw.
                _stage?.Dispose();
                _copies.ForEach(Object.DestroyImmediate);
                _copies.Clear();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _copies.ForEach(Object.DestroyImmediate);
            _copies.Clear();
        }

        /// <summary>The Looks tab's line under a still pointer: the tooltip says the new words, and nothing once they are cleared.</summary>
        [Test]
        public void LooksMessage_ChangedUnderStillPointer_TooltipFollows()
        {
            string longLine = new string('W', 100);
            var view = OpenLooks();
            view.DrawLooksMessage(longLine + "1", false);
            _stage.Hover(view.LooksMessageTip);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(longLine + "1"), "precondition: cut, whole in its tooltip");

            view.DrawLooksMessage(longLine + "2", false);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(longLine + "2"));

            view.DrawLooksMessage("", false);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False);
        }

        /// <summary>Review Focus 4: the list moves under a still pointer, and the tooltip names who the row shows now.</summary>
        [Test]
        public void HubRow_AnotherCharacterUnderStillPointer_TooltipFollows()
        {
            string longName = new string('W', 30);
            for (int i = 0; i <= Config.TavernRows; i++)
            {
                Sim.Hire(longName + i, "warrior");
            }

            var view = OpenLooks();
            var row = Shown(view)[0];
            _stage.Hover(row.NameTip);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(longName + "0"), "precondition: cut, whole in its tooltip");

            view.HubScroll.content.anchoredPosition = new Vector2(0f, view.HubPitch);
            Frame();

            Assert.That(row.Name.text, Is.EqualTo(longName + "1"), "precondition: the row shows the next one");
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(longName + "1"));

            row.Forget();
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, "an emptied row says nothing");
        }

        [Test]
        public void List_LivingHubCharacters_PoolAndHubGroups_RosterOrder_DeadAfterLoadLeftOut()
        {
            var ada = Sim.Hire("Ada", "warrior");
            Sim.Hire("Bo", "warrior");
            var cy = Sim.Hire("Cy", "warrior");
            var di = Sim.Hire("Di", "warrior");
            var ed = Sim.Hire("Ed", "warrior");
            Sim.CreateGroup(cy, di);
            Sim.SendGroup(Sim.CreateGroup(ed), "arena");
            // As a loaded group brings its dead back to the hub.
            Sim.EntityManager.SetComponentEnabled<Fallen>(di, true);

            var view = OpenLooks();

            Assert.That(view.LooksPage.activeSelf, Is.True);
            Assert.That(view.HirePage.activeSelf, Is.False);
            Assert.That(Shown(view).Select(row => row.Name.text), Is.EqualTo(new[] { "Cy", "Ada", "Bo" }), "the hub's groups' living members, then the pool");
            Assert.That(Shown(view).Select(row => row.Class.text), Has.All.EqualTo("Level 1, Warrior"), "as the groups window writes it");
            Assert.That(Looks().Chosen, Is.EqualTo(cy), "the first row chosen");
            Assert.That(Shown(view)[0].Button.IsChosen, Is.True);
            Assert.That(Shown(view)[0].Name.color, Is.EqualTo(Config.TitleColor));
            Assert.That(Shown(view)[1].Name.color, Is.EqualTo(Config.TextColor));
            Assert.That(view.HubEmpty.gameObject.activeSelf, Is.False);
            Assert.That(view.Plate.text, Is.EqualTo("Cy"));

            _stage.Click(Row(view, ada).Button);
            Frame();
            Assert.That(Looks().Chosen, Is.EqualTo(ada));
            Assert.That(view.Plate.text, Is.EqualTo("Ada"));
            Assert.That(Row(view, ada).Button.IsChosen, Is.True);
            Assert.That(Shown(view)[0].Button.IsChosen, Is.False);
        }

        [Test]
        public void Choose_LoadsLook_ApplyOffUntilChanged_ResetPutsBack()
        {
            var (first, second) = TwoLooks();
            Sim.Hire("Ada", "warrior", first);
            var bo = Sim.Hire("Bo", "warrior", second);
            var view = OpenLooks();
            Assert.That(Looks().Look, Is.EqualTo(first), "precondition: Ada chosen, her look loaded");
            Assert.That(view.Apply.interactable, Is.False);
            Assert.That(view.Reset.interactable, Is.False);

            _stage.Click(Row(view, bo).Button);
            Frame();
            Assert.That(Looks().Look, Is.EqualTo(second), "Bo's look loaded");
            Assert.That(view.LookRows.HairBox.text, Is.EqualTo(_stage.Assets.HairstyleName(second.Hair)));
            Assert.That(view.Apply.interactable, Is.False, "nothing changed");

            _stage.Click(view.LookRows.HairRight);
            Frame();
            Assert.That(Looks().Look, Is.Not.EqualTo(second));
            Assert.That(view.Apply.interactable, Is.True);
            Assert.That(view.Reset.interactable, Is.True);

            _stage.Click(view.Reset);
            Frame();
            Assert.That(Looks().Look, Is.EqualTo(second), "put back");
            Assert.That(view.Apply.interactable, Is.False);
            Assert.That(view.Reset.interactable, Is.False);
            Assert.That(Sent.Looks, Is.Empty);
        }

        [Test]
        public void Apply_SendsOnce_HeldOneTick_SaysLookChanged()
        {
            var ada = Sim.Hire("Ada", "warrior");
            var view = OpenLooks();
            _stage.Click(view.LookRows.HairRight);
            Frame();
            var look = Looks().Look;

            _stage.Click(view.Apply);
            Assert.That(Sent.Looks, Is.EqualTo(new[] { (ada, look) }));
            Assert.That(view.Apply.interactable, Is.False, "held");
            _stage.Click(view.Apply);
            Frame();
            Assert.That(view.Apply.interactable, Is.False, "held until a tick has run");
            Assert.That(Sent.Looks, Has.Count.EqualTo(1));

            Deliver();
            Tick();
            Assert.That(Sim.EntityManager.GetComponentData<Appearance>(ada), Is.EqualTo(look), "precondition: changed");
            Assert.That(view.LooksMessage.text, Is.EqualTo("Look changed: Ada."));
            Assert.That(view.LooksMessage.color, Is.EqualTo(Config.SuccessColor));
            Assert.That(Looks().Look, Is.EqualTo(look), "the editor shows the look applied");
            Assert.That(view.Apply.interactable, Is.False, "the character's look is the editor's");
            Assert.That(Sent.Looks, Is.Empty, "sent once");
        }

        /// <summary>Review Focus 1: a refused look change says why and keeps the change in the editor; nothing is said for the Hire tab.</summary>
        [Test]
        public void Apply_Refused_SaysWhy_KeepsChange()
        {
            Sim.Hire("Ada", "warrior");
            var view = OpenLooks();
            _stage.Click(view.LookRows.HairRight);
            Frame();
            var look = Looks().Look;

            _stage.Click(view.Apply);
            Sent.Looks.Clear();
            _stage.Rejections.Say(RosterRefusals.LookTwice);
            Tick();

            Assert.That(view.LooksMessage.text, Is.EqualTo(RosterRefusals.LookTwice));
            Assert.That(view.LooksMessage.color, Is.EqualTo(Config.WarningColor));
            Assert.That(Looks().Look, Is.EqualTo(look), "the change kept");
            Assert.That(view.Apply.interactable, Is.True);
            Assert.That(view.Message.text, Is.Empty, "Hire's line says nothing");
        }

        /// <summary>A look change's refusals are Looks' own; the hire's gold words are not.</summary>
        [Test]
        public void OwnReasons_LookWords_OthersNot()
        {
            Sim.Hire("Ada", "warrior");
            var view = OpenLooks();
            foreach (string word in new[] { RosterRefusals.UnknownLook, RosterRefusals.LookTwice, RosterRefusals.NotACharacter, RosterRefusals.BodyFixed })
            {
                // One step from the character's look each time: the kept changes would wrap the hairstyles back to it.
                _stage.Click(view.Reset);
                _stage.Click(view.LookRows.HairRight);
                Frame();
                _stage.Click(view.Apply);
                Sent.Looks.Clear();
                _stage.Rejections.Say(word);
                Tick();
                Assert.That(view.LooksMessage.text, Is.EqualTo(word), word);
                for (int i = 0; i <= Config.RejectionSeconds + 1f; i++)
                {
                    Frame();
                }

                Assert.That(view.LooksMessage.text, Is.Empty, "the line went");
            }

            _stage.Click(view.Apply);
            Sent.Looks.Clear();
            _stage.Rejections.Say(RosterRefusals.NoGold);
            Tick();
            Assert.That(_stage.Rejections.Reasons, Has.Member(RosterRefusals.NoGold), "precondition: another order's reason this tick");
            Assert.That(view.LooksMessage.text, Is.Empty, "not a look change's");
        }

        /// <summary>The question names who goes, its level and its class in lower case; Yes sends the one asked about once, and the line says it is gone.</summary>
        [Test]
        public void Dismiss_Asked_Yes_SendsOnce_SaysDismissed()
        {
            var ada = Sim.Hire("Ada", "warrior");
            var bo = Sim.Hire("Bo", "warrior");
            Sim.SetLevel(bo, 12);
            var view = OpenLooks();
            _stage.Click(Row(view, bo).Button);
            Frame();

            _stage.Click(view.Dismiss);
            Assert.That(Confirm.IsOpen, Is.True);
            Assert.That(Confirm.Title.text, Is.EqualTo("Dismiss"));
            Assert.That(Confirm.Question.text, Is.EqualTo("Dismiss Bo, level 12 warrior?\nThis can't be undone. Its items go to the stash."));
            Assert.That(Sent.Dismissed, Is.Empty);

            _stage.Click(Confirm.YesButton);
            Assert.That(Sent.Dismissed, Is.EqualTo(new[] { bo }));
            Frame();
            Assert.That(view.Dismiss.interactable, Is.False, "held until a tick has run");

            Deliver();
            Tick();
            Assert.That(Sim.EntityManager.Exists(bo), Is.False, "precondition: gone");
            Assert.That((view.LooksMessage.text, view.LooksMessage.color), Is.EqualTo(("Dismissed: Bo.", Config.SuccessColor)));
            Assert.That(Shown(view).Select(row => row.Name.text), Is.EqualTo(new[] { "Ada" }));
            Assert.That((Looks().Chosen, view.Plate.text), Is.EqualTo((ada, "Ada")), "the first row chosen");
            _stage.Hover(view.Dismiss);
            Assert.That((view.Dismiss.interactable, _stage.Tooltip.Name.text), Is.EqualTo((false, RosterRefusals.DismissLast)));
        }

        [Test]
        public void Dismiss_Asked_No_NothingSent()
        {
            Sim.Hire("Ada", "warrior");
            Sim.Hire("Bo", "warrior");
            var view = OpenLooks();

            _stage.Click(view.Dismiss);
            _stage.Click(Confirm.NoButton);
            Frame();

            Assert.That((Confirm.IsOpen, view.Dismiss.interactable), Is.EqualTo((false, true)));
            Assert.That(Sent.Dismissed, Is.Empty);
        }

        /// <summary>The choice moved on and the group went out while the question was open: Yes means the one asked about, and says why it can't go, sending nothing.</summary>
        [Test]
        public void Dismiss_LeftWhileAsked_TheOneAskedAbout_RefusedWithTheReason()
        {
            var ada = Sim.Hire("Ada", "warrior");
            var bo = Sim.Hire("Bo", "warrior");
            var view = OpenLooks();
            Assert.That(Looks().Chosen, Is.EqualTo(ada), "precondition");
            _stage.Click(view.Dismiss);

            Sim.SendGroup(Sim.CreateGroup(ada), "arena");
            Frame();
            Assert.That((Looks().Chosen, Confirm.IsOpen), Is.EqualTo((bo, true)), "precondition: another one chosen under the question");
            _stage.Click(Confirm.YesButton);
            Frame();

            Assert.That(Sent.Dismissed, Is.Empty);
            Assert.That((Sim.EntityManager.Exists(ada), Sim.EntityManager.Exists(bo)), Is.EqualTo((true, true)));
            Assert.That((view.LooksMessage.text, view.LooksMessage.color), Is.EqualTo((RosterRefusals.DismissAway, Config.WarningColor)));
        }

        /// <summary>Off with the simulation's words while the chosen one can't go, and on again once it can.</summary>
        [Test]
        public void Dismiss_ItemsDontFit_OffWithTheReason_FollowsTheStash()
        {
            Sim.Hire("Ada", "warrior");
            Sim.Hire("Bo", "warrior");
            var view = OpenLooks();
            Assert.That(view.Dismiss.interactable, Is.True);
            int capacity = Sim.GetSingleton<SharedStash>().Capacity;
            for (int i = 0; i < capacity; i++)
            {
                Sim.Put(Sim.InventoryOf(Sim.Stash), i, "iron_sword", 1);
            }

            Sim.Put(Sim.InventoryOf(Looks().Chosen), 0, "iron_sword", 1);
            Tick();
            _stage.Hover(view.Dismiss);
            Assert.That((view.Dismiss.interactable, _stage.Tooltip.Name.text), Is.EqualTo((false, RosterRefusals.DismissNoRoom)));
            _stage.Click(view.Dismiss);
            Assert.That(Confirm.IsOpen, Is.False);

            for (int i = 0; i < 20; i++)
            {
                Sim.CreateItemContainers().Set(Sim.InventoryOf(Sim.Stash), i, default);
            }

            Tick();
            Assert.That(view.Dismiss.interactable, Is.True);
        }

        [Test]
        public void Dismiss_EmptyHub_Off()
        {
            Assert.That(OpenLooks().Dismiss.interactable, Is.False);
        }

        /// <summary>Every word of a dismissal's refusal is this tab's own; a hire's and a look change's are not a dismissal's.</summary>
        [Test]
        public void OwnReasons_DismissWords()
        {
            Sim.Hire("Ada", "warrior");
            Sim.Hire("Bo", "warrior");
            var view = OpenLooks();
            foreach (var check in System.Enum.GetValues(typeof(DismissCheck)).Cast<DismissCheck>().Where(check => check != DismissCheck.Allowed))
            {
                string word = new DismissRule().ReasonOf(check).ToString();
                Assert.That(word, Is.Not.Empty, $"{check}");
                _stage.Click(view.Dismiss);
                _stage.Click(Confirm.YesButton);
                Sent.Dismissed.Clear();
                _stage.Rejections.Say(word);
                Tick();
                Assert.That(view.LooksMessage.text, Is.EqualTo(word));
            }

            for (int i = 0; i <= Config.RejectionSeconds + 1f; i++)
            {
                Frame();
            }

            Assert.That(view.LooksMessage.text, Is.Empty, "the line went");
            foreach (string word in new[] { RosterRefusals.NoGold, RosterRefusals.LookTwice })
            {
                _stage.Click(view.Dismiss);
                _stage.Click(Confirm.YesButton);
                Assert.That(Sent.Dismissed, Has.Count.EqualTo(1), "precondition: one is being decided");
                Sent.Dismissed.Clear();
                _stage.Rejections.Say(word);
                Tick();
                Assert.That(_stage.Rejections.Reasons, Has.Member(word), "precondition: another order's reason this tick");
                Assert.That(view.LooksMessage.text, Is.Empty, word);
            }
        }

        /// <summary>Review Focus 2.</summary>
        [Test]
        public void Apply_TwoFramesBeforeTick_SendsOnce()
        {
            Sim.Hire("Ada", "warrior");
            var view = OpenLooks();
            _stage.Click(view.LookRows.HairRight);
            Frame();

            _stage.Click(view.Apply);
            Frame();
            _stage.Click(view.Apply);
            Frame();

            Assert.That(Sent.Looks, Has.Count.EqualTo(1));
        }

        /// <summary>The ruling of LooksPage.Load: a look changed elsewhere is followed while the editor holds no change; a change in progress is kept.</summary>
        [Test]
        public void LookChangedElsewhere_FollowedWithoutChange_ChangeInProgressKept()
        {
            var (first, second) = TwoLooks();
            var ada = Sim.Hire("Ada", "warrior", first);
            var view = OpenLooks();

            Sim.Queue(new SetAppearanceRequest { Character = ada, Value = second });
            Tick();
            Assert.That(Looks().Look, Is.EqualTo(second), "followed");
            Assert.That(view.LookRows.HairBox.text, Is.EqualTo(_stage.Assets.HairstyleName(second.Hair)));

            _stage.Click(view.LookRows.HairRight);
            Frame();
            var changed = Looks().Look;
            Assert.That(changed, Is.Not.EqualTo(second), "precondition: a change in progress");
            var elsewhere = Other(changed);
            Sim.Queue(new SetAppearanceRequest { Character = ada, Value = elsewhere });
            Tick();
            Assert.That(Sim.EntityManager.GetComponentData<Appearance>(ada), Is.EqualTo(elsewhere), "precondition: changed elsewhere");
            Assert.That(Looks().Look, Is.EqualTo(changed), "the change kept");
            Assert.That(view.Apply.interactable, Is.True);
        }

        [Test]
        public void ChooseAnotherOrTab_DropsUnappliedChange()
        {
            var (first, second) = TwoLooks();
            var ada = Sim.Hire("Ada", "warrior", first);
            var bo = Sim.Hire("Bo", "warrior", second);
            var view = OpenLooks();

            _stage.Click(view.LookRows.HairRight);
            _stage.Click(Row(view, bo).Button);
            Frame();
            _stage.Click(Row(view, ada).Button);
            Frame();
            Assert.That(Looks().Look, Is.EqualTo(first), "another character chosen: dropped");

            _stage.Click(view.LookRows.HairRight);
            Frame();
            _stage.Click(view.Tabs[(int)TavernTab.Hire]);
            Frame();
            _stage.Click(view.Tabs[(int)TavernTab.Looks]);
            Frame();
            Assert.That(Looks().Chosen, Is.EqualTo(ada), "the chosen one kept");
            Assert.That(Looks().Look, Is.EqualTo(first), "another tab: dropped");

            _stage.Click(view.LookRows.HairRight);
            Frame();
            new BuildingWindows(Windows, _stage.Assets).Open(BuildingKind.Tavern);
            Frame();
            Assert.That(view.Tab, Is.EqualTo(TavernTab.Hire), "precondition: the tavern shows Hire");
            _stage.Click(view.Tabs[(int)TavernTab.Looks]);
            Frame();
            Assert.That(Looks().Look, Is.EqualTo(first), "the tavern clicked: dropped");
            Assert.That(Sent.Looks, Is.Empty, "silently");
            Assert.That(view.LooksMessage.text, Is.Empty);
        }

        /// <summary>Hire's rolled look and Looks' character look never leak into each other.</summary>
        [Test]
        public void HireAndLooks_OwnLooks()
        {
            var (first, _) = TwoLooks();
            Sim.Hire("Ada", "warrior", first);
            var view = Open();
            var window = Controller();
            string name = view.Name.Text;
            var rolled = window.Look;

            _stage.Click(view.Tabs[(int)TavernTab.Looks]);
            Frame();
            _stage.Click(view.LookRows.HairRight);
            Frame();
            Assert.That(Looks().Look.Hair, Is.Not.EqualTo(first.Hair), "precondition: Looks changed");
            Assert.That(window.Look, Is.EqualTo(rolled), "Hire's look untouched");

            _stage.Click(view.Tabs[(int)TavernTab.Hire]);
            Frame();
            Assert.That(window.Look, Is.EqualTo(rolled));
            Assert.That(view.Name.Text, Is.EqualTo(name));
            Assert.That(view.LookRows.HairBox.text, Is.EqualTo(_stage.Assets.HairstyleName(rolled.Hair)), "the editor shows Hire's look");
            Assert.That(view.Plate.text, Is.EqualTo(name));
            Assert.That(view.LookRows.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void ChosenLeavesHub_FirstRowChosen_EmptyListSaysSo_EditorBlank()
        {
            var (first, _) = TwoLooks();
            var ada = Sim.Hire("Ada", "warrior", first);
            var bo = Sim.Hire("Bo", "warrior");
            var view = OpenLooks();
            _stage.Click(Row(view, bo).Button);
            Frame();
            _stage.Click(view.LookRows.HairRight);
            Frame();

            Sim.SendGroup(Sim.CreateGroup(bo), "arena");
            Frame();
            Assert.That(Shown(view).Select(row => row.Name.text), Is.EqualTo(new[] { "Ada" }));
            Assert.That(Looks().Chosen, Is.EqualTo(ada), "the first row chosen");
            Assert.That(Looks().Look, Is.EqualTo(first), "its look loaded");
            Assert.That(view.Plate.text, Is.EqualTo("Ada"));

            Sim.SendGroup(Sim.CreateGroup(ada), "arena");
            Frame();
            Assert.That(_stage.Watched.IsHub, Is.True, "precondition: the hub watched");
            Assert.That(Shown(view), Is.Empty);
            Assert.That(Looks().Chosen, Is.EqualTo(Entity.Null));
            Assert.That(view.HubEmpty.gameObject.activeSelf, Is.True);
            Assert.That(view.HubEmpty.text, Is.EqualTo("No one is in the village."));
            Assert.That(view.LookRows.gameObject.activeSelf, Is.False, "the editor's rows hidden");
            Assert.That(view.Portrait.gameObject.activeSelf, Is.False, "no drawing");
            Assert.That(view.Plate.transform.parent.gameObject.activeSelf, Is.False, "no plate");
            Assert.That(view.Reset.interactable, Is.False);
            Assert.That(view.Apply.interactable, Is.False);
            _stage.Click(view.Apply);
            Assert.That(Sent.Looks, Is.Empty);

            _stage.Click(view.Tabs[(int)TavernTab.Hire]);
            Frame();
            Assert.That(view.LookRows.gameObject.activeSelf, Is.True, "Hire's editor");
            Assert.That(view.Portrait.gameObject.activeSelf, Is.True);
            Assert.That(view.Plate.transform.parent.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void EmptyHub_OnOpening_SaysSo()
        {
            var view = OpenLooks();

            Assert.That(view.HubEmpty.gameObject.activeSelf, Is.True);
            Assert.That(view.LookRows.gameObject.activeSelf, Is.False);
            Assert.That(view.Apply.interactable, Is.False);
        }

        /// <summary>
        /// Decision 55: the second tab says "Appearance" ("Looks" did not fit, Yura 2026-12-18); it has no body row (the body is
        /// fixed at the hire) and no name row: the rows under them sit two rows higher, at the manifest's rowsLooks, with no
        /// gap; Hire shows the body row again at Hire's rows.
        /// </summary>
        [Test]
        public void AppearanceTab_NoBodyRow_RowsShifted_LabelAppearance()
        {
            Sim.Hire("Ada", "warrior");
            var view = Open();
            Assert.That(view.TabLabels[(int)TavernTab.Looks].text, Is.EqualTo("Appearance"));
            var rows = (RectTransform)view.LookRows.transform;
            Assert.That(rows.anchoredPosition, Is.EqualTo(Vector2.zero), "Hire's rows");
            Assert.That(BodyRow(view).Select(part => part.activeSelf), Has.All.True, "Hire's body row");

            _stage.Click(view.Tabs[(int)TavernTab.Looks]);
            Frame();
            Assert.That(BodyRow(view).Select(part => part.activeSelf), Has.All.False, "no body row");
            Assert.That(rows.anchoredPosition, Is.EqualTo(new Vector2(0f, view.LooksEditorShift)));
            Assert.That(view.LooksEditorShift, Is.EqualTo(48f), "the manifest's rowsHire.hair - rowsLooks.hair: the name and body rows");
            var hairLabel = (RectTransform)view.LookRows.Labels[LookRowsView.HairRow].transform;
            var bodyLabel = (RectTransform)view.LookRows.Labels[LookRowsView.BodyRow].transform;
            var nameLabel = (RectTransform)view.NameLabel.transform;
            Assert.That(hairLabel.anchoredPosition.y + view.LooksEditorShift, Is.EqualTo(nameLabel.anchoredPosition.y), "the hair row where Hire's first row is: no gap");
            Assert.That(bodyLabel.anchoredPosition.y - hairLabel.anchoredPosition.y, Is.EqualTo(view.LooksEditorShift / 2f), "precondition: one row apart");

            _stage.Click(view.Tabs[(int)TavernTab.Hire]);
            Frame();
            Assert.That(rows.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(BodyRow(view).Select(part => part.activeSelf), Has.All.True, "Hire's body row back");
        }

        /// <summary>
        /// Random look on Appearance rolls the hairstyle, the beard (by the body) and the skin tone, never the body; a female
        /// character's beard row stays off.
        /// </summary>
        [TestCase(BodyType.Male)]
        [TestCase(BodyType.Female)]
        public void AppearanceTab_RandomLook_KeepsBody(BodyType body)
        {
            Sim.Hire("Ada", "warrior", LookOf(body));
            var view = OpenLooks();
            var looks = new HashSet<Appearance>();

            for (int i = 0; i < 100; i++)
            {
                _stage.Click(view.LookRows.RandomLook);
                Frame();
                var look = Looks().Look;
                Assert.That(look.Body, Is.EqualTo(body), $"roll {i}");
                Assert.That(Sim.GetSingleton<ContentDatabase>().Blob.Value.Appearance.IsValid(look), Is.True, $"roll {i}");
                looks.Add(look);
                Assert.That(view.LookRows.BeardRight.interactable, Is.EqualTo(body == BodyType.Male), $"roll {i}: the beard row by the body");
            }

            Assert.That(looks.Count, Is.GreaterThan(1), "it rolls the rest");
            _stage.Click(view.Apply);
            Assert.That(Sent.Looks.Select(sent => sent.Look.Body), Has.All.EqualTo(body), "nothing sent with another body");
        }

        /// <summary>Decision 59: a female character's Appearance tab steps only the women's hairstyles, every one of them.</summary>
        [Test]
        public void AppearanceTab_FemaleCharacter_OnlyWomensHairstyles()
        {
            Sim.Hire("Ada", "warrior", LookOf(BodyType.Female));
            var view = OpenLooks();
            var women = Hairstyles(BodyType.Female);
            var seen = new List<ContentId>();

            for (int i = 0; i < women.Count * 2; i++)
            {
                _stage.Click(view.LookRows.HairRight);
                Frame();
                seen.Add(Looks().Look.Hair);
                Assert.That(view.LookRows.HairBox.text, Is.EqualTo(_stage.Assets.HairstyleName(Looks().Look.Hair)));
            }

            for (int i = 0; i < women.Count; i++)
            {
                _stage.Click(view.LookRows.HairLeft);
                Frame();
                seen.Add(Looks().Look.Hair);
            }

            Assert.That(seen.Distinct(), Is.SubsetOf(women), "only the women's");
            Assert.That(seen.Distinct().Count(), Is.EqualTo(women.Count), "every one of them");
            _stage.Click(view.Apply);
            Assert.That(Sent.Looks.Select(sent => Sim.GetSingleton<ContentDatabase>().Blob.Value.Appearance.IsValid(sent.Look)), Has.All.True);
        }

        /// <summary>Review Focus 1 (M5b2): Random look on Hire and on Appearance always gives a hairstyle of the look's body.</summary>
        [Test]
        public void RandomLook_BothTabs_HairOfTheBody()
        {
            Sim.Hire("Ada", "warrior", LookOf(BodyType.Female));
            var view = Open();
            var bodies = new HashSet<BodyType>();
            for (int i = 0; i < 100; i++)
            {
                _stage.Click(view.LookRows.RandomLook);
                Frame();
                var look = Controller().Look;
                bodies.Add(look.Body);
                Assert.That(Hairstyles(look.Body), Has.Member(look.Hair), $"Hire, roll {i}: {look}");
            }

            Assert.That(bodies, Is.EquivalentTo(new[] { BodyType.Male, BodyType.Female }), "precondition: Hire rolls both bodies");
            _stage.Click(view.Tabs[(int)TavernTab.Looks]);
            Frame();
            for (int i = 0; i < 100; i++)
            {
                _stage.Click(view.LookRows.RandomLook);
                Frame();
                var look = Looks().Look;
                Assert.That(look.Body, Is.EqualTo(BodyType.Female));
                Assert.That(Hairstyles(BodyType.Female), Has.Member(look.Hair), $"Appearance, roll {i}: {look}");
            }
        }

        /// <summary>Nothing on Appearance changes the body, not even the hidden body buttons' clicks.</summary>
        [Test]
        public void BodyClick_OnAppearance_ChangesNothing()
        {
            Sim.Hire("Ada", "warrior", LookOf(BodyType.Male));
            var view = OpenLooks();

            view.LookRows.Bodies[(int)BodyType.Female].onClick.Invoke();
            Frame();

            Assert.That(Looks().Look, Is.EqualTo(LookOf(BodyType.Male)));
            Assert.That(view.Apply.interactable, Is.False, "no change to apply");
            _stage.Click(view.Apply);
            Assert.That(Sent.Looks, Is.Empty);
        }

        [Test]
        public void Drawing_OwnEquipment_NoHelmetSlot()
        {
            var ada = Sim.Hire("Ada", "warrior");
            int offHand = default(EquipmentLayout).SlotOf(EquipmentSlotKind.OffHand);
            Sim.Equip(ada, "wooden_shield", offHand);
            Sim.Tick();
            var view = OpenLooks();
            var portrait = view.Portrait;
            var head = Row(view, ada).Head;

            Assert.That(portrait.Layers[(int)UnitLayer.MainHand].enabled, Is.True, "its sword");
            Assert.That(portrait.Layers[(int)UnitLayer.OffHand].enabled, Is.True, "its own shield, not in the warrior's starting gear");
            Assert.That(portrait.Layers[(int)UnitLayer.Helmet].enabled, Is.False, "its leather cap left off");
            Assert.That(portrait.Layers[(int)UnitLayer.Hair].enabled, Is.True, "so the hair shows");
            Assert.That(portrait.DeadMark.enabled, Is.False, "never dimmed");
            Assert.That(head.Layers[(int)UnitLayer.Helmet].enabled, Is.True, "the row's head wears what it wears");
            Assert.That(head.Layers[(int)UnitLayer.OffHand].enabled, Is.True);

            // Written after a tick, as a system's write comes after the window's last read.
            Sim.Tick();
            var worn = Sim.EntityManager.GetBuffer<EquipmentSlot>(ada);
            worn[offHand] = new EquipmentSlot { Kind = worn[offHand].Kind };
            Frame();
            Assert.That(portrait.Layers[(int)UnitLayer.OffHand].enabled, Is.False, "the shield taken off");
            Assert.That(head.Layers[(int)UnitLayer.OffHand].enabled, Is.False, "on the row too");
        }

        /// <summary>A row shows a part of the portrait: the face, from the mouth up into the hair.</summary>
        [Test]
        public void Row_ShowsTheFace()
        {
            var ada = Sim.Hire("Ada", "warrior");
            var character = (RectTransform)Row(OpenLooks(), ada).Head.transform;
            var shown = ((RectTransform)character.parent).rect;
            // From the lower left of what is shown.
            var feet = new Vector2(character.anchoredPosition.x + (character.rect.width / 2f), shown.height + character.anchoredPosition.y - character.rect.height);

            foreach (string key in new[] { "beard_mustache", "hair_short" })
            {
                var option = _stage.Assets.Appearance!.Beards.Concat(_stage.Assets.Appearance.MaleHairstyles).Single(option => option.Key == key);
                var sprite = option.Look.Of(WeaponSet.OneHanded)!.Idle.Frames[0];
                var middle = feet + (((sprite.rect.size / 2f) - sprite.pivot) * (UnitsPerWorldUnit / sprite.pixelsPerUnit));
                Assert.That(new Rect(0f, 0f, shown.width, shown.height).Contains(middle), Is.True, $"{key} at {middle}");
            }
        }

        /// <summary>The rows' heads are drawn only when their character changes, and still follow the helmet switch at once.</summary>
        [Test]
        public void HelmetsSwitched_RowHeadsRedrawnNextFrame()
        {
            var ada = Sim.Hire("Ada", "warrior");
            var view = OpenLooks();
            var head = Row(view, ada).Head;
            Assert.That(head.Layers[(int)UnitLayer.Helmet].enabled, Is.True, "precondition: its leather cap");

            _stage.Settings.ShowHelmets = false;
            Frame();
            Assert.That(head.Layers[(int)UnitLayer.Helmet].enabled, Is.False);
            Assert.That(head.Layers[(int)UnitLayer.Hair].enabled, Is.True);

            _stage.Settings.ShowHelmets = true;
            Frame();
            Assert.That(head.Layers[(int)UnitLayer.Helmet].enabled, Is.True);
        }

        [Test]
        public void LongList_ScrollsByWholeRows_OnlyShownRowsHaveViews()
        {
            int count = Config.TavernRows + 3;
            var names = Enumerable.Range(0, count).Select(i => $"Hero{i:00}").ToArray();
            foreach (string name in names)
            {
                Sim.Hire(name, "warrior");
            }

            var view = OpenLooks();
            Assert.That(Config.TavernRows, Is.EqualTo(5), "the manifest's rows");
            Assert.That(view.HubRows, Has.Count.EqualTo(Config.TavernRows), "only the shown rows have views");
            Assert.That(Shown(view).Select(row => row.Name.text), Is.EqualTo(names.Take(Config.TavernRows)));
            Assert.That(view.HubScroll.Step, Is.EqualTo(view.HubPitch));
            Assert.That(view.HubScroll.content.sizeDelta.y, Is.EqualTo(count * view.HubPitch));

            view.HubScroll.content.anchoredPosition = new Vector2(0f, 2 * view.HubPitch);
            Frame();
            Assert.That(Shown(view).Select(row => row.Name.text), Is.EqualTo(names.Skip(2).Take(Config.TavernRows)));
            Assert.That(Shown(view).Select(row => ((RectTransform)row.transform).anchoredPosition.y), Is.EqualTo(Enumerable.Range(2, Config.TavernRows).Select(i => -i * view.HubPitch)));
        }

        /// <summary>Review Focus 3: the rows' heads stand at the idle's first frame; a steady frame draws no row again and allocates nothing.</summary>
        [Test]
        public void RowHeads_FirstIdleFrame_SteadyFrameRedrawsNothing()
        {
            var ada = Sim.Hire("Ada", "warrior");
            Sim.Hire("Bo", "warrior");
            var view = OpenLooks();
            var window = Windows.Open(WindowId.Tavern);
            var head = Row(view, ada).Head;
            var bodies = new HashSet<Sprite>();
            var heads = new HashSet<Sprite>();
            float now = 0f;
            for (int i = 0; i < 40; i++)
            {
                window.Refresh(now);
                if (i == 0)
                {
                    Assert.That(head.Layers[(int)UnitLayer.Body].sprite, Is.SameAs(view.Portrait.Layers[(int)UnitLayer.Body].sprite), "the idle's first frame, as the drawing's at time 0");
                }

                bodies.Add(view.Portrait.Layers[(int)UnitLayer.Body].sprite);
                heads.Add(head.Layers[(int)UnitLayer.Body].sprite);
                now += 0.05f;
            }

            Assert.That(bodies, Has.Count.GreaterThan(1), "precondition: the drawing is animated");
            Assert.That(heads, Has.Count.EqualTo(1), "the heads are not");

            Assert.That(() =>
            {
                for (int i = 0; i < 30; i++)
                {
                    window.Refresh(now += 0.05f);
                }
            }, Is.Not.AllocatingGCMemory(), "steady");

            Row(view, ada).Name.SetText("");
            head.Layers[(int)UnitLayer.Body].sprite = null;
            window.Refresh(now += 0.05f);
            Assert.That(Row(view, ada).Name.text, Is.Empty, "no name written again");
            Assert.That(head.Layers[(int)UnitLayer.Body].sprite, Is.Null, "no head drawn again");

            var look = Sim.EntityManager.GetComponentData<Appearance>(ada);
            Sim.Queue(new SetAppearanceRequest { Character = ada, Value = Other(look) });
            Tick();
            Assert.That(head.Layers[(int)UnitLayer.Body].sprite, Is.Not.Null, "a new look draws the head again");
        }

        private TavernView Open()
        {
            Frame();
            new BuildingWindows(Windows, _stage.Assets).Open(BuildingKind.Tavern);
            Frame();
            return _stage.Ui.Canvas.GetComponentsInChildren<TavernView>().Single();
        }

        private TavernView OpenLooks()
        {
            var view = Open();
            _stage.Click(view.Tabs[(int)TavernTab.Looks]);
            Frame();
            return view;
        }

        private TavernController Controller()
        {
            return (TavernController)Windows.Open(WindowId.Tavern);
        }

        private LooksPage Looks()
        {
            return Controller().Looks;
        }

        private HubRowView[] Shown(TavernView view)
        {
            return view.HubRows.Where(row => row.gameObject.activeSelf).OrderBy(row => -((RectTransform)row.transform).anchoredPosition.y).ToArray();
        }

        private HubRowView Row(TavernView view, Entity character)
        {
            return view.HubRows.Single(row => row.gameObject.activeSelf && row.Character == character);
        }

        /// <summary>The body row: its label and its buttons.</summary>
        private IEnumerable<GameObject> BodyRow(TavernView view)
        {
            return view.LookRows.Bodies.Select(body => body.gameObject).Append(view.LookRows.Labels[LookRowsView.BodyRow].gameObject);
        }

        /// <summary>A valid look with this body: the body's first hairstyle, the content's first skin tone, no beard.</summary>
        private Appearance LookOf(BodyType body)
        {
            ref var options = ref Sim.GetSingleton<ContentDatabase>().Blob.Value.Appearance;
            var look = options.Default;
            look.Body = body;
            look.Hair = options.FirstHairstyle(body);
            return look;
        }

        /// <summary>Two different valid looks of the content.</summary>
        private (Appearance First, Appearance Second) TwoLooks()
        {
            var blob = Sim.GetSingleton<ContentDatabase>().Blob;
            var first = blob.Value.Appearance.Roll(1);
            return (first, Other(first));
        }

        /// <summary>A valid look with another hairstyle of its body.</summary>
        private Appearance Other(Appearance look)
        {
            var own = Hairstyles(look.Body);
            foreach (var hair in own)
            {
                if (hair != look.Hair)
                {
                    var other = look;
                    other.Hair = hair;
                    return other;
                }
            }

            throw new AssertionException("Setup: one hairstyle only.");
        }

        /// <summary>The content's hairstyles of a body, in its order.</summary>
        private List<ContentId> Hairstyles(BodyType body)
        {
            var blob = Sim.GetSingleton<ContentDatabase>().Blob;
            ref var options = ref blob.Value.Appearance;
            ref var own = ref body == BodyType.Female ? ref options.FemaleHairstyles : ref options.MaleHairstyles;
            var hairstyles = new List<ContentId>();
            for (int i = 0; i < own.Length; i++)
            {
                hairstyles.Add(own[i].Id);
            }

            return hairstyles;
        }

        /// <summary>What was sent, queued for the next tick as the real sender does.</summary>
        private void Deliver()
        {
            foreach (var (character, look) in Sent.Looks)
            {
                Sim.Queue(new SetAppearanceRequest { Character = character, Value = look });
            }

            Sent.Looks.Clear();
            foreach (var character in Sent.Dismissed)
            {
                Sim.Queue(new DismissCharacterRequest { Character = character });
            }

            Sent.Dismissed.Clear();
        }

        /// <summary>A frame as the game's: the tick clock and the rejections first, then the UI's.</summary>
        private void Frame()
        {
            _stage.Clock.Observe(0f);
            _stage.Rejections.Sync();
            _stage.Refresh();
        }

        private void Tick()
        {
            Sim.Tick();
            Frame();
        }
    }
}
