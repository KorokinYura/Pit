using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.ContentAssets;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.DevTools
{
    public sealed class DebugPanelTests
    {
        private const int MaxGiveCount = 50;
        private const string ShippedConfigPath = "Assets/_Pit/Presentation/DevToolsConfig.asset";

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private GameObject _documentObject = null!;
        private PanelSettings _panelSettings = null!;
        private DevToolsConfig _config = null!;
        private UIDocument _document = null!;
        private IObjectResolver _container = null!;
        private DisplaySettings _settings = null!;
        private RecordingSettingsStore _store = null!;
        private readonly List<Object> _created = new List<Object>();

        [SetUp]
        public void CreateWorld()
        {
            // NUnit skips the tear down of a failed set up, so a failure here cleans up itself.
            try
            {
                Create();
            }
            catch
            {
                DisposeWorld();
                throw;
            }
        }

        [TearDown]
        public void DisposeWorld()
        {
            _container?.Dispose();
            if (_documentObject != null)
            {
                Object.DestroyImmediate(_documentObject);
            }

            if (_panelSettings != null)
            {
                Object.DestroyImmediate(_panelSettings);
            }

            if (_config != null)
            {
                Object.DestroyImmediate(_config);
            }

            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
            _rig?.Dispose();
            _sim?.Dispose();
            // Nulled, so that it is safe to call twice.
            _container = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void ShippedConfig_MaxGiveCountAtLeastOne()
        {
            var config = AssetDatabase.LoadAssetAtPath<DevToolsConfig>(ShippedConfigPath);

            Assert.That(config, Is.Not.Null);
            Assert.That(config.MaxGiveCount, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Container_PanelIsTheEntryPoint()
        {
            var tickables = _container.Resolve<IReadOnlyList<ITickable>>();

            Assert.That(tickables, Has.Some.TypeOf<DebugPanel>());
        }

        [Test]
        public void Tick_BuildsThePanelOnce()
        {
            Assert.That(_document.rootVisualElement, Is.Not.Null, "precondition: the document has a root in edit mode");
            var panel = StartPanel();

            panel.Tick();

            Assert.That(_document.rootVisualElement.Query<Button>(PanelLayout.QuickStartName).ToList().Count, Is.EqualTo(1));
        }

        [Test]
        public void Tick_OneRowPerCharacterAndGroup()
        {
            var a = _sim.Hire("a", "warrior");
            _sim.Hire("b", "warrior");
            _sim.CreateGroup(a);

            StartPanel();

            var root = _document.rootVisualElement;
            Assert.That(root.Query<Foldout>(className: CharacterView.Class).ToList().Count, Is.EqualTo(2));
            Assert.That(root.Query<VisualElement>(className: GroupView.Class).ToList().Count, Is.EqualTo(1));
        }

        [Test]
        public void QuickStartButton_DoubleClick_HiresOnce()
        {
            _sim.Tick();
            var panel = StartPanel();
            var button = _document.rootVisualElement.Q<Button>(PanelLayout.QuickStartName);

            Click(button);
            Click(button);

            var quickStart = _container.Resolve<QuickStart>();
            Assert.That(quickStart.IsRunning, Is.True);
            Assert.That(button.enabledSelf, Is.False, "disabled at once, not only at the next refresh");
            for (int i = 0; i < 10 && quickStart.IsRunning; i++)
            {
                panel.Tick();
                _sim.Tick();
            }

            Assert.That(quickStart.IsRunning, Is.False);
            Assert.That(_sim.CountEntitiesWith<Character>(), Is.EqualTo(1));
        }

        [Test]
        public void AppearancePickers_ShowTheLookAndItsOptions()
        {
            var a = _sim.Hire("a", "warrior", new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") });
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_shaved"), Beard = new ContentId("beard_short"), Skin = new ContentId("skin_dark") };
            _sim.Queue(new SetAppearanceRequest { Character = a, Value = look });
            _sim.Tick();

            StartPanel();

            var view = CharacterViews()[0];
            Assert.That(Picker(view, CharacterView.HairName).value, Is.EqualTo("hair_shaved"));
            Assert.That(Picker(view, CharacterView.BeardName).value, Is.EqualTo("beard_short"));
            Assert.That(Picker(view, CharacterView.SkinName).value, Is.EqualTo("skin_dark"));
            Assert.That(Picker(view, CharacterView.BodyName), Is.Null, "decision 55: the body is fixed at the hire, no body picker");
            Assert.That(view.Q<Label>(CharacterView.BodyName).text, Is.EqualTo("Body: Male"), "the body read only");
            Assert.That(Picker(view, CharacterView.HairName).choices, Is.EqualTo(new[] { "hair_short", "hair_cropped", "hair_shaved", "hair_topknot", "hair_shaggy" }), "the men's");
            Assert.That(Picker(view, CharacterView.BeardName).choices, Is.EqualTo(new[] { "none", "beard_full", "beard_short", "beard_mustache" }));
            Assert.That(Picker(view, CharacterView.SkinName).choices, Is.EqualTo(new[] { "skin_light", "skin_fair", "skin_tan", "skin_dark" }));
        }

        /// <summary>Decision 59: each character's hair picker lists its own body's hairstyles only, in the content's order.</summary>
        [Test]
        public void HairPicker_ListsTheCharactersBodysHairstyles()
        {
            _sim.Hire("a", "warrior", new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_topknot"), Skin = new ContentId("skin_light") });
            _sim.Hire("b", "warrior", new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_pixie"), Skin = new ContentId("skin_tan") });

            StartPanel();

            var views = CharacterViews();
            Assert.That(views.Count, Is.EqualTo(2));
            var man = Picker(views[0], CharacterView.HairName);
            var woman = Picker(views[1], CharacterView.HairName);
            Assert.That(man.choices, Is.EqualTo(new[] { "hair_short", "hair_cropped", "hair_shaved", "hair_topknot", "hair_shaggy" }));
            Assert.That(man.value, Is.EqualTo("hair_topknot"));
            Assert.That(woman.choices, Is.EqualTo(new[] { "hair_long", "hair_tail", "hair_braids", "hair_pixie", "hair_bob" }));
            Assert.That(woman.value, Is.EqualTo("hair_pixie"));
        }

        /// <summary>A pick sends the character's whole look with that part changed, as one request; nothing is written directly.</summary>
        [Test]
        public void AppearancePicker_SendsTheLookWithThePickedPart()
        {
            var a = _sim.Hire("a", "warrior", new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") });
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_shaved"), Beard = new ContentId("beard_short"), Skin = new ContentId("skin_dark") };
            _sim.Queue(new SetAppearanceRequest { Character = a, Value = look });
            _sim.Tick();
            StartPanel();

            Picker(CharacterViews()[0], CharacterView.HairName).value = "hair_cropped";

            var sent = AppearanceRequests();
            Assert.That(sent.Length, Is.EqualTo(1));
            Assert.That(sent[0].Character, Is.EqualTo(a));
            var expected = look;
            expected.Hair = new ContentId("hair_cropped");
            Assert.That(sent[0].Value, Is.EqualTo(expected));
            Assert.That(_sim.EntityManager.GetComponentData<Appearance>(a), Is.EqualTo(look), "the world changes only through the request");
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetComponentData<Appearance>(a), Is.EqualTo(expected));
        }

        /// <summary>A second pick before the panel refreshes starts from the first one sent, so it keeps it instead of reverting it.</summary>
        [Test]
        public void AppearancePicker_TwoPicksBeforeARefresh_SecondKeepsTheFirst()
        {
            var a = _sim.Hire("a", "warrior", new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") });
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_shaved"), Beard = new ContentId("beard_short"), Skin = new ContentId("skin_dark") };
            _sim.Queue(new SetAppearanceRequest { Character = a, Value = look });
            _sim.Tick();
            StartPanel();
            var view = CharacterViews()[0];

            Picker(view, CharacterView.HairName).value = "hair_cropped";
            _sim.Tick();
            Picker(view, CharacterView.SkinName).value = "skin_fair";
            _sim.Tick();

            var expected = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_cropped"), Beard = new ContentId("beard_short"), Skin = new ContentId("skin_fair") };
            Assert.That(_sim.EntityManager.GetComponentData<Appearance>(a), Is.EqualTo(expected));
        }

        /// <summary>
        /// The panel refreshes between two picks, before the tick applies the first: the refresh must not show the world's
        /// older look, or the second pick would start from it and revert the first. The simulation takes one look per
        /// character and tick, so the second pick is sent on the panel's next frame after the tick.
        /// </summary>
        [Test]
        public void AppearancePicker_RefreshBetweenPicks_SecondKeepsTheFirst()
        {
            var a = _sim.Hire("a", "warrior", new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") });
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_shaved"), Beard = new ContentId("beard_short"), Skin = new ContentId("skin_dark") };
            _sim.Queue(new SetAppearanceRequest { Character = a, Value = look });
            _sim.Tick();
            _config.RefreshPerSecond = int.MaxValue;
            var panel = StartPanel();
            var view = CharacterViews()[0];

            Picker(view, CharacterView.HairName).value = "hair_cropped";
            panel.Tick();
            Assert.That(Picker(view, CharacterView.HairName).value, Is.EqualTo("hair_cropped"), "the refresh leaves the sent pick shown");
            Picker(view, CharacterView.BeardName).value = "none";
            _sim.Tick();
            Assert.That(RejectionCount(), Is.EqualTo(0), "the second pick was not sent in the first one's tick");
            panel.Tick();
            _sim.Tick();
            Assert.That(RejectionCount(), Is.EqualTo(0), "no look was rejected");

            var expected = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_cropped"), Skin = new ContentId("skin_dark") };
            Assert.That(_sim.EntityManager.GetComponentData<Appearance>(a), Is.EqualTo(expected));
            panel.Tick();
            Assert.That(Picker(view, CharacterView.HairName).value, Is.EqualTo("hair_cropped"), "shown from the world once applied");
            Assert.That(Picker(view, CharacterView.BeardName).value, Is.EqualTo("none"));
        }

        [Test]
        public void AppearancePicker_BeardNone_SendsNoBeard()
        {
            var a = _sim.Hire("a", "warrior", new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") });
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Beard = new ContentId("beard_full"), Skin = new ContentId("skin_light") };
            _sim.Queue(new SetAppearanceRequest { Character = a, Value = look });
            _sim.Tick();
            StartPanel();

            Picker(CharacterViews()[0], CharacterView.BeardName).value = "none";

            Assert.That(AppearanceRequests().Single().Value.Beard.IsNone, Is.True);
        }

        /// <summary>
        /// The EventSystem's Submit (Enter) reaches the focused element, and the game uses that key for following:
        /// nothing in the panel but its number fields (gold and each row's count) may take keyboard focus.
        /// </summary>
        [Test]
        public void Build_OnlyTheNumberFieldsTakeKeyboardFocus()
        {
            _sim.CreateGroup(_sim.Hire("a", "warrior"));
            _sim.Hire("b", "warrior");

            StartPanel();

            var focusable = new List<string>();
            _document.rootVisualElement.Query<VisualElement>().ForEach(element =>
            {
                if (element.focusable && !IsInNumberField(element))
                {
                    focusable.Add($"{element.GetType().Name} '{element.name}'");
                }
            });
            Assert.That(focusable, Is.Empty);
            Assert.That(_document.rootVisualElement.Q<TextField>(PanelLayout.GoldName).focusable, Is.True, "gold is typed");
            Assert.That(CharacterViews()[0].Q<IntegerField>(CharacterView.CountName).focusable, Is.True, "a count is typed");
        }

        /// <summary>While the player types into a number field, the keys are the field's: the game's keys (the bar's digits) don't fire.</summary>
        [Test]
        public void NumberField_Focused_TakesTheKeyboard()
        {
            StartPanel();
            var controls = _container.Resolve<Controls>();
            var gold = _document.rootVisualElement.Q<TextField>(PanelLayout.GoldName);
            Assert.That(controls.IsTyping, Is.False, "precondition");

            gold.Focus();
            controls.Tick();

            Assert.That(controls.IsTyping, Is.True);
            Assert.That(controls.TryLeaveField(), Is.True, "Esc leaves the field");
            controls.Tick();
            Assert.That(controls.IsTyping, Is.False);
        }

        [Test]
        public void Panel_HasNoGroupButtons_NoCharacterModeSelectUnload_NoSearchSlider_NoDraft_NoWatchHub()
        {
            var a = _sim.Hire("a", "warrior");
            _sim.Hire("b", "warrior");
            _sim.SendGroup(_sim.CreateGroup(a), "field");

            StartPanel();
            foreach (var row in CharacterViews())
            {
                row.value = true;
            }

            var root = _document.rootVisualElement;
            var buttons = root.Query<Button>().ToList().Select(button => button.text).ToList();
            Assert.That(buttons.Distinct(), Is.EquivalentTo(new[] { "Quick start", "Hire", "Add gold", "Add item" }), "no Send, Recall, Rejoin, Disband, Watch, target mode, control mode, Select, Unload, Create group or Watch hub");
            Assert.That(buttons.Count(text => text == "Add item"), Is.EqualTo(2), "one per character");
            Assert.That(root.Query<Slider>().ToList().Where(slider => slider.GetType() == typeof(Slider)), Is.Empty, "no search distance slider (the scroll view's own scrollers aside)");
            var toggles = root.Query<Toggle>().ToList().Where(toggle => !toggle.ClassListContains(Foldout.toggleUssClassName));
            Assert.That(toggles.Select(toggle => toggle.name), Is.EquivalentTo(new[] { PanelLayout.DamageNumbersName, PanelLayout.HealNumbersName }), "no ticked-characters draft (the foldouts' own headers aside)");
            Assert.That(root.Query<VisualElement>(className: GroupView.Class).ToList()[0].Query<DropdownField>().ToList(), Is.Empty, "no location picker on a group");
        }

        [Test]
        public void Panel_KeepsQuickStartHireLookPickersNumberSwitches()
        {
            _sim.Put(_sim.InventoryOf(_sim.Hire("a", "warrior")), 0, "rat_tail", 3);

            StartPanel();

            var root = _document.rootVisualElement;
            Assert.That(root.Q<Button>(PanelLayout.QuickStartName), Is.Not.Null);
            Assert.That(root.Query<Button>().ToList().Any(button => button.text == "Hire"), Is.True);
            Assert.That(root.Q<DropdownField>(PanelLayout.ClassesName).choices, Is.EqualTo(new[] { "warrior", "cleric" }));
            var view = CharacterViews()[0];
            Assert.That(view.Q<Label>(CharacterView.BodyName), Is.Not.Null, "the body, read only");
            foreach (string picker in new[] { CharacterView.HairName, CharacterView.BeardName, CharacterView.SkinName })
            {
                Assert.That(Picker(view, picker), Is.Not.Null, picker);
            }

            Assert.That(root.Q<Toggle>(PanelLayout.DamageNumbersName), Is.Not.Null);
            Assert.That(root.Q<Toggle>(PanelLayout.HealNumbersName), Is.Not.Null);
            Assert.That(view.Query<Label>().ToList().Any(label => label.text.Contains("rat_tail ×3")), Is.True, "the inventory text stays");
            Assert.That(view.Query<Label>().ToList().Any(label => label.text.StartsWith("XP ")), Is.True, "the progress text stays");
        }

        [Test]
        public void AddItem_SendsGiveItem_PickedItemAndCount_Clamped()
        {
            var a = _sim.Hire("a", "warrior");
            StartPanel();
            var view = CharacterViews()[0];
            var picker = Picker(view, CharacterView.ItemName);
            var count = view.Q<IntegerField>(CharacterView.CountName);
            var add = view.Q<Button>(CharacterView.AddItemName);
            Assert.That(count.value, Is.EqualTo(1), "1 by default");

            picker.index = ItemIndex("heal_potion");
            count.value = 5;
            Click(add);
            Assert.That(GiveItemRequests(), Is.EqualTo(new[] { (a, new ContentId("heal_potion"), 5) }), "one request, nothing written directly");
            Assert.That(_sim.CreateItemContainers().Get(_sim.InventoryOf(a), 0).IsEmpty, Is.True);
            _sim.Tick();
            Assert.That(_sim.CreateItemContainers().Get(_sim.InventoryOf(a), 0).Count, Is.EqualTo(5), "the world gives it");

            count.value = 0;
            Click(add);
            Assert.That(GiveItemRequests(), Is.EqualTo(new[] { (a, new ContentId("heal_potion"), 1) }), "below 1: 1");
            Assert.That(count.value, Is.EqualTo(1), "the field shows the clamped count");
            _sim.Tick();

            count.value = MaxGiveCount + 1000;
            Click(add);
            Assert.That(GiveItemRequests(), Is.EqualTo(new[] { (a, new ContentId("heal_potion"), MaxGiveCount) }), "above the most: the most");
            Assert.That(count.value, Is.EqualTo(MaxGiveCount));
        }

        [Test]
        public void ItemPicker_ListsEveryItemByDisplayName_Alphabetically()
        {
            _sim.Hire("a", "warrior");

            StartPanel();

            var names = _container.Resolve<ContentAssetIndex>();
            var inContentOrder = ContentItems().Select(id => names.ItemName(id)).ToArray();
            var expected = inContentOrder.OrderBy(name => name, System.StringComparer.OrdinalIgnoreCase).ToArray();
            Assert.That(inContentOrder, Is.Not.EqualTo(expected), "precondition: the content's order is another");
            var choices = Picker(CharacterViews()[0], CharacterView.ItemName).choices;
            Assert.That(choices, Is.EqualTo(expected));
            Assert.That(choices, Does.Contain("Rat tail").And.Contain("Healing potion"), "display names");
            Assert.That(choices, Does.Not.Contain("rat_tail"), "not keys");
        }

        [Test]
        public void AddGold_SendsGiveGold_NonNumberOrBelowOne_SendsNothing()
        {
            _sim.Tick();
            long gold = _sim.Gold;
            StartPanel();
            var field = _document.rootVisualElement.Q<TextField>(PanelLayout.GoldName);
            var add = _document.rootVisualElement.Q<Button>(PanelLayout.AddGoldName);

            foreach (string typed in new[] { "", "abc", "12x", "0", "-5", "99999999999" })
            {
                field.value = typed;
                Click(add);
                Assert.That(GiveGoldRequests(), Is.Empty, $"'{typed}' sends nothing");
            }

            field.value = "250";
            Click(add);
            Assert.That(GiveGoldRequests(), Is.EqualTo(new[] { 250 }));
            _sim.Tick();
            Assert.That(_sim.Gold, Is.EqualTo(gold + 250));
        }

        /// <summary>Two items share a display name: both show their keys, and the pick maps by its index, not by the text.</summary>
        [Test]
        public void ItemPicker_SameDisplayName_ShowsKeys_MapsByIndex()
        {
            var content = new TestContent().Create();
            content.Items.Add(new ItemDefinition { Key = "twin_tail", Kind = ItemKind.Resource, MaxStack = 99, Price = 4 });
            var twin = ScriptableObject.CreateInstance<ItemAsset>();
            twin.name = "twin_tail";
            twin.DisplayName = "Rat tail";
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            catalog.Assets = new List<ScriptableObject>(_rig.Catalog.Assets) { twin };
            _created.Add(twin);
            _created.Add(catalog);
            Rebuild(new SimTestWorld(content), catalog);
            var a = _sim.Hire("a", "warrior");

            StartPanel();

            var view = CharacterViews()[0];
            var picker = Picker(view, CharacterView.ItemName);
            Assert.That(picker.choices[ItemIndex("rat_tail")], Is.EqualTo("Rat tail (rat_tail)"));
            Assert.That(picker.choices[ItemIndex("twin_tail")], Is.EqualTo("Rat tail (twin_tail)"));
            Assert.That(picker.choices.Count(choice => choice.StartsWith("Rage potion")), Is.EqualTo(1));
            Assert.That(picker.choices[ItemIndex("rage_potion")], Is.EqualTo("Rage potion"), "a unique name shows no key");

            picker.index = ItemIndex("twin_tail");
            Click(view.Q<Button>(CharacterView.AddItemName));

            Assert.That(GiveItemRequests(), Is.EqualTo(new[] { (a, new ContentId("twin_tail"), 1) }));
        }

        [Test]
        public void Submit_AfterClickingAnyButton_ClicksNothing()
        {
            _sim.CreateGroup(_sim.Hire("a", "warrior"));
            _sim.Hire("b", "warrior");
            StartPanel();
            foreach (var row in CharacterViews())
            {
                row.value = true;
            }

            var root = _document.rootVisualElement;
            int entities = _sim.EntityManager.UniversalQuery.CalculateEntityCount();
            foreach (var button in root.Query<Button>().ToList())
            {
                // A click focuses a focusable button; Enter then goes to the focused element, or the panel's root.
                button.Focus();
                var target = root.panel.focusController.focusedElement as VisualElement ?? root.panel.visualTree;
                using var submit = NavigationSubmitEvent.GetPooled();
                submit.target = target;
                target.SendEvent(submit);
            }

            Assert.That(_container.Resolve<QuickStart>().IsRunning, Is.False, "Quick start");
            Assert.That(_sim.EntityManager.UniversalQuery.CalculateEntityCount(), Is.EqualTo(entities), "no request sent");
        }

        [Test]
        public void PanelToggle_ChangesAndSavesSetting()
        {
            StartPanel();
            var damage = _document.rootVisualElement.Q<Toggle>(PanelLayout.DamageNumbersName);
            var heal = _document.rootVisualElement.Q<Toggle>(PanelLayout.HealNumbersName);
            Assert.That(damage.value, Is.True, "shows the setting");
            Assert.That(heal.value, Is.True, "shows the setting");

            damage.value = false;

            Assert.That(_settings.ShowDamageNumbers, Is.False);
            Assert.That(_settings.ShowHealNumbers, Is.True);
            Assert.That(_store.Saved.Count, Is.EqualTo(1));
            Assert.That(_store.Saved[0].ShowDamageNumbers, Is.False);

            heal.value = false;

            Assert.That(_settings.ShowHealNumbers, Is.False);
            Assert.That(_store.Saved.Count, Is.EqualTo(2));
            Assert.That(_store.Saved[1].ShowHealNumbers, Is.False);
            Assert.That(_store.Saved[1].ShowDamageNumbers, Is.False);
        }

        [Test]
        public void PanelToggles_StartFromLoadedSettings()
        {
            _settings.ShowHealNumbers = false;

            StartPanel();

            Assert.That(_document.rootVisualElement.Q<Toggle>(PanelLayout.DamageNumbersName).value, Is.True);
            Assert.That(_document.rootVisualElement.Q<Toggle>(PanelLayout.HealNumbersName).value, Is.False);
            Assert.That(_store.Saved, Is.Empty, "showing the setting saves nothing");
        }

        [Test]
        public void PanelPointer_DocumentDestroyed_BlocksNothing()
        {
            var pointer = new PanelPointer(_document);

            Object.DestroyImmediate(_documentObject);

            Assert.That(pointer.IsPointerOverUi(), Is.False);
        }

        private SetAppearanceRequest[] AppearanceRequests()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SetAppearanceRequest>());
            using var requests = query.ToComponentDataArray<SetAppearanceRequest>(Allocator.Temp);
            return requests.ToArray();
        }

        private DropdownField Picker(Foldout characterView, string name)
        {
            return characterView.Q<DropdownField>(name);
        }

        /// <summary>The give requests waiting for the next tick.</summary>
        private (Entity Character, ContentId ItemId, int Count)[] GiveItemRequests()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<GiveItemRequest>());
            using var requests = query.ToComponentDataArray<GiveItemRequest>(Allocator.Temp);
            return requests.ToArray().Select(request => (request.Character, request.ItemId, request.Count)).ToArray();
        }

        private int[] GiveGoldRequests()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<GiveGoldRequest>());
            using var requests = query.ToComponentDataArray<GiveGoldRequest>(Allocator.Temp);
            return requests.ToArray().Select(request => request.Amount).ToArray();
        }

        /// <summary>The content's items in content order (the blob's: by id).</summary>
        private ContentId[] ContentItems()
        {
            ref var blob = ref _sim.GetSingleton<ContentDatabase>().Blob.Value;
            var items = new ContentId[blob.Items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                items[i] = blob.Items[i].Id;
            }

            return items;
        }

        /// <summary>Where the picker lists an item.</summary>
        private int ItemIndex(string itemKey)
        {
            return _container.Resolve<ItemChoices>().Read().Ids.ToList().IndexOf(new ContentId(itemKey));
        }

        private bool IsInNumberField(VisualElement element)
        {
            for (var current = element; current != null; current = current.parent)
            {
                if (current is TextField || current is IntegerField)
                {
                    return true;
                }
            }

            return false;
        }

        private void Create()
        {
            _rig = new PresentationRig();
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            _config = ScriptableObject.CreateInstance<DevToolsConfig>();
            _config.RefreshPerSecond = 4;
            _config.RejectionCount = 10;
            _config.MaxGiveCount = MaxGiveCount;
            _documentObject = new GameObject("DebugPanel");
            _documentObject.SetActive(false);
            _document = _documentObject.AddComponent<UIDocument>();
            _document.panelSettings = _panelSettings;
            _documentObject.SetActive(true);

            _settings = new DisplaySettings();
            _store = new RecordingSettingsStore();
            Build(new SimTestWorld(), _rig.Catalog);
        }

        /// <summary>Takes the world; one the container fails to be built for is the tear down's to dispose.</summary>
        private void Build(SimTestWorld sim, ContentCatalog catalog)
        {
            _sim = sim;
            _sim.DisableDecisions();
            var builder = new ContainerBuilder();
            new SimInstaller(_sim.World).Install(builder);
            new PresentationInstaller(_rig.Scene, _rig.Config, catalog, _settings).Install(builder);
            builder.RegisterInstance<ISettingsStore>(_store);
            new DevToolsInstaller(_document, _config).Install(builder);
            _container = builder.Build();
        }

        /// <summary>Starts over with another content and catalog: a new world and container on the same document.</summary>
        private void Rebuild(SimTestWorld sim, ContentCatalog catalog)
        {
            // Nulled once disposed, so a failing build leaves nothing for the tear down to dispose again.
            _container.Dispose();
            _container = null!;
            _sim.Dispose();
            _sim = null!;
            Build(sim, catalog);
        }

        private int RejectionCount()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            return query.CalculateEntityCount();
        }

        /// <summary>Starts the panel and runs its first frame, which builds it and reads the world once.</summary>
        private DebugPanel StartPanel()
        {
            var panel = Panel();
            panel.Start();
            panel.Tick();
            return panel;
        }

        private List<Foldout> CharacterViews()
        {
            return _document.rootVisualElement.Query<Foldout>(className: CharacterView.Class).ToList();
        }

        /// <summary>A click without real input: the submit event a button answers like a click.</summary>
        private void Click(Button button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private DebugPanel Panel()
        {
            foreach (var tickable in _container.Resolve<IReadOnlyList<ITickable>>())
            {
                if (tickable is DebugPanel panel)
                {
                    return panel;
                }
            }

            throw new AssertionException("No DebugPanel registered.");
        }
    }
}
