using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.NewGame;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.NewGame
{
    /// <summary>
    /// What the player does on the shipped creation screen and what it sends. The classes are <see cref="TavernContent"/>'s
    /// (the cleric, not a starter class, before the warrior), or the shipped ones where a test says so. What Begin sends is
    /// delivered to the simulation by hand.
    /// </summary>
    public sealed class NewGameControllerTests
    {
        private readonly List<Object> _copies = new List<Object>();
        private GroupPanelStage _stage = null!;
        private NewGameScreen _screen = null!;
        private float _now;

        private NewGameView View => _screen.View!;

        private List<StartGameRequest> Sent => _stage.NewGames.Starts;

        private ContentId Warrior => new ContentId(TavernContent.Warrior);

        [SetUp]
        public void SetUp()
        {
            var (catalog, content) = new TavernContent().Create(_copies);
            Stage(catalog, content);
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _copies.ForEach(Object.DestroyImmediate);
            _copies.Clear();
        }

        [Test]
        public void Opens_RandomNameAndLook_FirstStarterChosen()
        {
            Assert.That(View.Cards.Select(card => card.Class), Is.EqualTo(new[] { Warrior }), "starter classes only");
            Assert.That(View.Cards[0].Button.IsChosen, Is.True);
            Assert.That(_stage.Assets.MaleNames.Concat(_stage.Assets.FemaleNames), Has.Member(View.Name.Text));
            Assert.That(View.Plate.text, Is.EqualTo(View.Name.Text));
            Assert.That(View.LookRows.HairBox.text, Is.Not.Empty);
            Assert.That(View.Stats.Title.text, Is.EqualTo("Warrior, level 1"));
            Assert.That(View.Message.text, Is.Empty);
            Assert.That(View.Begin.interactable, Is.True, "a click on Begin is enough");
        }

        /// <summary>The shipped starter classes, each with its icon, its two lines and a slot per skill of the hire but the basic attack.</summary>
        [Test]
        public void Shipped_ThreeCards_LinesAndSkills()
        {
            var content = StageShipped();
            var starters = content.Classes.Where(definition => definition.IsStarter).ToDictionary(definition => new ContentId(definition.Key));

            Assert.That(View.Cards.Select(card => card.Name.text), Is.EqualTo(new[] { "Warrior", "Archer", "Elemental mage" }));
            foreach (var card in View.Cards)
            {
                var definition = starters[card.Class];
                Assert.That(card.Icon.sprite, Is.SameAs(_stage.Assets.ClassIcon(card.Class)), definition.Key);
                Assert.That(card.Lines.Select(line => line.text), Is.EqualTo(_stage.Assets.ClassLines(card.Class)), definition.Key);
                Assert.That(card.Lines.Select(line => line.text), Has.All.Not.Empty, definition.Key);
                var skills = definition.Skills.Where(skill => skill != definition.BasicAttackSkill).ToArray();
                Assert.That(skills, Is.Not.Empty, $"{definition.Key}: precondition");
                Assert.That(card.Skills, Has.Count.EqualTo(skills.Length), definition.Key);
                for (int i = 0; i < skills.Length; i++)
                {
                    var slot = card.Skills[i];
                    Assert.That(slot.Icon.enabled && slot.Icon.sprite != null, Is.True, skills[i]);
                    _stage.Hover(slot);
                    Assert.That(_stage.Tooltip.Name.text, Does.Contain(_stage.Assets.SkillName(new ContentId(skills[i]))));
                    Assert.That(_stage.Tooltip.Description.text, Is.Not.Empty, skills[i]);
                    _stage.Leave(slot);
                    Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, skills[i]);
                }
            }
        }

        /// <summary>A passive the class starts with is one of its card's skills, told in full as the others are.</summary>
        [Test]
        public void StartingPassive_OnTheCard_WithItsTooltip()
        {
            TearDown();
            var (catalog, content) = new TavernContent().Create(_copies);
            content.Classes.Find(definition => definition.Key == TavernContent.Warrior).Skills.Add("dual_wield");
            Stage(catalog, content);

            var card = View.Cards.Single();
            Assert.That(card.Skills, Has.Count.EqualTo(2), "Battle cry and the passive");
            _stage.Hover(card.Skills[1]);

            Assert.That(_stage.Tooltip.Name.text, Does.Contain("Dual wield"));
            Assert.That(_stage.Tooltip.Description.text, Does.Contain("A second weapon fits the off hand: one-handed sword."));
        }

        /// <summary>The widest shipped texts fit their places: nothing of a card is cut.</summary>
        [Test]
        public void Shipped_CardTexts_FitTheirPlaces()
        {
            StageShipped();
            foreach (var card in View.Cards)
            {
                foreach (var text in card.Lines.Append(card.Name))
                {
                    Assert.That(text.GetPreferredValues(text.text).x, Is.LessThanOrEqualTo(text.rectTransform.rect.width), text.text);
                }

                var last = card.Skills[card.Skills.Count - 1].Rect;
                Assert.That(last.anchoredPosition.x + last.rect.width, Is.LessThanOrEqualTo(((RectTransform)card.transform).rect.width), $"{card.name}: its skills");
            }
        }

        /// <summary>A click on a card or on one of its skills chooses the class: the card, the numbers and the drawing.</summary>
        [Test]
        public void Card_OrItsSkill_Clicked_ChoosesClass()
        {
            StageShipped();
            var looks = View.LookRows.HairBox.text;
            _stage.Click(View.Cards[1].Button);
            Frame();
            Assert.That(View.Cards.Select(card => card.Button.IsChosen), Is.EqualTo(new[] { false, true, false }));
            Assert.That(View.Stats.Title.text, Is.EqualTo("Archer, level 1"));
            Assert.That(View.LookRows.HairBox.text, Is.EqualTo(looks), "the look stays");

            _stage.RightClick(View.Cards[2].Skills[0]);
            Frame();
            Assert.That(View.Cards.Select(card => card.Button.IsChosen), Is.EqualTo(new[] { false, true, false }), "only the left button chooses");

            _stage.Click(View.Cards[2].Skills[0]);
            Frame();
            Assert.That(View.Cards.Select(card => card.Button.IsChosen), Is.EqualTo(new[] { false, false, true }));

            _stage.Click(View.Begin);
            Assert.That(Sent.Single().ClassId, Is.EqualTo(View.Cards[2].Class));
        }

        [Test]
        public void LookChosen_Sent()
        {
            _stage.Click(View.LookRows.Bodies[(int)BodyType.Female]);
            Frame();
            _stage.Click(View.LookRows.HairRight);
            _stage.Click(View.LookRows.Swatches[1].Button);
            Frame();

            _stage.Click(View.Begin);

            var look = Sent.Single().Look;
            Assert.That((look.Body, look.Skin), Is.EqualTo((BodyType.Female, View.LookRows.Swatches[1].Tone)));
            Assert.That(_stage.Assets.HairstyleName(look.Hair), Is.EqualTo(View.LookRows.HairBox.text));
        }

        /// <summary>A drawn name goes with the body, a typed one stays.</summary>
        [Test]
        public void BodyChange_RedrawsDrawnName_KeepsTyped()
        {
            _stage.Click(View.LookRows.Bodies[(int)BodyType.Male]);
            Frame();
            Assert.That(_stage.Assets.MaleNames, Has.Member(View.Name.Text));
            _stage.Click(View.LookRows.Bodies[(int)BodyType.Female]);
            Frame();
            Assert.That(_stage.Assets.FemaleNames, Has.Member(View.Name.Text));

            View.Name.Field.text = "Zed";
            _stage.Click(View.LookRows.Bodies[(int)BodyType.Male]);
            Frame();
            Assert.That((View.Name.Text, View.Plate.text), Is.EqualTo(("Zed", "Zed")));

            _stage.Click(View.Die);
            Frame();
            Assert.That(_stage.Assets.MaleNames, Has.Member(View.Name.Text));
            _stage.Click(View.LookRows.Bodies[(int)BodyType.Female]);
            Frame();
            Assert.That(_stage.Assets.FemaleNames, Has.Member(View.Name.Text), "the die's name isn't a typed one");
        }

        /// <summary>The longest name the field takes shows whole on the plate.</summary>
        [Test]
        public void LongestName_WholeOnThePlate()
        {
            View.Name.Field.text = new string('W', _stage.Ui.Config.NameMaxLength + 5);
            Frame();

            Assert.That(View.Plate.text, Is.EqualTo(new string('W', _stage.Ui.Config.NameMaxLength)));
            Assert.That(View.Plate.GetPreferredValues(View.Plate.text).x, Is.LessThanOrEqualTo(View.Plate.rectTransform.rect.width));
        }

        [Test]
        public void EmptyName_BeginOff_TooltipSaysWhy()
        {
            View.Name.Field.text = "   ";
            Frame();
            Assert.That(View.Begin.interactable, Is.False);
            _stage.Hover(View.Begin);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(RosterRefusals.NoName));
            _stage.Leave(View.Begin);
            _stage.Click(View.Begin);
            Assert.That(Sent, Is.Empty);

            View.Name.Field.text = "  Zed ";
            Frame();
            _stage.Click(View.Begin);
            Assert.That(Sent.Single().Name.ToString(), Is.EqualTo("Zed"), "trimmed");
        }

        /// <summary>A double click begins one game; once it has begun Begin stays off, with nothing to say.</summary>
        [Test]
        public void Begin_SendsOnce_StaysOffOnceBegun()
        {
            // Closed, so the screen stays with a character that is nowhere yet.
            _stage.Sim.CloseLocation("hub");
            _stage.Click(View.Begin);
            _stage.Click(View.Begin);
            Frame();
            _stage.Click(View.Begin);
            Assert.That(Sent, Has.Count.EqualTo(1));
            Assert.That(View.Begin.interactable, Is.False, "held until a tick has run");

            Deliver();
            _stage.Sim.Tick();
            Frame();

            Assert.That(_stage.Roster.Snapshot.Value.CharacterCount, Is.EqualTo(1), "precondition: begun");
            Assert.That(_screen.IsOpen, Is.True, "precondition: still on its way");
            Assert.That(View.Begin.interactable, Is.False);
            Assert.That(View.Message.text, Is.Empty);
        }

        /// <summary>A refusal is said and everything stays as chosen; another order's reason is not the screen's.</summary>
        [Test]
        public void Refused_SaysWhy_KeepsEverything()
        {
            View.Name.Field.text = "Zed";
            Frame();
            _stage.Click(View.Begin);
            _stage.Rejections.Say(ShopRefusals.NoGold);
            _stage.Sim.Tick();
            Frame();
            Assert.That(View.Message.text, Is.Empty, "the shop's words");

            _stage.Click(View.Begin);
            _stage.Rejections.Say(RosterRefusals.UnknownLook);
            _stage.Sim.Tick();
            Frame();

            Assert.That(View.Message.text, Is.EqualTo(RosterRefusals.UnknownLook));
            Assert.That(View.Message.color, Is.EqualTo(_stage.Ui.Config.WarningColor));
            Assert.That(View.Name.Text, Is.EqualTo("Zed"));
            Assert.That(View.Begin.interactable, Is.True, "again");
        }

        [Test]
        public void Back_SavesAndLeaves()
        {
            _stage.Click(View.Back);

            Assert.That(_stage.Exit.SaveAndLeaves, Is.EqualTo(1));
            Assert.That(Sent, Is.Empty);
        }

        private ContentDefinitions StageShipped()
        {
            _stage.Dispose();
            _stage = null!;
            var content = new ShippedContent().Create();
            Stage(null, content);
            return content;
        }

        private void Stage(Pit.ContentAssets.ContentCatalog? catalog, ContentDefinitions content)
        {
            try
            {
                _stage = new GroupPanelStage(hasWindows: true, catalog: catalog, content: content);
                _screen = _stage.CreateNewGame();
                _stage.Load.Finish(true);
                Frame();
                Assert.That(_screen.IsOpen, Is.True, "precondition");
            }
            catch
            {
                // NUnit runs no TearDown after a SetUp that threw.
                TearDown();
                throw;
            }
        }

        /// <summary>Into the simulation, as the game's sender does.</summary>
        private void Deliver()
        {
            foreach (var start in Sent)
            {
                _stage.Sim.Queue(start);
            }

            Sent.Clear();
        }

        private void Frame()
        {
            _now += 0.1f;
            _stage.Clock.Observe(0f);
            _stage.Rejections.Sync();
            _stage.Refresh();
            _screen.Sync(_now);
        }
    }
}
