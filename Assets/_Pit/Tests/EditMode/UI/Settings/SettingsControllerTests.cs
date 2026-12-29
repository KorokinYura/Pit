using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Presentation.Settings;
using Pit.Save;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Settings;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Settings
{
    /// <summary>
    /// What the player does in the shipped settings window (decisions 60 to 63) and what it changes: the stage's settings,
    /// saved through a store that writes no file, and an exit that quits nothing. The screen is the built game's.
    /// </summary>
    public sealed class SettingsControllerTests
    {
        private GroupPanelStage _stage = null!;

        private SettingsCatalog Catalog => _stage.Catalog;

        [SetUp]
        public void SetUp()
        {
            _stage = new GroupPanelStage(hasWindows: true);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        /// <summary>Display at first; then the category last shown, kept while the window is closed.</summary>
        [Test]
        public void Opens_OnLastCategory_DisplayFirst()
        {
            Assert.That(Catalog.Categories.Select(category => category.Name), Is.EqualTo(new[] { "Display", "Screen", "Game", "Weather" }));
            var view = Open();
            Assert.That(view.Shown, Is.EqualTo(0));
            Assert.That(view.Title.text, Is.EqualTo("Display"));
            Assert.That(view.Categories.Select(row => row.IsChosen), Is.EqualTo(new[] { true, false, false, false }));

            view.Categories[2].onClick.Invoke();
            _stage.Refresh();
            Assert.That((view.Shown, view.Title.text, _stage.Page.Category), Is.EqualTo((2, "Game", 2)));
            Assert.That(view.Categories.Select(row => row.IsChosen), Is.EqualTo(new[] { false, false, true, false }));
            _stage.Windows.TryCloseFocused();
            _stage.Refresh();

            view = Open();
            Assert.That((view.Shown, view.Title.text), Is.EqualTo((2, "Game")), "the category last shown");
            Assert.That(view.Categories.Select(row => row.IsChosen), Is.EqualTo(new[] { false, false, true, false }));
            Assert.That(_stage.SettingsStore.Saved, Is.Empty, "choosing a category changes no setting");
        }

        /// <summary>Review Focus 1: every value of every line, written through the settings file and read back, is what the line shows.</summary>
        [Test]
        public void SettingsCatalog_EveryLine_RoundTripsThroughFile()
        {
            string directory = Path.Combine(Path.GetTempPath(), "pit-settings-window-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                string path = Path.Combine(directory, "settings.json");
                var defaults = new SettingsDefaults(TestSettings.Make());
                var lines = Catalog.Categories.SelectMany(category => category.Sections).SelectMany(section => section.Lines).ToList();
                Assert.That(lines.Count(line => line.Kind != SettingsLineKind.Note), Is.EqualTo(11), "five switches, four choices, two steppers");
                for (int index = 0; index < lines.Count; index++)
                {
                    var kind = lines[index].Kind;
                    int values = kind == SettingsLineKind.Switch ? 2 : kind == SettingsLineKind.Note ? 0 : lines[index].Options.Count;
                    for (int value = 0; value < values; value++)
                    {
                        var written = TestSettings.Make();
                        LineAt(new SettingsCatalog(written, defaults, _stage.Screen), index).Set(value);
                        new SettingsStore(path, new AtomicFile()).Save(written);

                        var read = TestSettings.Make();
                        new SettingsStore(path, new AtomicFile()).Load(read);

                        Assert.That(LineAt(new SettingsCatalog(read, defaults, _stage.Screen), index).Get(), Is.EqualTo(value), $"{lines[index].Label}: {value}");
                    }
                }
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>Review Focus 1: a click writes the setting the game reads, at once, and saves the settings once.</summary>
        [Test]
        public void ChangeApplies_SameFrame_SavedOnce()
        {
            var view = Open();
            var damage = Line(view, "Damage numbers");

            damage.Switch!.onClick.Invoke();
            Assert.That(_stage.Settings.ShowDamageNumbers, Is.False, "before the next frame");
            Assert.That(_stage.SettingsStore.Saved, Has.Count.EqualTo(1));
            Assert.That(_stage.SettingsStore.Saved[0].ShowDamageNumbers, Is.False);

            Line(view, "Path display").Choices[0].onClick.Invoke();
            Assert.That(_stage.Settings.Paths, Is.EqualTo(PathDisplay.Off));
            Assert.That(_stage.SettingsStore.Saved, Has.Count.EqualTo(2));
            Assert.That((_stage.SettingsStore.Saved[1].Paths, _stage.SettingsStore.Saved[1].ShowDamageNumbers), Is.EqualTo((PathDisplay.Off, false)));

            view.Categories[1].onClick.Invoke();
            _stage.Refresh();
            Line(view, "Window mode").Choices[1].onClick.Invoke();
            Assert.That(_stage.Settings.Window, Is.EqualTo(WindowMode.Windowed));
            view.Categories[2].onClick.Invoke();
            _stage.Refresh();
            Line(view, "Autosave").Left!.onClick.Invoke();
            Assert.That(_stage.Settings.AutosaveMinutes, Is.EqualTo(2));
            Assert.That(_stage.SettingsStore.Saved, Has.Count.EqualTo(4), "once a change");
        }

        /// <summary>Every default is the default-built settings' value, whatever the shipped field initializers say.</summary>
        [Test]
        public void Defaults_FromDefaultBuiltSettings_NoLiterals()
        {
            var built = TestSettings.Make();
            built.ShowDamageNumbers = false;
            built.ShowHealNumbers = false;
            built.ShowRegenNumbers = true;
            built.ShakeOnCrit = true;
            built.Paths = PathDisplay.All;
            built.HealthBars = HealthBarDisplay.Always;
            built.ShowHelmets = false;
            built.Wind = WindChoice.Strong;
            built.Window = WindowMode.Windowed;
            built.Statistics = StatisticsDisplay.Details;
            built.AutosaveMinutes = 0;
            var catalog = new SettingsCatalog(TestSettings.Make(), new SettingsDefaults(built), _stage.Screen);
            var lines = catalog.Categories.SelectMany(category => category.Sections).SelectMany(section => section.Lines).Where(line => line.Kind != SettingsLineKind.Note);

            Assert.That(lines.Select(line => (line.Label, line.Default)), Is.EqualTo(new[]
            {
                ("Damage numbers", 0), ("Heal numbers", 0), ("Regeneration numbers", 1), ("Screen shake", 1), ("Path display", 2), ("Health bars", 1), ("Helmets", 0), ("Window mode", 1), ("Statistics", 2), ("Autosave", 3), ("Wind", 3),
            }));
            Assert.That(catalog.Categories.Select(category => category.IsDefault), Has.All.False, "the live settings are the shipped ones");
        }

        /// <summary>A switch is a checkbox whose label is part of it: a click on the label toggles it; hover and the off look follow its state.</summary>
        [Test]
        public void Switch_LabelClickToggles_HoverAndOffLookInBothStates()
        {
            var view = Open();
            var line = Line(view, "Damage numbers");
            var box = line.Switch!;
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(line.Label.gameObject), Is.SameAs(box.gameObject), "the label is the switch's");
            Assert.That(box.navigation.mode, Is.EqualTo(UnityEngine.UI.Navigation.Mode.None));
            AssertLook(box, true);

            ExecuteEvents.ExecuteHierarchy(line.Label.gameObject, new PointerEventData(null), ExecuteEvents.pointerClickHandler);
            _stage.Refresh();
            Assert.That(_stage.Settings.ShowDamageNumbers, Is.False);
            AssertLook(box, false);

            ExecuteEvents.ExecuteHierarchy(box.gameObject, new PointerEventData(null), ExecuteEvents.pointerClickHandler);
            _stage.Refresh();
            Assert.That(_stage.Settings.ShowDamageNumbers, Is.True, "a click on an on switch does something");
            AssertLook(box, true);
            Assert.That(_stage.SettingsStore.Saved, Has.Count.EqualTo(2));

            box.interactable = false;
            Assert.That(box.spriteState.disabledSprite.name, Is.EqualTo("checkbox_on_disabled"));
            _stage.Hover(line.Tip);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Damage numbers"));
            Assert.That(_stage.Tooltip.Description.text, Is.Not.Empty);
        }

        /// <summary>Path display's buttons Off, Selected, All; one chosen, in the chosen color; a click on it saves nothing.</summary>
        [Test]
        public void Choice_OneChosen_ClickChosenDoesNothing_OrderOffSelectedAll()
        {
            var view = Open();
            var line = Line(view, "Path display");
            Assert.That(line.ChoiceLabels.Where(label => label.gameObject.activeInHierarchy).Select(label => label.text), Is.EqualTo(new[] { "Off", "Selected", "All" }));
            Assert.That(line.Choices.Select(choice => choice.IsChosen), Is.EqualTo(new[] { false, true, false }), "Selected by default");
            Assert.That(line.ChoiceLabels[1].color, Is.EqualTo(_stage.Ui.Config.ChosenColor));
            Assert.That(line.ChoiceLabels[0].color, Is.EqualTo(_stage.Ui.Config.TextColor));

            line.Choices[1].onClick.Invoke();
            _stage.Refresh();
            Assert.That(_stage.SettingsStore.Saved, Is.Empty, "the chosen one does nothing");

            line.Choices[2].onClick.Invoke();
            _stage.Refresh();
            Assert.That(_stage.Settings.Paths, Is.EqualTo(PathDisplay.All));
            Assert.That(line.Choices.Select(choice => choice.IsChosen), Is.EqualTo(new[] { false, false, true }));
            Assert.That(line.ChoiceLabels[2].color, Is.EqualTo(_stage.Ui.Config.ChosenColor));
            Assert.That(line.ChoiceLabels[1].color, Is.EqualTo(_stage.Ui.Config.TextColor));
            Assert.That(_stage.SettingsStore.Saved, Has.Count.EqualTo(1));
        }

        /// <summary>Health bars' buttons Wounded, Always, On Alt, under the section Field, each with its whole label.</summary>
        [Test]
        public void HealthBars_InField_WoundedAlwaysOnAlt_LabelsFit()
        {
            var field = Catalog.Categories[0].Sections.SingleOrDefault(section => section.Title == "Field");
            Assert.That(field, Is.Not.Null, "Display's section");
            var view = Open();
            var line = Line(view, "Health bars");
            Assert.That(field!.Lines, Has.Member(line.Line));
            Assert.That(line.ChoiceLabels.Select(label => label.text), Is.EqualTo(new[] { "Wounded", "Always", "On Alt" }));
            Assert.That(line.Choices.Select(choice => choice.IsChosen), Is.EqualTo(new[] { true, false, false }), "Wounded by default");
            foreach (var label in line.ChoiceLabels.Append(line.Label))
            {
                Assert.That(label.GetPreferredValues(label.text).x, Is.LessThanOrEqualTo(label.rectTransform.rect.width), label.text);
            }

            foreach (var (button, value) in new[] { (2, HealthBarDisplay.KeyOnly), (1, HealthBarDisplay.Always), (0, HealthBarDisplay.Wounded) })
            {
                line.Choices[button].onClick.Invoke();
                _stage.Refresh();
                Assert.That(_stage.Settings.HealthBars, Is.EqualTo(value));
            }

            Assert.That(_stage.SettingsStore.Saved.Select(saved => saved.HealthBars), Is.EqualTo(new[] { HealthBarDisplay.KeyOnly, HealthBarDisplay.Always, HealthBarDisplay.Wounded }));
        }

        /// <summary>The helmets' switch, in Display's last section, on by default, its tooltip saying what off does.</summary>
        [Test]
        public void Helmets_InCharacters_OnByDefault_SwitchSaved()
        {
            var characters = Catalog.Categories[0].Sections.Last();
            Assert.That(characters.Title, Is.EqualTo("Characters"));
            var view = Open();
            var line = Line(view, "Helmets");
            Assert.That(characters.Lines, Is.EqualTo(new[] { line.Line }));
            AssertLook(line.Switch!, true);
            _stage.Hover(line.Tip);
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("Helmets and hoods drawn on your characters. Off shows their hair; the helmet still protects."));

            line.Switch!.onClick.Invoke();
            _stage.Refresh();

            Assert.That(_stage.Settings.ShowHelmets, Is.False);
            AssertLook(line.Switch, false);
            Assert.That(_stage.SettingsStore.Saved.Select(saved => saved.ShowHelmets), Is.EqualTo(new[] { false }));
        }

        /// <summary>Under the window mode: Off, FPS, Details, Off by default, each saved at once, and Reset puts Off back.</summary>
        [Test]
        public void Statistics_InScreen_OffFpsDetails_SavedAndReset()
        {
            Assert.That(Catalog.Categories[1].Sections.Select(section => section.Title), Is.EqualTo(new[] { "Window", "Performance" }));
            var view = Open();
            view.Categories[1].onClick.Invoke();
            _stage.Refresh();
            var line = Line(view, "Statistics");
            Assert.That(line.ChoiceLabels.Select(label => label.text), Is.EqualTo(new[] { "Off", "FPS", "Details" }));
            Assert.That(line.Choices.Select(choice => choice.IsChosen), Is.EqualTo(new[] { true, false, false }), "Off by default");
            Assert.That(view.Reset.interactable, Is.False);
            foreach (var label in line.ChoiceLabels.Append(line.Label))
            {
                Assert.That(label.GetPreferredValues(label.text).x, Is.LessThanOrEqualTo(label.rectTransform.rect.width), label.text);
            }

            _stage.Hover(line.Tip);
            Assert.That(_stage.Tooltip.Description.text, Does.StartWith("In the top right corner"));

            line.Choices[1].onClick.Invoke();
            Assert.That(_stage.Settings.Statistics, Is.EqualTo(StatisticsDisplay.Fps), "before the next frame");
            _stage.Refresh();
            line.Choices[2].onClick.Invoke();
            _stage.Refresh();
            view.Reset.onClick.Invoke();
            _stage.Refresh();

            Assert.That(_stage.SettingsStore.Saved.Select(saved => saved.Statistics), Is.EqualTo(new[] { StatisticsDisplay.Fps, StatisticsDisplay.Details, StatisticsDisplay.Off }));
            Assert.That(line.Choices.Select(choice => choice.IsChosen), Is.EqualTo(new[] { true, false, false }));
            Assert.That(view.Reset.interactable, Is.False);
        }

        /// <summary>The autosave stepper goes over the choices then Off, both ways round.</summary>
        [Test]
        public void Stepper_WrapsOverChoices_OffLast()
        {
            var view = Open();
            view.Categories[2].onClick.Invoke();
            _stage.Refresh();
            var line = Line(view, "Autosave");
            Assert.That(line.Line.Options, Is.EqualTo(new[] { "Every 1 min", "Every 2 min", "Every 5 min", "Off" }));
            Assert.That(line.Value!.text, Is.EqualTo("Every 5 min"));

            var steps = new (bool IsRight, int Minutes, string Shown)[]
            {
                (true, 0, "Off"), (true, 1, "Every 1 min"), (false, 0, "Off"), (false, 5, "Every 5 min"), (false, 2, "Every 2 min"),
            };
            foreach (var (isRight, minutes, shown) in steps)
            {
                (isRight ? line.Right! : line.Left!).onClick.Invoke();
                _stage.Refresh();
                Assert.That((_stage.Settings.AutosaveMinutes, line.Value.text), Is.EqualTo((minutes, shown)));
            }

            Assert.That(_stage.SettingsStore.Saved, Has.Count.EqualTo(steps.Length));
            Assert.That(view.LinesOf(2).Single(other => other.Line.Kind == SettingsLineKind.Note).Label.text, Is.EqualTo("The game also saves when you leave it."));
        }

        /// <summary>The test tab: the wind's four values, Changing first and by default, and a note that says what the tab is for.</summary>
        [Test]
        public void Weather_WindStepsOverItsFourValues_NoteSaysItIsForTesting()
        {
            var view = Open();
            view.Categories[3].onClick.Invoke();
            _stage.Refresh();
            var lines = view.LinesOf(3);
            Assert.That(Catalog.Categories[3].Sections.Select(section => section.Title), Is.EqualTo(new[] { "Wind" }));
            Assert.That(lines.Select(shown => shown.Line.Kind), Is.EqualTo(new[] { SettingsLineKind.Stepper, SettingsLineKind.Note }));
            Assert.That(lines[1].Label.text, Is.EqualTo("This tab is for testing the weather."));
            var line = Line(view, "Wind");
            Assert.That(line.Value!.text, Is.EqualTo("Changing"));
            Assert.That(view.Reset.interactable, Is.False, "the default");
            _stage.Hover(line.Tip);
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("How the wind sways the trees, bushes and grass. Changing: light, with strong spells now and then. Calm: no wind. Light and Strong: always so."));

            foreach (var (value, shown) in new[] { (WindChoice.Calm, "Calm"), (WindChoice.Light, "Light"), (WindChoice.Strong, "Strong"), (WindChoice.Changing, "Changing") })
            {
                line.Right!.onClick.Invoke();
                Assert.That(_stage.Settings.Wind, Is.EqualTo(value), "before the next frame");
                _stage.Refresh();
                Assert.That(line.Value.text, Is.EqualTo(shown));
            }

            Assert.That(_stage.SettingsStore.Saved.Select(saved => saved.Wind), Is.EqualTo(new[] { WindChoice.Calm, WindChoice.Light, WindChoice.Strong, WindChoice.Changing }));
        }

        [Test]
        public void Reset_WindChanging()
        {
            var view = Open();
            view.Categories[3].onClick.Invoke();
            _stage.Refresh();
            var line = Line(view, "Wind");
            // Back from the first value to the last.
            line.Left!.onClick.Invoke();
            _stage.Refresh();
            Assert.That((_stage.Settings.Wind, line.Value!.text), Is.EqualTo((WindChoice.Strong, "Strong")));
            Assert.That(view.Reset.interactable, Is.True);

            view.Reset.onClick.Invoke();
            _stage.Refresh();

            Assert.That((_stage.Settings.Wind, line.Value.text), Is.EqualTo((WindChoice.Changing, "Changing")));
            Assert.That(_stage.SettingsStore.Saved.Select(saved => saved.Wind), Is.EqualTo(new[] { WindChoice.Strong, WindChoice.Changing }), "the change and the reset");
            Assert.That(view.Reset.interactable, Is.False);
        }

        /// <summary>In the Unity editor the window mode is off, drawn dim, and its tooltip says why.</summary>
        [Test]
        public void WindowMode_OffInEditor_TooltipSaysWhy()
        {
            var built = Line(Open(), "Damage numbers").Line;
            Assert.That(built.IsEnabled, Is.True);
            var editor = new FakeScreen(FullScreenMode.FullScreenWindow, isEditor: true);
            var catalog = new SettingsCatalog(_stage.Settings, new SettingsDefaults(TestSettings.Make()), editor);
            var mode = catalog.Categories[1].Sections[0].Lines[0];
            Assert.That((mode.Label, mode.IsEnabled, mode.Tooltip), Is.EqualTo(("Window mode", false, "Only in the built game.")));
            Assert.That(new SettingsCatalog(_stage.Settings, new SettingsDefaults(TestSettings.Make()), _stage.Screen).Categories[1].Sections[0].Lines[0].IsEnabled, Is.True, "in the built game");

            _stage.Windows.TryCloseFocused();
            var factory = new SettingsWindowFactory(catalog, new SettingsPage { Category = 1 }, _stage.Settings, _stage.SettingsStore, _stage.Exit, _stage.Load, _stage.Roster, _stage.Ui.Config, _stage.Tooltip);
            using var windows = _stage.Ui.CreateStack(factory);
            windows.Open(WindowId.Settings);
            windows.Refresh(1f);
            var view = _stage.Ui.Canvas.GetComponentsInChildren<SettingsView>().Single();
            var line = Line(view, "Window mode");
            Assert.That(line.Choices.Take(2).Select(choice => choice.interactable), Has.All.False);
            Assert.That(line.Label.color, Is.EqualTo(_stage.Ui.Config.DisabledTextColor));
            line.Choices[1].onClick.Invoke();
            Assert.That(_stage.Settings.Window, Is.EqualTo(WindowMode.Fullscreen), "an off line changes nothing");
            _stage.Hover(line.Tip);
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("Only in the built game."));
        }

        /// <summary>Reset to defaults puts back the open category only, saves once, and is off while it already has its defaults.</summary>
        [Test]
        public void ResetToDefaults_OnlyOpenCategory_OffWhenAlreadyDefault()
        {
            var view = Open();
            Assert.That(view.Reset.interactable, Is.False, "the defaults already");
            Line(view, "Damage numbers").Switch!.onClick.Invoke();
            Line(view, "Path display").Choices[2].onClick.Invoke();
            view.Categories[2].onClick.Invoke();
            _stage.Refresh();
            Line(view, "Autosave").Right!.onClick.Invoke();
            _stage.Refresh();
            Assert.That(view.Reset.interactable, Is.True);
            view.Categories[0].onClick.Invoke();
            _stage.Refresh();
            Assert.That(view.Reset.interactable, Is.True);
            Assert.That(view.Reset.Label.text, Is.EqualTo("Reset to defaults"));

            view.Reset.onClick.Invoke();
            Assert.That((_stage.Settings.ShowDamageNumbers, _stage.Settings.Paths), Is.EqualTo((true, PathDisplay.Selected)));
            Assert.That(_stage.Settings.AutosaveMinutes, Is.EqualTo(0), "another category's line stays");
            Assert.That(_stage.SettingsStore.Saved, Has.Count.EqualTo(4), "three changes and the reset");
            _stage.Refresh();
            Assert.That(view.Reset.interactable, Is.False);
            Assert.That(Line(view, "Damage numbers").Switch!.IsOn, Is.True, "drawn");
        }

        /// <summary>Under the heal numbers' switch; off until the player asks for it.</summary>
        [Test]
        public void RegenNumbers_OffByDefault()
        {
            var view = Open();
            Assert.That(view.LinesOf(0).Select(line => line.Line.Label).Take(3), Is.EqualTo(new[] { "Damage numbers", "Heal numbers", "Regeneration numbers" }));
            var line = Line(view, "Regeneration numbers");
            Assert.That((_stage.Settings.ShowRegenNumbers, line.Switch!.IsOn), Is.EqualTo((false, false)));
            _stage.Hover(line.Tip);
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("Numbers over a unit for the health and mana that come back by themselves."));
            _stage.Hover(Line(view, "Heal numbers").Tip);
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("Numbers over a unit for the health and mana that skills and potions give back."), "restored mana follows its switch");

            line.Switch.onClick.Invoke();
            _stage.Refresh();

            Assert.That((_stage.Settings.ShowRegenNumbers, line.Switch.IsOn), Is.EqualTo((true, true)));
            Assert.That(_stage.Settings.ShowHealNumbers, Is.True, "a switch of its own");
            Assert.That(_stage.SettingsStore.Saved.Select(saved => saved.ShowRegenNumbers), Is.EqualTo(new[] { true }));
        }

        [Test]
        public void Reset_RegenNumbersOff()
        {
            var view = Open();
            Line(view, "Regeneration numbers").Switch!.onClick.Invoke();
            _stage.Refresh();
            Assert.That(view.Reset.interactable, Is.True);

            view.Reset.onClick.Invoke();
            _stage.Refresh();

            Assert.That(_stage.Settings.ShowRegenNumbers, Is.False);
            Assert.That(Line(view, "Regeneration numbers").Switch!.IsOn, Is.False);
            Assert.That(view.Reset.interactable, Is.False);
        }

        /// <summary>The crit's shake under the numbers, in the section they share; off until the player asks for it.</summary>
        [Test]
        public void ScreenShake_InCombat_OffByDefault_SwitchSaved()
        {
            var combat = Catalog.Categories[0].Sections[0];
            Assert.That(combat.Title, Is.EqualTo("Combat"));
            Assert.That(combat.Lines.Select(line => line.Label), Is.EqualTo(new[] { "Damage numbers", "Heal numbers", "Regeneration numbers", "Screen shake" }));
            var view = Open();
            var shake = Line(view, "Screen shake");
            AssertLook(shake.Switch!, false);
            _stage.Hover(shake.Tip);
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("The view shakes a little when one of your characters lands a critical hit."));

            shake.Switch!.onClick.Invoke();
            _stage.Refresh();

            Assert.That(_stage.Settings.ShakeOnCrit, Is.True);
            AssertLook(shake.Switch, true);
            Assert.That(_stage.SettingsStore.Saved.Select(saved => saved.ShakeOnCrit), Is.EqualTo(new[] { true }));
        }

        [Test]
        public void Reset_ScreenShakeOff()
        {
            var view = Open();
            Line(view, "Screen shake").Switch!.onClick.Invoke();
            _stage.Refresh();
            Assert.That(view.Reset.interactable, Is.True);

            view.Reset.onClick.Invoke();
            _stage.Refresh();

            Assert.That(_stage.Settings.ShakeOnCrit, Is.False);
            Assert.That(_stage.SettingsStore.Saved.Select(saved => saved.ShakeOnCrit), Is.EqualTo(new[] { true, false }), "the change and the reset");
            Assert.That(Line(view, "Screen shake").Switch!.IsOn, Is.False);
            Assert.That(view.Reset.interactable, Is.False);
        }

        /// <summary>
        /// Save and quit asks the exit once a frame; labelled Quit while the session can't save (before the load, an unread
        /// save, a repaired save whose copy failed: the load not failed, yet nothing is written), which still quits.
        /// </summary>
        [Test]
        public void SaveAndQuit_CallsExitOnce_QuitWhenCantSave()
        {
            _stage.Sim.Hire("Mira", "warrior");
            var view = Open();
            Assert.That(view.Quit.Label.text, Is.EqualTo("Quit"), "before the load");
            _stage.Load.Finish(canSave: true);
            _stage.Refresh();
            Assert.That(view.Quit.Label.text, Is.EqualTo("Save and quit"));

            view.Quit.onClick.Invoke();
            view.Quit.onClick.Invoke();
            Assert.That(_stage.Exit.SaveAndQuits, Is.EqualTo(1), "a double click asks once");
            _stage.Refresh();
            view.Quit.onClick.Invoke();
            Assert.That(_stage.Exit.SaveAndQuits, Is.EqualTo(2));

            _stage.Load.Finish(canSave: false);
            _stage.Refresh();
            Assert.That(view.Quit.Label.text, Is.EqualTo("Quit"), "the repaired save's copy failed: the load didn't fail, the session won't save");
            view.Quit.onClick.Invoke();
            Assert.That(_stage.Exit.SaveAndQuits, Is.EqualTo(3));
            Assert.That(_stage.Exit.QuitsWithoutSaving, Is.Zero);
            Assert.That(_stage.SettingsStore.Saved, Is.Empty);
        }

        /// <summary>Beside Save and quit, and with it once a frame.</summary>
        [Test]
        public void SaveAndLeave_CallsExitOnce_LeaveWhenCantSave()
        {
            _stage.Sim.Hire("Mira", "warrior");
            var view = Open();
            Assert.That(view.Leave.Label.text, Is.EqualTo("Leave to menu"), "before the load");
            _stage.Load.Finish(canSave: true);
            _stage.Refresh();
            Assert.That(view.Leave.Label.text, Is.EqualTo("Save and leave to menu"));

            view.Leave.onClick.Invoke();
            view.Leave.onClick.Invoke();
            view.Quit.onClick.Invoke();
            Assert.That((_stage.Exit.SaveAndLeaves, _stage.Exit.SaveAndQuits), Is.EqualTo((1, 0)), "one way out a frame");
            _stage.Refresh();
            view.Leave.onClick.Invoke();
            Assert.That(_stage.Exit.SaveAndLeaves, Is.EqualTo(2));
        }

        /// <summary>A game without a character is never written, so the ways out don't speak of saving over the creation screen.</summary>
        [Test]
        public void Exits_NoCharacter_DontSpeakOfSaving()
        {
            _stage.Load.Finish(canSave: true);
            var view = Open();
            Assert.That((view.Quit.Label.text, view.Leave.Label.text), Is.EqualTo(("Quit", "Leave to menu")));

            _stage.Sim.Hire("Mira", "warrior");
            _stage.Refresh();
            Assert.That((view.Quit.Label.text, view.Leave.Label.text), Is.EqualTo(("Save and quit", "Save and leave to menu")));
        }

        /// <summary>Review Focus 5: a frame that changes nothing writes nothing and allocates nothing.</summary>
        [Test]
        public void Unchanged_NoRebuild_NoAllocation()
        {
            var view = Open();
            foreach (int category in new[] { 2, 1, 0 })
            {
                view.Categories[category].onClick.Invoke();
                _stage.Refresh();
            }

            var path = Line(view, "Path display");
            path.ChoiceLabels[1].color = Color.magenta;
            view.Title.SetText("mark");
            view.Quit.Label.SetText("mark");
            _stage.Refresh();
            _stage.Refresh();
            Assert.That((view.Title.text, view.Quit.Label.text, path.ChoiceLabels[1].color), Is.EqualTo(("mark", "mark", Color.magenta)), "nothing rewritten");

            float now = 100f;
            Assert.That(() => _stage.Windows.Refresh(now++), Is.Not.AllocatingGCMemory());
            view.Categories[2].onClick.Invoke();
            _stage.Refresh();
            var autosave = Line(view, "Autosave");
            autosave.Value!.SetText("mark");
            Assert.That(() => _stage.Windows.Refresh(now++), Is.Not.AllocatingGCMemory());
            Assert.That(autosave.Value.text, Is.EqualTo("mark"));
        }

        private SettingsView Open()
        {
            _stage.Refresh();
            _stage.Windows.Open(WindowId.Settings);
            _stage.Refresh();
            return _stage.Ui.Canvas.GetComponentsInChildren<SettingsView>().Single();
        }

        private SettingsLineView Line(SettingsView view, string label)
        {
            return view.LinesOf(view.Shown).Single(line => line.Line.Label == label);
        }

        private SettingsLine LineAt(SettingsCatalog catalog, int index)
        {
            return catalog.Categories.SelectMany(category => category.Sections).SelectMany(section => section.Lines).ElementAt(index);
        }

        private void AssertLook(CheckBox box, bool isOn)
        {
            string name = isOn ? "checkbox_on" : "checkbox";
            Assert.That(box.IsOn, Is.EqualTo(isOn));
            Assert.That(box.image.sprite.name, Is.EqualTo(name));
            Assert.That(box.spriteState.highlightedSprite.name, Is.EqualTo(name + "_hover"));
            Assert.That(box.spriteState.pressedSprite.name, Is.EqualTo(name + "_hover"));
            Assert.That(box.spriteState.disabledSprite.name, Is.EqualTo(name + "_disabled"));
        }
    }
}
