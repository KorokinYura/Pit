using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Roster;
using Pit.Save;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Quests;
using Pit.UI.Training;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Training
{
    /// <summary>The shipped quest plate over the shipped training: what it says in each step, its places, and when it is there.</summary>
    public sealed class QuestPlateTests
    {
        /// <summary>The smallest canvas the interface is laid out for.</summary>
        private const float SmallestHeight = 540f;

        private readonly string[] _wayToVillage = { "Groups: Recall to village" };
        private readonly string[] _craft = { "Select your character", "Inventory: the materials", "+ click: to stash", "Forge: your class's weapon" };

        private QuestPlateStage _stage = null!;
        private Entity _hero;

        private GroupPanelStage Panel => _stage.Panel;

        private QuestPlateView View => _stage.View;

        private UiConfig Config => Panel.Ui.Config;

        [SetUp]
        public void SetUp()
        {
            _stage = new QuestPlateStage();
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void NoCharacter_Hidden_ThenShown_AfterTheTraining_HiddenAgain()
        {
            Frame();
            Assert.That(View.gameObject.activeSelf, Is.False, "the creation screen covers the game");

            Hire();
            Begin(0);
            Frame();
            Assert.That(View.gameObject.activeSelf, Is.True);

            Begin(Config.TrainingSteps.Length);
            Frame();
            Assert.That(View.gameObject.activeSelf, Is.False);
        }

        /// <summary>The quest's name, a row per objective with its counter, and the step's controls; every text fits its room.</summary>
        [Test]
        public void EveryStep_SaysItsQuest_FitsThePlate([NUnit.Framework.Range(0, 10)] int step, [Values] bool isInVillage)
        {
            HireByHand();
            if (isInVillage)
            {
                Recall();
            }

            Begin(step);
            Frame();

            var shipped = Config.TrainingSteps[step];
            var controls = shipped.Controls.Where(control => isInVillage ? !control.LeadsToVillage && !control.WhileGroupIsOut && !control.NeedsSelected : !control.WorksInVillage).ToArray();
            Assert.That(View.Title.text, Is.EqualTo(shipped.Quest.DisplayName));
            Assert.That(Rows(View.Objectives), Is.EqualTo(shipped.Quest.Objectives.Count));
            Assert.That(ShownWords(), Is.EqualTo(controls.Select(control => control.Text)));
            AssertFits();
        }

        [Test]
        public void Counters_FollowTheQuest_ATalkHasNone()
        {
            Hire();
            Begin(0);
            Frame();
            Assert.That((View.Objectives[0].Words.text, View.Objectives[0].Counter.text), Is.EqualTo(("Talk to Sergeant Bruna", "")));

            Begin(3, new int4(1, 1, 0, 0));
            Frame();
            var rows = View.Objectives.Take(3).Select(row => (row.Words.text, row.Counter.text));
            Assert.That(rows, Is.EqualTo(new[] { ("Wear Cloth cloak", "1/1"), ("Reach level 2", "1/2"), ("Learn a skill", "0/1") }));
        }

        /// <summary>A key by its first binding's name in a cap as wide as it, a mouse button by its picture.</summary>
        [Test]
        public void Controls_ShowTheActionsPresentKeys()
        {
            Panel.Controls.Actions!.Ui.OpenStats.ApplyBindingOverride("<Keyboard>/f5");
            HireByHand();
            Begin(2);
            Frame();

            var rows = View.Controls;
            Assert.That((rows[0].Mouse.gameObject.activeSelf, rows[0].Mouse.sprite), Is.EqualTo((true, View.MouseRight)));
            Assert.That(rows.Skip(1).Take(3).Select(row => (row.Cap.gameObject.activeSelf, row.Mouse.gameObject.activeSelf, row.Key.text)), Is.EqualTo(new[] { (true, false, "S"), (true, false, "I"), (true, false, "F5") }));
            Assert.That(rows[3].Cap.sizeDelta.x, Is.GreaterThan(rows[2].Cap.sizeDelta.x));
            Assert.That(rows[2].Words.rectTransform.anchoredPosition.x, Is.EqualTo(rows[2].Cap.sizeDelta.x + View.WordsGap));

            Begin(3);
            Frame();
            Assert.That(rows[1].Mouse.sprite, Is.EqualTo(View.MouseLeft));

            Begin(0);
            Frame();
            Assert.That((rows[1].Mouse.gameObject.activeSelf, rows[1].Cap.gameObject.activeSelf, rows[1].Mouse.sprite), Is.EqualTo((true, false, View.MouseMiddle)));
        }

        /// <summary>Met, or between two quests: whom to talk to; on autobattle, where orders do nothing, how to end it.</summary>
        [Test]
        public void MetOrNoneTaken_SaysToTalk_AndHowToEndAutobattle([Values] bool isMet)
        {
            Hire();
            if (isMet)
            {
                Begin(6, new int4(16, 0, 0, 0));
            }
            else
            {
                Begin(6);
                _stage.Log().Clear();
            }

            Frame();
            Assert.That((View.Title.text, View.Objectives[0].Words.text, View.Objectives[0].Counter.text), Is.EqualTo(("Nothing stays buried", "Talk to Sergeant Bruna", "")));
            Assert.That(Rows(View.Objectives), Is.EqualTo(1));
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Autobattle off" }), "on autobattle");

            Panel.Sim.SetControlMode(_hero, ControlMode.Manual);
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Talk" }));
        }

        /// <summary>Odo's first step from the outpost to its claim: until somebody is in the village, whatever is watched, only the way there.</summary>
        [Test]
        public void SomethingToHold_EveryStateInItsOrder()
        {
            Hire();
            Begin(9);
            Frame();
            Assert.That(View.Title.text, Is.EqualTo("Something to hold"));
            Assert.That(_stage.ShownObjectives(), Is.EqualTo(new[] { ("Craft with King's fang", "0/1") }));
            Assert.That(ShownWords(), Is.EqualTo(_wayToVillage), "in the outpost, on autobattle");

            Panel.Sim.Observe(Entity.Null);
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(_wayToVillage), "the Village button alone brings nobody there");

            Recall();
            Frame();
            Assert.That(Panel.Selection.Selected, Is.EqualTo(Entity.Null), "precondition: nobody is selected after a Recall");
            Assert.That(ShownWords(), Is.EqualTo(_craft));
            Assert.That(View.Controls.Take(4).Select(row => row.Cap.gameObject.activeSelf ? row.Key.text : row.Mouse.sprite.name), Is.EqualTo(new[] { View.MouseLeft.name, "I", "Left Shift", View.MouseLeft.name }));

            Assert.That(Panel.Selection.TrySelect(_hero), Is.True, "precondition");
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(_craft), "selected, on autobattle");

            Begin(9, new int4(1, 0, 0, 0));
            Frame();
            AssertClaims("Something to hold");

            Begin(10, new int4(1, 0, 0, 0));
            Frame();
            Assert.That(View.Title.text, Is.EqualTo("Two is a company"), "claimed");
        }

        /// <summary>What the king's quest gave is needed in the stash: with all of it there, only the forge is left to say.</summary>
        [Test]
        public void SomethingToHold_MaterialsInTheStash_OnlyTheForgeIsLeft()
        {
            Hire();
            Recall();
            Begin(9);
            var materials = Config.TrainingSteps[8].Quest!.RewardItems;
            Assert.That(materials, Has.Count.GreaterThan(1), "precondition");
            foreach (var material in materials.Skip(1))
            {
                Panel.Sim.Give(Panel.Sim.Stash, material.Item!.name, material.Count);
            }

            Panel.Sim.Give(_hero, materials[0].Item!.name, materials[0].Count);
            Panel.Sim.Tick();
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(_craft), "one is still in the bag");

            Panel.Sim.Unload(_hero);
            Panel.Sim.Tick();
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Forge: your class's weapon" }));
        }

        /// <summary>A save from before the step was built gets it, and the materials in the stash, as it loads: nothing is left to move.</summary>
        [Test]
        public void SomethingToHold_MaterialsMadeUpByTheLoad_OnlyTheForge()
        {
            Hire();
            Recall();
            Begin(9);
            _stage.Log().Clear();
            string json = new SaveSerializer().Serialize(new SaveWriter().Write(Panel.Sim.World));

            using var loaded = new QuestPlateStage();
            new SaveLoader().Load(loaded.Sim.World, new SaveSerializer().Deserialize(json));
            loaded.Sim.Tick(2);
            loaded.Frame();

            Assert.That(loaded.View.Title.text, Is.EqualTo("Something to hold"), "precondition");
            Assert.That(loaded.ShownWords(), Is.EqualTo(new[] { "Forge: your class's weapon" }));
        }

        /// <summary>The plate says only the training's quests; the others' lines would fit it too.</summary>
        [Test]
        public void EveryShippedObjective_FitsThePlatesLine()
        {
            Hire();
            Begin(0);
            Frame();
            var row = View.Objectives[0];
            var lines = new QuestLines(Panel.Assets);
            foreach (var objective in Panel.Quests.Snapshot.Value.Quests.SelectMany(quest => quest.Objectives))
            {
                string words = lines.AppendShortNeed(new StringBuilder(), objective).ToString();
                string counter = lines.AppendCount(new StringBuilder(), objective, objective.Count).ToString();
                float width = row.Words.GetPreferredValues(words).x + row.Counter.GetPreferredValues(counter).x;
                Assert.That(width + 3f, Is.LessThanOrEqualTo(row.Words.rectTransform.rect.width), words);
            }
        }

        /// <summary>Odo's last step from the village to its claim. The companion hired starts on manual control, so how to switch the selected one is said there. Groups are made in the village, and who is there joins one that is out; the tavern hires with nobody there.</summary>
        [Test]
        public void TwoIsACompany_EveryStateInItsOrder()
        {
            Hire();
            var group = GroupOfHero();
            Recall();
            Begin(10, new int4(1, 0, 0, 0));
            Frame();
            Assert.That(_stage.ShownObjectives(), Is.EqualTo(new[] { ("Have 2 characters", "1/2"), ("Go to Fields together", "0/2") }));
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Storehouse: take the weapon", "Tavern: hire a companion", "Select your companion", "Groups: add and send" }));

            Panel.Sim.SendGroup(group, "fields");
            Begin(10, new int4(1, 1, 0, 0));
            Frame();
            Assert.That(Panel.Watched.Id, Is.EqualTo(new ContentId("fields")), "precondition: watched");
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Groups: Recall to village", "Tavern: hire a companion" }), "alone in the fields");

            var companion = Panel.Sim.Hire("Mira", "warrior");
            Begin(10, new int4(2, 1, 0, 0));
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Groups: Recall to village", "Storehouse: take the weapon", "Autobattle on and off", "Groups: add and send" }), "hired, in the village, the hero out");

            Panel.Sim.Recall(group);
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Storehouse: take the weapon", "Select your companion", "Groups: add and send" }), "both in the village");

            Panel.Sim.MoveMember(companion, group);
            Panel.Sim.SendGroup(group, "fields");
            Kill(companion);
            // Both stood there alive for a moment, and that counted.
            Begin(10, new int4(2, 1, 0, 0));
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(_wayToVillage), "the companion died there before it counted");

            Begin(10, new int4(2, 2, 0, 0));
            Frame();
            AssertClaims("Two is a company");

            Begin(11);
            Frame();
            Assert.That(View.gameObject.activeSelf, Is.False, "claimed: the training is over");
        }

        /// <summary>Who hired earlier reads nothing about hiring.</summary>
        [Test]
        public void TwoIsACompany_TwoCharactersAlready_NothingOfHiring()
        {
            _hero = _stage.Hire(2)[0];
            Begin(10, new int4(2, 0, 0, 0));
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(_wayToVillage));

            Recall();
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Storehouse: take the weapon", "Select your companion", "Groups: add and send" }));
        }

        /// <summary>The companion dismissed before the quest is claimed: the plate asks for one again and says where to hire.</summary>
        [Test]
        public void TwoIsACompany_CompanionDismissed_SaysToHireAgain()
        {
            Hire();
            var companion = Panel.Sim.Hire("Mira", "warrior");
            Recall();
            Begin(10, new int4(2, 0, 0, 0));
            Frame();
            Assert.That(ShownWords(), Has.No.Member("Tavern: hire a companion"), "precondition");

            Panel.Sim.Queue(new DismissCharacterRequest { Character = companion });
            Panel.Sim.Tick();
            Frame();

            Assert.That(Panel.Sim.EntityManager.Exists(companion), Is.False, "precondition: gone");
            Assert.That(_stage.ShownObjectives(), Is.EqualTo(new[] { ("Have 2 characters", "1/2"), ("Go to Fields together", "0/2") }));
            Assert.That(ShownWords(), Has.Member("Tavern: hire a companion"));
        }

        /// <summary>The key switches the selected character, and nobody is selected in the village until the player does it: both lines share a row.</summary>
        [Test]
        public void TwoIsACompany_NobodySelected_SaysToSelect_ThenTheAutobattleKey()
        {
            Hire();
            var companion = Panel.Sim.Hire("Mira", "warrior");
            var group = GroupOfHero();
            Recall();
            Panel.Sim.Observe(Entity.Null);
            Begin(10, new int4(2, 0, 0, 0));
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Storehouse: take the weapon", "Select your companion", "Groups: add and send" }), "nobody");

            Assert.That(Panel.Selection.TrySelect(_hero), Is.True, "precondition");
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Storehouse: take the weapon", "Autobattle on and off", "Groups: add and send" }), "the hero, on autobattle");

            Panel.Sim.SetControlMode(companion, ControlMode.Manual);
            Assert.That(Panel.Selection.TrySelect(companion), Is.True, "precondition");
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Storehouse: take the weapon", "Autobattle on and off", "Groups: add and send" }), "the companion, by hand");

            Assert.That(Panel.Selection.TrySelect(_hero), Is.True, "precondition");
            Panel.Sim.SendGroup(group, "fields");
            Frame();
            Assert.That(Panel.Selection.Selected, Is.EqualTo(Entity.Null), "precondition: the selected one left the village");
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Groups: Recall to village", "Storehouse: take the weapon", "Select your companion", "Groups: add and send" }), "nobody again");
        }

        /// <summary>Recall is said while any group is out, a wiped-out one nobody watches too, and goes with the visit.</summary>
        [Test]
        public void TwoIsACompany_OneAtHomeOneOut_SaysRecallToo()
        {
            Hire();
            var home = Panel.CreateGroup(1);
            Begin(10, new int4(2, 0, 0, 0));
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Groups: Recall to village", "Storehouse: take the weapon", "Autobattle on and off", "Groups: add and send" }), "the older one out, selected");
            // The tallest it gets, two objectives and four controls: one at home and one out are two characters, so nothing is said of hiring.
            AssertFits();
            AssertOverTheWindows();

            Kill(_hero);
            Panel.Sim.Observe(home);
            Begin(10, new int4(2, 0, 0, 0));
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Groups: Recall to village", "Storehouse: take the weapon", "Select your companion", "Groups: add and send" }), "it lies there, unwatched; nobody is selected");
            AssertFits();
            AssertOverTheWindows();

            Begin(10, new int4(1, 2, 0, 0));
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Tavern: hire a companion" }), "visited");
        }

        /// <summary>A step without a control that needs manual control says the same on autobattle, so it isn't drawn again.</summary>
        [Test]
        public void SelectingAnAutobattler_NothingToGiveWay_DrawsNothing()
        {
            Hire();
            Recall();
            Begin(9);
            Frame();
            View.Controls[0].Words.SetText("mark");

            Assert.That(Panel.Selection.TrySelect(_hero), Is.True, "precondition");
            Frame();

            Assert.That(View.Controls[0].Words.text, Is.EqualTo("mark"));
        }

        /// <summary>Nobody has to live for a claim in the quests window; what is still to do needs somebody.</summary>
        [Test]
        public void WipedOut_AFinishedStepOfOdos_StillSaysToClaim([Values(9, 10)] int step)
        {
            Hire();
            Begin(step);
            Kill(_hero);
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Groups: Rejoin" }));

            Begin(step, step == 9 ? new int4(1, 0, 0, 0) : new int4(2, 2, 0, 0));
            Frame();
            AssertClaims(Config.TrainingSteps[step].Quest.DisplayName);
        }

        /// <summary>The key is the quests window's own.</summary>
        [Test]
        public void Claim_ShowsTheQuestsWindowsKey()
        {
            Panel.Controls.Actions!.Ui.OpenQuests.ApplyBindingOverride("<Keyboard>/f6");
            Hire();
            Begin(9, new int4(1, 0, 0, 0));
            Frame();

            Assert.That((View.Controls[0].Cap.gameObject.activeSelf, View.Controls[0].Key.text), Is.EqualTo((true, "F6")));
        }

        /// <summary>On autobattle the lines that need manual control give way to how to end it; the others stay, and nothing is added where none gave way.</summary>
        [TestCase(0, new[] { "Autobattle off", "Drag the view", "Back to the character" })]
        [TestCase(1, new[] { "Autobattle off" })]
        [TestCase(2, new[] { "Autobattle off", "Inventory: what you took", "Stats: the Auto-attack box" })]
        [TestCase(3, new[] { "Inventory: wear the cloak", "Open the padlock on the bar", "Skills: learn, drag to bar" })]
        [TestCase(4, new[] { "Autobattle on and off", "Skill slot: loop on or off" })]
        [TestCase(5, new[] { "Inventory: the potions", "Open the padlock on the bar", "Drag a potion to the bar", "Look up enemies and items" })]
        [TestCase(6, new[] { "Autobattle off" })]
        [TestCase(7, new[] { "Autobattle off" })]
        [TestCase(8, new[] { "Autobattle off" })]
        public void OnAutobattle_SaysNoControlThatDoesNothing(int step, string[] expected)
        {
            Hire();
            Begin(step);
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(expected));

            Panel.Sim.SetControlMode(_hero, ControlMode.Manual);
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(Config.TrainingSteps[step].Controls.Select(control => control.Text)));
        }

        /// <summary>With the whole group dead nothing of the step can be done: only how to bring it back, over what it still has to do.</summary>
        [Test]
        public void GroupWipedOut_SaysRejoin([Values] bool isMet)
        {
            var heroes = _stage.Hire(2);
            Begin(6, new int4(isMet ? 16 : 5, 0, 0, 0));
            Frame();
            string title = View.Title.text;
            var objectives = _stage.ShownObjectives();

            Kill(heroes[0]);
            Frame();
            Assert.That(ShownWords(), Has.None.EqualTo("Groups: Rejoin"), "one of them lives");

            Kill(heroes[1]);
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Groups: Rejoin" }));
            Assert.That(View.Title.text, Is.EqualTo(title));
            Assert.That(_stage.ShownObjectives(), Is.EqualTo(objectives));
        }

        [Test]
        public void LoneCharacterDead_SaysRejoin_UntilItIsBack()
        {
            HireByHand();
            Begin(6);
            Kill(_hero);
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Groups: Rejoin" }));

            Panel.Sim.Rejoin(Panel.Sim.EntityManager.GetComponentData<GroupMember>(_hero).Group);
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(Config.TrainingSteps[6].Controls.Select(control => control.Text)));
        }

        /// <summary>The way into the cellar is said until the watched group is there, the objective all along; a wiped-out group is told of Rejoin there too.</summary>
        [Test]
        public void InTheObjectivesLocation_TheWayThereIsLeftOut()
        {
            HireByHand();
            var outside = Panel.Sim.EntityManager.GetComponentData<GroupMember>(_hero).Group;
            var inside = Panel.CreateGroup(1, "cellar");
            Begin(8);
            Frame();
            var objectives = _stage.ShownObjectives();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Enter the ruins' cellar" }));
            float height = View.Rect.sizeDelta.y;

            foreach (var mode in new[] { ControlMode.Auto, ControlMode.Manual })
            {
                Panel.Sim.SetControlMode(Panel.Member(inside, 0), mode);
                Panel.Sim.Observe(inside);
                Frame();
                Assert.That(ShownWords(), Is.Empty, mode.ToString());
                Assert.That(View.Rule.gameObject.activeSelf, Is.False);
                Assert.That(View.Rect.sizeDelta.y, Is.LessThan(height), "no empty room for them");
                Assert.That(_stage.ShownObjectives(), Is.EqualTo(objectives));

                Panel.Sim.Observe(outside);
                Frame();
                Assert.That(ShownWords(), Is.EqualTo(new[] { "Enter the ruins' cellar" }));
                Assert.That(View.Rect.sizeDelta.y, Is.EqualTo(height));
            }

            Kill(Panel.Member(inside, 0));
            Panel.Sim.Observe(inside);
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Groups: Rejoin" }));
        }

        /// <summary>A load goes on with the plate as it was.</summary>
        [Test]
        public void LoadedInEveryStep_SaysTheSame([NUnit.Framework.Range(0, 10)] int step)
        {
            Hire();
            Begin(step, HalfOf(Config.TrainingSteps[step].Quest));
            Frame();
            string json = new SaveSerializer().Serialize(new SaveWriter().Write(Panel.Sim.World));

            using var loaded = new QuestPlateStage();
            var report = new SaveLoader().Load(loaded.Sim.World, new SaveSerializer().Deserialize(json));
            loaded.Sim.Tick(2);
            loaded.Frame();

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(loaded.View.gameObject.activeSelf, Is.True);
            Assert.That(loaded.View.Title.text, Is.EqualTo(View.Title.text));
            Assert.That(loaded.ShownObjectives(), Is.EqualTo(_stage.ShownObjectives()));
            Assert.That(TaughtWindows(loaded), Is.EqualTo(TaughtWindows(_stage)));
        }

        /// <summary>A free window opens under the tallest plate, with room for it over the bar at the smallest canvas, and the statistics stand left of it.</summary>
        [Test]
        public void EveryStep_ClearOfWindowsAndStatistics()
        {
            HireByHand();
            float own = ((RectTransform)Panel.Statistics.transform).anchoredPosition.x;
            AssertEveryStepOverTheWindows();
            Recall();
            AssertEveryStepOverTheWindows();

            foreach (var id in new[] { WindowId.Npc, WindowId.Quests })
            {
                var window = Panel.Ui.Config.WindowPrefabs.Concat(Shipped().WindowPrefabs).First(prefab => prefab.Id == id).Prefab;
                Assert.That(Config.TrainingWindowFirstPlace.y + ((RectTransform)window.transform).sizeDelta.y, Is.LessThanOrEqualTo(SmallestHeight - Panel.BarHeight), id.ToString());
            }

            var statistics = (RectTransform)Panel.Statistics.transform;
            Assert.That(-statistics.anchoredPosition.x, Is.GreaterThanOrEqualTo(View.Rect.sizeDelta.x - View.Rect.anchoredPosition.x));
            Begin(Config.TrainingSteps.Length);
            Frame();
            Assert.That(statistics.anchoredPosition.x, Is.EqualTo(own), "in the corner again");
        }

        /// <summary>The shipped prefab against the manifest's questPlate block: every place, gap and color.</summary>
        [Test]
        public void Prefab_AsTheManifestSays()
        {
            var plate = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["questPlate"]!;
            var prefab = Shipped().QuestPlatePrefab;
            var controls = plate["controls"]!;
            var (key, mouse, label) = (controls["key"]!, controls["mouse"]!, controls["label"]!);
            var control = prefab.ControlTemplate;

            Assert.That(prefab.Rect.anchoredPosition, Is.EqualTo(new Vector2(-Number(plate, "right"), -Number(plate, "top"))));
            Assert.That(prefab.Rect.sizeDelta.x, Is.EqualTo(Number(plate, "w")));
            AssertBlock(prefab.Title.rectTransform, plate["title"]!);
            AssertBlock((RectTransform)prefab.ObjectiveTemplate.transform, plate["objectives"]!);
            Assert.That((prefab.Rule.anchoredPosition.x, prefab.Rule.sizeDelta), Is.EqualTo((Number(plate["rule"]!, "x"), new Vector2(Number(plate["rule"]!, "w"), Number(plate["rule"]!, "h")))));
            Assert.That(((RectTransform)control.transform).anchoredPosition.x, Is.EqualTo(Number(controls, "x")));
            Assert.That((prefab.ObjectivePitch, prefab.ControlPitch, prefab.RuleGap, prefab.ControlGap, prefab.BottomGap), Is.EqualTo((Number(plate["objectives"]!, "pitch"), Number(controls, "pitch"), Number(plate["rule"]!, "gap"), Number(controls, "gap"), Number(controls, "bottom"))));
            Assert.That((prefab.MinCapWidth, prefab.CapPadding, prefab.WordsGap), Is.EqualTo((Number(key, "minW"), Number(key, "pad"), Number(label, "gap"))));
            Assert.That((control.Cap.sizeDelta.y, control.Key.rectTransform.anchoredPosition.y), Is.EqualTo((Number(key, "h"), -Number(key, "textY"))));
            Assert.That((control.Mouse.rectTransform.anchoredPosition.y, control.Mouse.rectTransform.sizeDelta), Is.EqualTo((-Number(mouse, "y"), new Vector2(Number(mouse, "w"), Number(mouse, "h")))));
            Assert.That((control.Words.rectTransform.anchoredPosition.y, control.Words.rectTransform.sizeDelta.y), Is.EqualTo((-Number(label, "y"), Number(label, "h"))));

            Assert.That(prefab.GetComponent<Image>().sprite.name, Is.EqualTo((string)plate["sprite"]!));
            Assert.That(control.Cap.GetComponent<Image>().sprite.name, Is.EqualTo((string)key["sprite"]!));
            Assert.That(new[] { prefab.MouseLeft.name, prefab.MouseMiddle.name, prefab.MouseRight.name }, Is.EqualTo(mouse["sprites"]!.Select(sprite => (string)sprite!)));

            // On the attached plate: what the view colors itself counts too.
            Assert.That((Color32)View.Title.color, Is.EqualTo(ColorOf(plate["title"]!)));
            Assert.That((Color32)View.Rule.GetComponent<Image>().color, Is.EqualTo(ColorOf(plate["rule"]!)));
            Assert.That((Color32)View.ControlTemplate.Words.color, Is.EqualTo(ColorOf(controls)));
            Assert.That((Color32)View.ControlTemplate.Key.color, Is.EqualTo(ColorOf(key)));
            Assert.That((string)plate["objectives"]!["color"]!, Is.EqualTo("text"), "precondition");
            Assert.That((View.ObjectiveTemplate.Words.color, View.ObjectiveTemplate.Counter.color), Is.EqualTo((Config.TextColor, Config.TextColor)));
        }

        [Test]
        public void TakesNoPointer()
        {
            Assert.That(View.GetComponentsInChildren<Graphic>(true).Where(graphic => graphic.raycastTarget), Is.Empty);
        }

        /// <param name="step">Also the one that looks into the stash.</param>
        [TestCase(3)]
        [TestCase(9)]
        public void Unchanged_WritesAndAllocatesNothing(int step)
        {
            Hire();
            Recall();
            Begin(step);
            Frame();
            View.Title.SetText("mark");
            Frame();

            Assert.That(View.Title.text, Is.EqualTo("mark"));
            Assert.That(() => _stage.Controller.Refresh(), Is.Not.AllocatingGCMemory());
        }

        /// <summary>A kill writes its counter alone: the rest of the plate says the same.</summary>
        [Test]
        public void Progress_WritesOnlyTheCounterThatChanged()
        {
            Hire();
            Begin(4, new int4(3, 0, 0, 0));
            Frame();
            View.Title.SetText("mark");
            View.Objectives[0].Words.SetText("mark");
            View.Objectives[1].Counter.SetText("mark");
            View.Controls[0].Words.SetText("mark");

            Begin(4, new int4(4, 0, 0, 0));
            Frame();

            Assert.That(View.Objectives[0].Counter.text, Is.EqualTo("4/11"));
            Assert.That(new[] { View.Title.text, View.Objectives[0].Words.text, View.Objectives[1].Counter.text, View.Controls[0].Words.text }, Is.All.EqualTo("mark"));
        }

        private void AssertEveryStepOverTheWindows()
        {
            for (int step = 0; step < Config.TrainingSteps.Length; step++)
            {
                Begin(step);
                Frame();
                AssertOverTheWindows();
            }
        }

        private void AssertOverTheWindows()
        {
            Assert.That(View.Rect.sizeDelta.y - View.Rect.anchoredPosition.y, Is.LessThanOrEqualTo(Config.TrainingWindowFirstPlace.y), View.Title.text);
        }

        /// <summary>Every text shown fits its room.</summary>
        private void AssertFits()
        {
            foreach (var row in View.Objectives.Where(row => row.gameObject.activeSelf))
            {
                Assert.That(row.Words.preferredWidth + row.Counter.preferredWidth + 3f, Is.LessThanOrEqualTo(row.Words.rectTransform.rect.width), row.Words.text);
            }

            foreach (var text in View.GetComponentsInChildren<TMP_Text>())
            {
                Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 0.01f), text.text);
            }
        }

        private void AssertClaims(string title)
        {
            Assert.That(View.Title.text, Is.EqualTo(title));
            Assert.That(_stage.ShownObjectives(), Is.EqualTo(new[] { ("Claim it in the quests window", "") }));
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Quests" }));
            Assert.That(View.Controls[0].Cap.gameObject.activeSelf, Is.True, "a key");
            AssertFits();
        }

        private Entity GroupOfHero()
        {
            return Panel.Sim.EntityManager.GetComponentData<GroupMember>(_hero).Group;
        }

        /// <summary>The hero's group is in the village, and watched there.</summary>
        private void Recall()
        {
            Panel.Sim.Recall(GroupOfHero());
            Panel.Sim.Observe(GroupOfHero());
        }

        private void Kill(Entity hero)
        {
            Panel.Sim.RequestDamage(hero, 100_000);
            Panel.Sim.Tick(2);
            Assert.That(Panel.Sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: dead");
        }

        /// <summary>A step half done, as the world of a new warrior has it: what is counted, and its level.</summary>
        private int4 HalfOf(QuestAsset quest)
        {
            var progress = new int4(0);
            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                progress[i] = quest.Objectives[i].Kind switch
                {
                    QuestObjectiveKind.Kill or QuestObjectiveKind.HitEnemy => quest.Objectives[i].Count / 2,
                    QuestObjectiveKind.ReachLevel or QuestObjectiveKind.Hire => 1,
                    _ => 0,
                };
            }

            return progress;
        }

        private WindowId[] TaughtWindows(QuestPlateStage stage)
        {
            var shown = new ShownWindows(new TrainingProgress(stage.Panel.Quests), stage.Panel.Ui.Config);
            return new[] { WindowId.Inventory, WindowId.Stats, WindowId.Skills }.Where(shown.IsShown).ToArray();
        }

        private float Number(JToken block, string name) => (float)block[name]!;

        private Color32 ColorOf(JToken block)
        {
            var color = block["color"]!.Select(value => (byte)value!).ToArray();
            return new Color32(color[0], color[1], color[2], 255);
        }

        private void AssertBlock(RectTransform part, JToken block)
        {
            Assert.That((part.anchoredPosition, part.sizeDelta), Is.EqualTo((new Vector2(Number(block, "x"), -Number(block, "y")), new Vector2(Number(block, "w"), Number(block, "h")))), part.name);
        }

        private UiConfig Shipped()
        {
            return AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);
        }

        private int Rows<T>(IEnumerable<T> rows) where T : MonoBehaviour
        {
            return rows.Count(row => row.gameObject.activeSelf);
        }

        private string[] ShownWords() => _stage.ShownWords();

        private void Hire()
        {
            _hero = _stage.Hire()[0];
        }

        /// <summary>As <see cref="Hire"/>, under manual control: every control of a step is shown.</summary>
        private void HireByHand()
        {
            Hire();
            Panel.Sim.SetControlMode(_hero, ControlMode.Manual);
        }

        private void Begin(int step, int4 progress = default) => _stage.Begin(step, progress);

        private void Frame() => _stage.Frame();
    }
}
