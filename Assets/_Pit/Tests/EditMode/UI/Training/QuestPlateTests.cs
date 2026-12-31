using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Roster;
using Pit.Save;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI;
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
        public void EveryStep_SaysItsQuest_FitsThePlate([NUnit.Framework.Range(0, 10)] int step)
        {
            HireByHand();
            Begin(step);
            Frame();

            var shipped = Config.TrainingSteps[step];
            Assert.That(View.Title.text, Is.EqualTo(shipped.Quest.DisplayName));
            Assert.That(Rows(View.Objectives), Is.EqualTo(shipped.Quest.Objectives.Count));
            Assert.That(Rows(View.Controls), Is.EqualTo(shipped.Controls.Length));
            for (int i = 0; i < shipped.Controls.Length; i++)
            {
                Assert.That(View.Controls[i].Words.text, Is.EqualTo(shipped.Controls[i].Text));
            }

            foreach (var row in View.Objectives.Where(row => row.gameObject.activeSelf))
            {
                Assert.That(row.Words.preferredWidth + row.Counter.preferredWidth + 3f, Is.LessThanOrEqualTo(row.Words.rectTransform.rect.width), row.Words.text);
            }

            foreach (var text in View.GetComponentsInChildren<TMP_Text>())
            {
                Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 0.01f), text.text);
            }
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
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Autobattle off" }), "a hired character is on autobattle");

            Panel.Sim.SetControlMode(_hero, ControlMode.Manual);
            Frame();
            Assert.That(ShownWords(), Is.EqualTo(new[] { "Talk" }));
        }

        /// <summary>A step no NPC gave stays as it is once it is met: there is nobody to talk to.</summary>
        [Test]
        public void MetStepWithoutGiver_KeepsItsObjective()
        {
            HireByHand();
            Begin(9);
            Frame();
            Assert.That((View.Title.text, View.Objectives[0].Words.text, View.Objectives[0].Counter.text), Is.EqualTo(("Something to hold", "Craft with King's fang", "0/1")));

            Begin(9, new int4(1, 0, 0, 0));
            Frame();
            Assert.That((View.Objectives[0].Words.text, View.Objectives[0].Counter.text), Is.EqualTo(("Craft with King's fang", "1/1")));
        }

        [Test]
        public void LastStep_SaysBothInShortWords()
        {
            HireByHand();
            Begin(10);
            Frame();

            Assert.That((View.Title.text, View.Objectives[0].Words.text, View.Objectives[1].Words.text), Is.EqualTo(("Two is a company", "Have 2 characters", "Go to Fields together")));
        }

        /// <summary>On autobattle the lines that need manual control give way to how to end it; the others stay, and nothing is added where none gave way.</summary>
        [TestCase(0, new[] { "Autobattle off", "Drag the view", "Back to the character" })]
        [TestCase(1, new[] { "Autobattle off" })]
        [TestCase(2, new[] { "Autobattle off", "Inventory: what you took", "Stats: the Auto-attack box" })]
        [TestCase(3, new[] { "Inventory: wear the cloak", "Open the padlock on the bar", "Skills: learn, drag to bar" })]
        [TestCase(4, new[] { "Autobattle on and off", "Skill slot: loop on or off" })]
        [TestCase(5, new[] { "Inventory: the potions", "Open the padlock on the bar", "Drag a potion to the bar" })]
        [TestCase(6, new[] { "Autobattle off" })]
        [TestCase(7, new[] { "Autobattle off" })]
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
            for (int step = 0; step < Config.TrainingSteps.Length; step++)
            {
                Begin(step);
                Frame();
                Assert.That(View.Rect.sizeDelta.y - View.Rect.anchoredPosition.y, Is.LessThanOrEqualTo(Config.TrainingWindowFirstPlace.y), Config.TrainingSteps[step].Quest.name);
            }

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

        [Test]
        public void Unchanged_WritesAndAllocatesNothing()
        {
            Hire();
            Begin(3);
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
