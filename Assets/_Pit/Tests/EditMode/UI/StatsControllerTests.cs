using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Stats;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.Tests.UI
{
    public sealed class StatsControllerTests
    {
        private GroupPanelStage _stage = null!;
        private Entity _hero;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void SetUp()
        {
            _stage = new GroupPanelStage(hasWindows: true);
            _hero = Sim.Hire("Bran", "warrior");
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void ShowsLevelXpHealthAndTableStats_Formatted()
        {
            Sim.SetLevel(_hero, 3);
            Sim.Tick();
            var stats = Sim.EntityManager.GetComponentData<FinalStats>(_hero).Value;
            stats.BasicCritChance = 55;
            stats.BasicCritPower = 200;
            Sim.EntityManager.SetComponentData(_hero, new FinalStats { Value = stats });
            var view = Open(_hero);

            Assert.That(view.Frame.Title.text, Is.EqualTo("Stats: Bran"));
            Assert.That(_stage.Roster.Snapshot.Value.TryFindCharacter(_hero, out var listed), Is.True);
            Assert.That(view.Level.text, Is.EqualTo("Level 3"));
            Assert.That(view.Class.text, Is.EqualTo("Warrior"));
            Assert.That(view.Xp.text, Is.EqualTo($"0/{listed.XpToNext}"));
            Assert.That(view.Health.text, Is.EqualTo("120/120"));
            Assert.That(view.HealthFill.fillAmount, Is.EqualTo(1f));
            Assert.That(view.XpFill.fillAmount, Is.Zero);

            var lines = _stage.Ui.Config.StatLines;
            Assert.That(view.Rows.Select(row => row.Name.text), Is.EqualTo(lines.Where(line => !line.IsInTooltipsOnly).Select(line => line.Name)), "in the table's order");
            Assert.That(ValueOf(view, StatType.MaxHp), Is.EqualTo("120"));
            Assert.That(ValueOf(view, StatType.Attack), Is.EqualTo("12"), "12 and 1% a level");
            Assert.That(ValueOf(view, StatType.AttackSpeed), Is.EqualTo("100%"));
            Assert.That(ValueOf(view, StatType.BasicCritChance), Is.EqualTo("5.5%"));
            Assert.That(ValueOf(view, StatType.BasicCritPower), Is.EqualTo("200%"));
            _stage.Hover(RowOf(view, StatType.Attack));
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo(lines.Single(line => line.Stat == StatType.Attack).Description));

            stats.Attack = PointReads.Hundredths(33);
            Sim.EntityManager.SetComponentData(_hero, new FinalStats { Value = stats });
            _stage.Refresh();
            Assert.That(ValueOf(view, StatType.Attack), Is.EqualTo("33"));
        }

        /// <summary>A new config under the open window: the tooltip has its numbers though no stat shown changed.</summary>
        [Test]
        public void BaseStatTooltip_RulesChanged_NewNumbers()
        {
            var view = Open(_hero);
            var rules = Sim.GetSingleton<StatRules>();
            rules.StrengthAttackPermille = 70;
            Sim.SetSingleton(rules);

            // As UiLoop does, every frame before the windows.
            _stage.Parts.Facts.Read();
            _stage.Refresh();
            _stage.Hover(RowOf(view, StatType.Strength));

            Assert.That(_stage.Tooltip.Description.text, Does.Contain("Physical attack 7%"));
        }

        /// <summary>
        /// The six base stats, first: the numbers the formulas use, gear and effects counted, each with a tooltip that says what a
        /// point gives.
        /// </summary>
        [Test]
        public void BaseStats_First_CountGearAndEffects_TooltipSaysWhatTheyGive()
        {
            _stage.Dispose();
            _stage = null!;
            var content = new TestContent().Create();
            content.Classes.Find(entry => entry.Key == "warrior").CharacterStats.Strength = 41;
            content.Items.Find(item => item.Key == "leather_cap").Modifiers.Add(new StatModifier { Stat = StatType.Strength, Flat = 4 });
            _stage = new GroupPanelStage(hasWindows: true, content: content);
            _hero = Sim.Hire("Bran", "warrior");
            var view = Open(_hero);
            Assert.That(view.Rows.Take(6).Select(row => (row.Name.text, row.Value.text)), Is.EqualTo(new[] { ("Strength", "41"), ("Dexterity", "30"), ("Vitality", "30"), ("Intelligence", "30"), ("Wisdom", "30"), ("Willpower", "30") }));

            Sim.Equip(_hero, "leather_cap", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet));
            Sim.Tick();
            _stage.Refresh();
            Assert.That(ValueOf(view, StatType.Strength), Is.EqualTo("45"), "an item's");

            Sim.EntityManager.GetBuffer<StatModifier>(_hero).Add(new StatModifier { Stat = StatType.Strength, Percent = 20, SourceEffectId = new ContentId("battle_cry_fx") });
            _stage.Refresh();
            Assert.That(ValueOf(view, StatType.Strength), Is.EqualTo("54"), "an effect's");

            foreach (var row in view.Rows.Take(6))
            {
                _stage.Hover(row);
                Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(row.Name.text));
                Assert.That(_stage.Tooltip.Description.text, Is.EqualTo(_stage.Parts.Facts.BaseStat(row.Stat)).And.Not.Empty);
                _stage.Leave(row);
            }
        }

        /// <summary>Two weapons slow the basic attack, so the shown speed has their percent in; one weapon's hasn't.</summary>
        [Test]
        public void AttackSpeed_OfAPair_AsItsBasicAttack()
        {
            var layout = default(EquipmentLayout);
            Sim.Equip(_hero, "rusty_sword", layout.SlotOf(EquipmentSlotKind.MainHand));
            Sim.Tick();
            var view = Open(_hero);
            Assert.That(ValueOf(view, StatType.AttackSpeed), Is.EqualTo("100%"), "one");

            Sim.Equip(_hero, "rusty_sword", layout.SlotOf(EquipmentSlotKind.OffHand));
            Sim.Tick();
            _stage.Refresh();

            Assert.That(Sim.EntityManager.GetComponentData<FinalStats>(_hero).Value.AttackSpeed, Is.EqualTo(100), "precondition: the final one leaves it out");
            Assert.That(ValueOf(view, StatType.AttackSpeed), Is.EqualTo("80%"));
        }

        /// <summary>A line for tooltips only has no row (Plan 06 M7), and the rows after it keep their own stats.</summary>
        [Test]
        public void StatsWindow_NoRowForTooltipsOnlyStats()
        {
            var lines = _stage.Ui.Config.StatLines;
            var hidden = lines.Where(line => line.IsInTooltipsOnly).ToArray();
            Assert.That(hidden.Select(line => line.Stat), Is.EquivalentTo(new[] { StatType.DamageDealt, StatType.Resistance, StatType.ShotMagic, StatType.HpRegen, StatType.ManaRegen, StatType.ShotRange }), "precondition: shipped so");
            _stage.Ui.Config.StatLines = lines.OrderBy(line => !line.IsInTooltipsOnly).ToArray();

            var view = Open(_hero);

            Assert.That(view.Rows.Select(row => row.Name.text), Has.None.Matches<string>(name => hidden.Any(line => line.Name == name)));
            Assert.That(view.Rows, Has.Count.EqualTo(lines.Length - hidden.Length));
            var stats = Sim.EntityManager.GetComponentData<FinalStats>(_hero).Value;
            Assert.That(ValueOf(view, StatType.MaxHp), Is.EqualTo(PointReads.WholePoints(stats.MaxHp).ToString()));
            Assert.That(ValueOf(view, StatType.AttackSpeed), Is.EqualTo($"{stats.AttackSpeed}%"));
        }

        [Test]
        public void HealSlider_SendsNewestOncePerTick_HoldsThumb()
        {
            var view = Open(_hero);
            var sent = _stage.CharacterOrders.HealThresholds;
            Assert.That((view.Heal.minValue, view.Heal.maxValue, view.Heal.value), Is.EqualTo((0f, 100f, 50f)));
            Assert.That(view.Heal.Readout.text, Is.EqualTo("50%"));
            Assert.That(sent, Is.Empty, "shown, not asked for");

            view.Heal.value = 62f;
            Assert.That(view.Heal.value, Is.EqualTo(60f), "in steps");
            view.Heal.value = 71f;
            Assert.That(view.Heal.Readout.text, Is.EqualTo("70%"));
            _stage.Refresh();
            Assert.That(sent, Is.EqualTo(new[] { (_hero, 70) }), "the newest");
            Assert.That(view.Heal.value, Is.EqualTo(70f), "held: the world shows 50 yet");

            view.Heal.value = 80f;
            _stage.Refresh();
            Assert.That(sent, Has.Count.EqualTo(1), "once a tick");
            Assert.That(view.Heal.value, Is.EqualTo(80f));
            Sim.SetHealThreshold(_hero, 70);
            _stage.Refresh();
            Assert.That(sent, Is.EqualTo(new[] { (_hero, 70), (_hero, 80) }));
            Assert.That(view.Heal.value, Is.EqualTo(80f), "held");
            Sim.SetHealThreshold(_hero, 80);
            _stage.Refresh();
            Assert.That(view.Heal.value, Is.EqualTo(80f));

            // Then it follows the world, also to a value between two steps.
            Sim.SetHealThreshold(_hero, 33);
            _stage.Refresh();
            Assert.That(view.Heal.value, Is.EqualTo(33f));
            Assert.That(view.Heal.Readout.text, Is.EqualTo("33%"));
            Assert.That(sent, Has.Count.EqualTo(2));
            Assert.That(_stage.CharacterOrders.SearchRadii, Is.Empty);
        }

        /// <summary>
        /// Checked while the basic attack is used between the skills. A click asks for the other state, shown at once, and
        /// takes no second one before a tick; then the box follows the world.
        /// </summary>
        [Test]
        public void BasicAttackBox_ShowsAndSends()
        {
            var holding = Sim.Hire("Ada", "warrior");
            Sim.SetBasicAttackUse(holding, true);
            var view = Open(_hero);
            var sent = _stage.CharacterOrders.BasicAttackUses;
            Assert.That(view.BasicAttackName.text, Is.EqualTo("Basic attack between skills"));
            AssertBox(view.BasicAttack, true);
            _stage.Hover(view.BasicAttack);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Basic attack between skills"));
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("On autobattle, attacks with the weapon while looped skills that deal damage cool down. Off: waits for them at their range. Attacks anyway when none of them can be used."));
            Assert.That(sent, Is.Empty);

            _stage.Click(view.BasicAttack);
            _stage.Click(view.BasicAttack);
            Assert.That(sent, Is.EqualTo(new[] { (_hero, true) }), "one a tick");
            AssertBox(view.BasicAttack, false);
            _stage.Refresh();
            AssertBox(view.BasicAttack, false);

            Sim.SetBasicAttackUse(_hero, true);
            _stage.Refresh();
            AssertBox(view.BasicAttack, false);
            _stage.Click(view.BasicAttack);
            Assert.That(sent, Is.EqualTo(new[] { (_hero, true), (_hero, false) }));
            AssertBox(view.BasicAttack, true);

            // Nothing carried the order out: the box shows the world again.
            Sim.Tick();
            _stage.Refresh();
            AssertBox(view.BasicAttack, false);

            Sim.SetBasicAttackUse(_hero, false);
            _stage.Windows.TryCloseFocused();
            var reopened = Open(holding);
            Assert.That(reopened, Is.SameAs(view), "precondition: the pooled view");
            AssertBox(reopened.BasicAttack, false);
            _stage.Click(reopened.BasicAttack);
            Assert.That(sent.Last(), Is.EqualTo((holding, false)));
            Assert.That(sent, Has.Count.EqualTo(3), "the closed window's click is gone");
        }

        /// <summary>The same for the auto-attack, a box and an order of its own.</summary>
        [Test]
        public void AutoAttackBox_ShowsAndSends()
        {
            var peaceful = Sim.Hire("Ada", "warrior");
            Sim.SetAutoAttack(peaceful, false);
            var view = Open(_hero);
            var sent = _stage.CharacterOrders.AutoAttacks;
            Assert.That(view.AutoAttackName.text, Is.EqualTo("Auto-attack without autobattle"));
            AssertBox(view.AutoAttack, true);
            _stage.Hover(view.AutoAttack);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Auto-attack without autobattle"));
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("Without autobattle and with no order, walks up to enemies nearby and attacks them with the weapon. After a move order holds its place until an attack order or a skill; there, and beside an ally it follows, attacks only those in reach. Off: doesn't attack by itself."));
            Assert.That(sent, Is.Empty);

            _stage.Click(view.AutoAttack);
            _stage.Click(view.AutoAttack);
            Assert.That(sent, Is.EqualTo(new[] { (_hero, false) }), "one a tick");
            AssertBox(view.AutoAttack, false);
            AssertBox(view.BasicAttack, true);
            _stage.Refresh();
            AssertBox(view.AutoAttack, false);

            // Nothing carried the order out: the box shows the world again, and then what the world was told.
            Sim.Tick();
            _stage.Refresh();
            AssertBox(view.AutoAttack, true);
            Sim.SetAutoAttack(_hero, false);
            _stage.Refresh();
            AssertBox(view.AutoAttack, false);
            Assert.That(_stage.CharacterOrders.BasicAttackUses, Is.Empty);

            Sim.SetAutoAttack(_hero, true);
            _stage.Windows.TryCloseFocused();
            var reopened = Open(peaceful);
            Assert.That(reopened, Is.SameAs(view), "precondition: the pooled view");
            AssertBox(reopened.AutoAttack, false);
            _stage.Click(reopened.AutoAttack);
            Assert.That(sent, Is.EqualTo(new[] { (_hero, false), (peaceful, true) }), "the closed window's click is gone");
        }

        /// <summary>Each box waits only for its own order.</summary>
        [Test]
        public void BothBoxes_ClickedInOneTick_BothSent()
        {
            var view = Open(_hero);

            _stage.Click(view.BasicAttack);
            _stage.Click(view.AutoAttack);

            Assert.That(_stage.CharacterOrders.BasicAttackUses, Is.EqualTo(new[] { (_hero, true) }));
            Assert.That(_stage.CharacterOrders.AutoAttacks, Is.EqualTo(new[] { (_hero, false) }));
            AssertBox(view.BasicAttack, false);
            AssertBox(view.AutoAttack, false);
        }

        /// <summary>"Mana restore at", beside the heal threshold's: a slider and an order of its own.</summary>
        [Test]
        public void Slider_SendsManaThreshold()
        {
            var view = Open(_hero);
            var sent = _stage.CharacterOrders.ManaThresholds;
            Assert.That(view.ManaName.text, Is.EqualTo("Mana restore at"));
            Assert.That((view.Mana.minValue, view.Mana.maxValue, view.Mana.value), Is.EqualTo((0f, 100f, 30f)));
            Assert.That(view.Mana.Readout.text, Is.EqualTo("30%"));
            Assert.That(sent, Is.Empty, "shown, not asked for");

            view.Mana.value = 42f;
            Assert.That(view.Mana.value, Is.EqualTo(40f), "in the heal threshold's steps");
            _stage.Refresh();
            Assert.That(sent, Is.EqualTo(new[] { (_hero, 40) }));
            Assert.That(view.Mana.value, Is.EqualTo(40f), "held: the world shows 30 yet");
            Assert.That(_stage.CharacterOrders.HealThresholds, Is.Empty);
            Assert.That(view.Heal.value, Is.EqualTo(50f));

            Sim.SetManaThreshold(_hero, 40);
            _stage.Refresh();
            Assert.That(view.Mana.value, Is.EqualTo(40f));
            Sim.SetManaThreshold(_hero, 15);
            _stage.Refresh();
            Assert.That((view.Mana.value, view.Mana.Readout.text), Is.EqualTo((15f, "15%")), "then it follows the world");
            Assert.That(sent, Has.Count.EqualTo(1));
        }

        /// <summary>The tick after the order didn't take it.</summary>
        [Test]
        public void SliderValueNotTaken_ThumbGoesBack()
        {
            var view = Open(_hero);
            view.Heal.value = 80f;
            _stage.Refresh();

            Sim.Tick();
            _stage.Refresh();

            Assert.That(view.Heal.value, Is.EqualTo(50f));
        }

        [Test]
        public void SearchSlider_RangeFromConfig()
        {
            var rules = Sim.GetSingleton<DecisionRules>();
            rules.MinSearchRadius = 4f;
            rules.MaxSearchRadius = 12f;
            Sim.SetSingleton(rules);
            Sim.EntityManager.SetComponentData(_hero, new SearchRadius { Value = 6f });

            var view = Open(_hero);
            Assert.That((view.Search.minValue, view.Search.maxValue, view.Search.value), Is.EqualTo((4f, 12f, 6f)));
            Assert.That(view.Search.Readout.text, Is.EqualTo("6.0"));
            Assert.That(_stage.CharacterOrders.SearchRadii, Is.Empty);

            view.Search.value = 7.26f;
            Assert.That(view.Search.Readout.text, Is.EqualTo("7.3"));
            _stage.Refresh();
            var (character, radius) = _stage.CharacterOrders.SearchRadii.Single();
            Assert.That(character, Is.EqualTo(_hero));
            Assert.That(radius, Is.EqualTo(7.3f).Within(0.0001f), "what it says");
            view.Search.value = 99f;
            Assert.That(view.Search.Readout.text, Is.EqualTo("12.0"));
        }

        [Test]
        public void CharacterDiedWhileOpen_SettingsStillWork()
        {
            Sim.SendGroup(Sim.CreateGroup(_hero, Sim.Hire("Mira", "warrior")), "arena");
            var view = Open(_hero);

            Sim.RequestDamage(_hero, 100000);
            Sim.Tick();
            _stage.Refresh();
            Assert.That(_stage.Windows.IsOpen(WindowId.Stats, _hero), Is.True);
            Assert.That(view.Health.text, Does.StartWith("0/"));
            Assert.That(view.HealthFill.fillAmount, Is.Zero);

            view.Heal.value = 20f;
            view.Search.value = 30f;
            _stage.Click(view.AutoAttack);
            _stage.Refresh();
            Assert.That(view.Heal.interactable && view.Search.interactable, Is.True);
            Assert.That(_stage.CharacterOrders.HealThresholds, Is.EqualTo(new[] { (_hero, 20) }));
            Assert.That(_stage.CharacterOrders.SearchRadii, Is.EqualTo(new[] { (_hero, 30f) }));
            Assert.That(_stage.CharacterOrders.AutoAttacks, Is.EqualTo(new[] { (_hero, false) }));
            // And the simulation takes it.
            Sim.SetHealThreshold(_hero, 20);
            Sim.SetSearchRadius(_hero, 30f);
            Sim.SetAutoAttack(_hero, false);
            Assert.That(Sim.EntityManager.GetComponentData<HealThreshold>(_hero).Percent, Is.EqualTo(20));
            Assert.That(Sim.EntityManager.GetComponentData<SearchRadius>(_hero).Value, Is.EqualTo(30f));
            Assert.That(Sim.EntityManager.GetComponentData<AutoAttack>(_hero).IsOn, Is.False);
        }

        [Test]
        public void CharacterGone_WindowCloses()
        {
            Open(_hero);

            Sim.EntityManager.DestroyEntity(_hero);
            _stage.Refresh();

            Assert.That(_stage.Windows.IsOpen(WindowId.Stats, _hero), Is.False);
        }

        /// <summary>The pooled view shows another's numbers and sliders, though both readers are at their first version; its sliders speak for it only.</summary>
        [Test]
        public void Reopen_ForAnotherCharacter_ShowsOnlyItsData()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.SetLevel(_hero, 3);
            Sim.SetHealThreshold(_hero, 30);
            Sim.SetManaThreshold(_hero, 60);
            var hers = Open(_hero);
            Assert.That((hers.Heal.value, hers.Mana.value), Is.EqualTo((30f, 60f)), "precondition");
            _stage.Windows.TryCloseFocused();

            var others = Open(other);

            Assert.That(others, Is.SameAs(hers), "the pooled view");
            Assert.That(others.Frame.Title.text, Is.EqualTo("Stats: Mira"));
            Assert.That(others.Level.text, Is.EqualTo("Level 1"));
            Assert.That((others.Heal.value, others.Mana.value), Is.EqualTo((50f, 30f)));
            Assert.That(others.Heal.Readout.text, Is.EqualTo("50%"));
            others.Heal.value = 70f;
            others.Mana.value = 20f;
            _stage.Refresh();
            Assert.That(_stage.CharacterOrders.HealThresholds, Is.EqualTo(new[] { (other, 70) }));
            Assert.That(_stage.CharacterOrders.ManaThresholds, Is.EqualTo(new[] { (other, 20) }));
        }

        [Test]
        public void Reopen_StatsRowsAndPortraitLayersNotDoubled()
        {
            var hers = Open(_hero);
            int children = hers.Template.transform.parent.childCount;
            _stage.Windows.TryCloseFocused();

            var again = Open(_hero);

            Assert.That(again, Is.SameAs(hers));
            Assert.That(again.Rows, Has.Count.EqualTo(_stage.Ui.Config.StatLines.Count(line => !line.IsInTooltipsOnly)));
            Assert.That(again.Template.transform.parent.childCount, Is.EqualTo(children));
        }

        private StatsView Open(Entity character)
        {
            return _stage.Open<StatsView>(WindowId.Stats, character);
        }

        private void AssertBox(CheckBox box, bool isChecked)
        {
            Assert.That((box.IsOn, box.image.sprite.name), Is.EqualTo((isChecked, isChecked ? "checkbox_on" : "checkbox")));
            var looks = box.spriteState;
            string name = box.image.sprite.name;
            Assert.That((looks.highlightedSprite.name, looks.pressedSprite.name, looks.disabledSprite.name), Is.EqualTo((name + "_hover", name + "_hover", name + "_disabled")));
        }

        private string ValueOf(StatsView view, StatType stat)
        {
            int index = _stage.Ui.Config.StatLines.Where(line => !line.IsInTooltipsOnly).ToList().FindIndex(line => line.Stat == stat);
            return view.Rows[index].Value.text;
        }

        private StatRowView RowOf(StatsView view, StatType stat)
        {
            return view.Rows.Single(row => row.Stat == stat);
        }
    }
}
