using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Settings;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.DevTools
{
    public sealed class DebugPanelTests
    {
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private GameObject _documentObject = null!;
        private PanelSettings _panelSettings = null!;
        private DevToolsConfig _config = null!;
        private UIDocument _document = null!;
        private IObjectResolver _container = null!;
        private DisplaySettings _settings = null!;
        private RecordingSettingsStore _store = null!;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            _config = ScriptableObject.CreateInstance<DevToolsConfig>();
            _config.RefreshPerSecond = 4;
            _config.RejectionCount = 10;
            _documentObject = new GameObject("DebugPanel");
            _documentObject.SetActive(false);
            _document = _documentObject.AddComponent<UIDocument>();
            _document.panelSettings = _panelSettings;
            _documentObject.SetActive(true);

            _settings = new DisplaySettings();
            _store = new RecordingSettingsStore();
            var builder = new ContainerBuilder();
            new SimInstaller(_sim.World).Install(builder);
            new PresentationInstaller(_rig.Scene, _rig.Config, _rig.Catalog, _settings).Install(builder);
            builder.RegisterInstance<ISettingsStore>(_store);
            new DevToolsInstaller(_document, _config).Install(builder);
            _container = builder.Build();
        }

        [TearDown]
        public void DisposeWorld()
        {
            _container.Dispose();
            if (_documentObject != null)
            {
                Object.DestroyImmediate(_documentObject);
            }

            Object.DestroyImmediate(_panelSettings);
            Object.DestroyImmediate(_config);
            _rig.Dispose();
            _sim.Dispose();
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

        /// <summary>
        /// In a frame without DecisionRules (a rebaked config subscene streams in again) the search range can't be read, so
        /// no character row is built with an empty slider range; the rows wait for a frame that has it.
        /// </summary>
        [Test]
        public void Tick_WithoutDecisionRules_DoesNotBuildCharacterRows()
        {
            _sim.Hire("a", "warrior");
            using var rules = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<DecisionRules>());
            _sim.EntityManager.RemoveComponent<DecisionRules>(rules.GetSingletonEntity());

            StartPanel();

            Assert.That(CharacterViews(), Is.Empty);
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
        public void Select_LivingWatchedCharacter_SelectsAndFollowsAfterPan()
        {
            var a = _sim.Hire("a", "warrior");
            var b = _sim.Hire("b", "warrior");
            WatchInField(a, b);
            var camera = _container.Resolve<CameraRig>();
            camera.Pan(new Vector2(40f, 0f));
            Assert.That(camera.IsFollowing, Is.False, "precondition: panned away");
            Assert.That(_container.Resolve<Selection>().Selected, Is.EqualTo(a), "precondition: the first member is selected");

            StartPanel();
            Click(SelectButtonOf(1));

            Assert.That(_container.Resolve<Selection>().Selected, Is.EqualTo(b));
            Assert.That(camera.IsFollowing, Is.True);
        }

        [Test]
        public void Select_DeadOrNotWatchedCharacter_Disabled()
        {
            var a = _sim.Hire("a", "warrior");
            var b = _sim.Hire("b", "warrior");
            var stranger = _sim.Hire("stranger", "warrior");
            var otherGroup = _sim.CreateGroup(stranger);
            _sim.SendGroup(otherGroup, "field");
            WatchInField(a, b);
            _sim.DisableSystem<CharacterDeathSystem>();
            var damage = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.AddComponentData(damage, new DamageRequest { Target = b, Amount = 100000 });
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetComponentData<Health>(b).Current, Is.EqualTo(0), "precondition: b is dead in the watched group");

            StartPanel();

            Assert.That(SelectButtonOf(0).enabledSelf, Is.False, "a: already selected");
            Assert.That(SelectButtonOf(1).enabledSelf, Is.False, "b: dead");
            Assert.That(SelectButtonOf(2).enabledSelf, Is.False, "stranger: not in the watched group");
            Click(SelectButtonOf(2));
            Assert.That(_container.Resolve<Selection>().Selected, Is.EqualTo(a));
        }

        [Test]
        public void ModeButton_SendsTheOtherMode()
        {
            var a = _sim.Hire("a", "warrior");
            StartPanel();
            var mode = CharacterViews()[0].Q<Button>(CharacterView.ModeName);

            Click(mode);
            _sim.Tick();

            Assert.That(_sim.EntityManager.GetComponentData<Control>(a).Mode, Is.EqualTo(ControlMode.Manual));
        }

        [Test]
        public void SearchRadiusSlider_ShowsTheRangeAndSendsTheValue()
        {
            var a = _sim.Hire("a", "warrior");
            var rules = _sim.GetSingleton<DecisionRules>();
            var panel = StartPanel();
            var slider = CharacterViews()[0].Q<Slider>(CharacterView.SearchRadiusName);
            Assert.That(slider.lowValue, Is.EqualTo(rules.MinSearchRadius));
            Assert.That(slider.highValue, Is.EqualTo(rules.MaxSearchRadius));
            Assert.That(slider.value, Is.EqualTo(rules.DefaultSearchRadius), "shows the character's distance");

            slider.value = 12f;
            Assert.That(RadiusRequests(), Is.EqualTo(0), "sent on the panel's next frame");
            panel.Tick();

            Assert.That(RadiusRequests(), Is.EqualTo(1), "one request, nothing written directly");
            Assert.That(_sim.EntityManager.GetComponentData<SearchRadius>(a).Value, Is.EqualTo(rules.DefaultSearchRadius));
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetComponentData<SearchRadius>(a).Value, Is.EqualTo(12f));
        }

        [Test]
        public void AppearancePickers_ShowTheLookAndItsOptions()
        {
            var a = _sim.Hire("a", "warrior");
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_tail"), Beard = new ContentId("beard_short"), Skin = new ContentId("skin_dark") };
            _sim.Queue(new SetAppearanceRequest { Character = a, Value = look });
            _sim.Tick();

            StartPanel();

            var view = CharacterViews()[0];
            Assert.That(Picker(view, CharacterView.BodyName).value, Is.EqualTo("Male"));
            Assert.That(Picker(view, CharacterView.HairName).value, Is.EqualTo("hair_tail"));
            Assert.That(Picker(view, CharacterView.BeardName).value, Is.EqualTo("beard_short"));
            Assert.That(Picker(view, CharacterView.SkinName).value, Is.EqualTo("skin_dark"));
            Assert.That(Picker(view, CharacterView.BodyName).choices, Is.EqualTo(new[] { "Male", "Female" }));
            Assert.That(Picker(view, CharacterView.HairName).choices, Is.EqualTo(new[] { "hair_short", "hair_long", "hair_cropped", "hair_tail" }));
            Assert.That(Picker(view, CharacterView.BeardName).choices, Is.EqualTo(new[] { "none", "beard_full", "beard_short", "beard_mustache" }));
            Assert.That(Picker(view, CharacterView.SkinName).choices, Is.EqualTo(new[] { "skin_light", "skin_fair", "skin_tan", "skin_dark" }));
        }

        /// <summary>A pick sends the character's whole look with that part changed, as one request; nothing is written directly.</summary>
        [Test]
        public void AppearancePicker_SendsTheLookWithThePickedPart()
        {
            var a = _sim.Hire("a", "warrior");
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_tail"), Beard = new ContentId("beard_short"), Skin = new ContentId("skin_dark") };
            _sim.Queue(new SetAppearanceRequest { Character = a, Value = look });
            _sim.Tick();
            StartPanel();

            Picker(CharacterViews()[0], CharacterView.HairName).value = "hair_long";

            var sent = AppearanceRequests();
            Assert.That(sent.Length, Is.EqualTo(1));
            Assert.That(sent[0].Character, Is.EqualTo(a));
            var expected = look;
            expected.Hair = new ContentId("hair_long");
            Assert.That(sent[0].Value, Is.EqualTo(expected));
            Assert.That(_sim.EntityManager.GetComponentData<Appearance>(a), Is.EqualTo(look), "the world changes only through the request");
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetComponentData<Appearance>(a), Is.EqualTo(expected));
        }

        /// <summary>A second pick before the panel refreshes starts from the first one sent, so it keeps it instead of reverting it.</summary>
        [Test]
        public void AppearancePicker_TwoPicksBeforeARefresh_SecondKeepsTheFirst()
        {
            var a = _sim.Hire("a", "warrior");
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_tail"), Beard = new ContentId("beard_short"), Skin = new ContentId("skin_dark") };
            _sim.Queue(new SetAppearanceRequest { Character = a, Value = look });
            _sim.Tick();
            StartPanel();
            var view = CharacterViews()[0];

            Picker(view, CharacterView.HairName).value = "hair_long";
            _sim.Tick();
            Picker(view, CharacterView.SkinName).value = "skin_fair";
            _sim.Tick();

            var expected = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_long"), Beard = new ContentId("beard_short"), Skin = new ContentId("skin_fair") };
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
            var a = _sim.Hire("a", "warrior");
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_tail"), Beard = new ContentId("beard_short"), Skin = new ContentId("skin_dark") };
            _sim.Queue(new SetAppearanceRequest { Character = a, Value = look });
            _sim.Tick();
            _config.RefreshPerSecond = int.MaxValue;
            var panel = StartPanel();
            var view = CharacterViews()[0];

            Picker(view, CharacterView.HairName).value = "hair_long";
            panel.Tick();
            Assert.That(Picker(view, CharacterView.HairName).value, Is.EqualTo("hair_long"), "the refresh leaves the sent pick shown");
            Picker(view, CharacterView.BeardName).value = "none";
            _sim.Tick();
            Assert.That(RejectionCount(), Is.EqualTo(0), "the second pick was not sent in the first one's tick");
            panel.Tick();
            _sim.Tick();
            Assert.That(RejectionCount(), Is.EqualTo(0), "no look was rejected");

            var expected = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_long"), Skin = new ContentId("skin_dark") };
            Assert.That(_sim.EntityManager.GetComponentData<Appearance>(a), Is.EqualTo(expected));
            panel.Tick();
            Assert.That(Picker(view, CharacterView.HairName).value, Is.EqualTo("hair_long"), "shown from the world once applied");
            Assert.That(Picker(view, CharacterView.BeardName).value, Is.EqualTo("none"));
        }

        [Test]
        public void Unload_DeadCharacter_Enabled()
        {
            var a = _sim.Hire("a", "warrior");
            var b = _sim.Hire("b", "warrior");
            WatchInField(a, b);
            _sim.Put(_sim.InventoryOf(b), 0, "rat_tail", 5);
            _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), new DamageRequest { Target = b, Amount = 100000 });
            _sim.Tick();

            StartPanel();

            var unload = CharacterViews()[1].Q<Button>(CharacterView.UnloadName);
            Assert.That(CharacterViews()[0].Q<Button>(CharacterView.UnloadName).enabledSelf, Is.True, "a: alive");
            Assert.That(unload.enabledSelf, Is.True, "b: dead, unloading is allowed from anywhere");
            Click(unload);
            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(b), Is.True, "still dead");
            var containers = _sim.CreateItemContainers();
            Assert.That(containers.Get(_sim.InventoryOf(_sim.Stash), 0).ItemId, Is.EqualTo(new ContentId("rat_tail")), "moved to the stash");
            Assert.That(containers.Get(_sim.InventoryOf(b), 0).IsEmpty, Is.True);
        }

        [Test]
        public void AppearancePicker_BeardNone_SendsNoBeard()
        {
            var a = _sim.Hire("a", "warrior");
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Beard = new ContentId("beard_full"), Skin = new ContentId("skin_light") };
            _sim.Queue(new SetAppearanceRequest { Character = a, Value = look });
            _sim.Tick();
            StartPanel();

            Picker(CharacterViews()[0], CharacterView.BeardName).value = "none";

            Assert.That(AppearanceRequests().Single().Value.Beard.IsNone, Is.True);
        }

        /// <summary>A woman has no beard, so picking the female body also drops the beard: the request is one the simulation takes.</summary>
        [Test]
        public void AppearancePicker_FemaleBody_DropsTheBeard()
        {
            var a = _sim.Hire("a", "warrior");
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Beard = new ContentId("beard_full"), Skin = new ContentId("skin_light") };
            _sim.Queue(new SetAppearanceRequest { Character = a, Value = look });
            _sim.Tick();
            StartPanel();

            Picker(CharacterViews()[0], CharacterView.BodyName).value = "Female";

            var expected = new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") };
            Assert.That(AppearanceRequests().Single().Value, Is.EqualTo(expected));
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetComponentData<Appearance>(a), Is.EqualTo(expected));
        }

        /// <summary>The simulation keeps the larger of two requests in one tick; the panel sends only the last value.</summary>
        [Test]
        public void SearchRadiusSlider_TwoChangesBeforeASend_LastWins()
        {
            var a = _sim.Hire("a", "warrior");
            var panel = StartPanel();
            var slider = CharacterViews()[0].Q<Slider>(CharacterView.SearchRadiusName);

            slider.value = 12f;
            slider.value = 5f;
            panel.Tick();
            _sim.Tick();

            Assert.That(_sim.EntityManager.GetComponentData<SearchRadius>(a).Value, Is.EqualTo(5f));
        }

        [Test]
        public void SearchRadiusSlider_ChangeAfterASendInTheSameTick_WaitsForTheNextTick()
        {
            var a = _sim.Hire("a", "warrior");
            var panel = StartPanel();
            var slider = CharacterViews()[0].Q<Slider>(CharacterView.SearchRadiusName);
            slider.value = 12f;
            panel.Tick();

            slider.value = 5f;
            panel.Tick();
            Assert.That(RadiusRequests(), Is.EqualTo(1), "one request per tick");
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetComponentData<SearchRadius>(a).Value, Is.EqualTo(12f));

            panel.Tick();
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetComponentData<SearchRadius>(a).Value, Is.EqualTo(5f));
        }

        [Test]
        public void SearchRadiusEdits_EditingUntilTheWorldHasApplied()
        {
            var a = _sim.Hire("a", "warrior");
            var edits = _container.Resolve<SearchRadiusEdits>();
            Assert.That(edits.IsEditing(a, 10), Is.False, "nothing wanted");

            edits.Want(a, 7f);
            Assert.That(edits.IsEditing(a, 10), Is.True, "unsent");
            edits.Send(10);
            Assert.That(edits.IsEditing(a, 10), Is.True, "sent, the world of tick 10 has not applied it");
            Assert.That(edits.IsEditing(a, 11), Is.False, "applied in tick 11");
            Assert.That(edits.IsEditing(a, 10), Is.False, "the finished edit is dropped");
        }

        [Test]
        public void RejoinButton_GroupWithDeadInALocation_SendsOneRejoin()
        {
            var a = _sim.Hire("a", "warrior");
            var b = _sim.Hire("b", "warrior");
            WatchInField(a, b);
            var group = _sim.EntityManager.GetComponentData<GroupMember>(a).Group;
            _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), new DamageRequest { Target = a, Amount = 100000 });
            _sim.Tick();

            StartPanel();
            Assert.That(CharacterViews()[0].text, Is.EqualTo("a · warrior · Lv 1 · field · dead"));
            Assert.That(CharacterViews()[0].Query<Label>().ToList().ConvertAll(label => label.text), Does.Contain("HP: dead"));
            var rejoin = RejoinButtonOf(0);
            Assert.That(rejoin.enabledSelf, Is.True);
            Click(rejoin);

            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<RejoinGroupRequest>());
            using var requests = query.ToComponentDataArray<RejoinGroupRequest>(Unity.Collections.Allocator.Temp);
            Assert.That(requests.Length, Is.EqualTo(1));
            Assert.That(requests[0].Group, Is.EqualTo(group));
        }

        /// <summary>A wiped group lies in its location until Recall (Yura, 2026-12-08), so Rejoin stays available for it.</summary>
        [Test]
        public void RejoinButton_WipedGroupInALocation_Enabled()
        {
            var a = _sim.Hire("a", "warrior");
            WatchInField(a);
            _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), new DamageRequest { Target = a, Amount = 100000 });
            _sim.Tick();

            StartPanel();

            Assert.That(CharacterViews()[0].text, Is.EqualTo("a · warrior · Lv 1 · field · dead"));
            Assert.That(RejoinButtonOf(0).enabledSelf, Is.True);
        }

        [Test]
        public void TargetModeSwitch_ShowsTheModeAndSendsOneRequest()
        {
            var group = _sim.CreateGroup(_sim.Hire("a", "warrior"));

            StartPanel();
            var view = _document.rootVisualElement.Query<VisualElement>(className: GroupView.Class).ToList()[0];
            var defend = view.Q<Button>(GroupView.DefendName);
            var focus = view.Q<Button>(GroupView.FocusName);
            Assert.That(view.Q<Button>(GroupView.SpreadName), Is.Not.Null);
            Assert.That(defend.enabledSelf, Is.False, "the current mode");
            Assert.That(focus.enabledSelf, Is.True);
            Click(focus);

            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SetGroupTacticsRequest>());
            using var requests = query.ToComponentDataArray<SetGroupTacticsRequest>(Unity.Collections.Allocator.Temp);
            Assert.That(requests.Length, Is.EqualTo(1));
            Assert.That(requests[0].Group, Is.EqualTo(group));
            Assert.That(requests[0].Mode, Is.EqualTo(GroupTargetMode.Focus));
            Assert.That(_sim.EntityManager.GetComponentData<GroupTactics>(group).Mode, Is.EqualTo(GroupTargetMode.Defend), "the panel writes nothing");
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetComponentData<GroupTactics>(group).Mode, Is.EqualTo(GroupTargetMode.Focus));
        }

        [Test]
        public void RejoinButton_GroupInHubOrWithoutDead_Disabled()
        {
            _sim.CreateGroup(_sim.Hire("a", "warrior"));
            WatchInField(_sim.Hire("b", "warrior"));

            StartPanel();

            Assert.That(RejoinButtonOf(0).enabledSelf, Is.False, "in the hub");
            Assert.That(RejoinButtonOf(1).enabledSelf, Is.False, "nobody dead");
        }

        /// <summary>
        /// The EventSystem's Submit (Enter) and Navigate (arrows) reach the focused element, and the game uses those keys
        /// for following and steering: nothing in the panel may take keyboard focus.
        /// </summary>
        [Test]
        public void Build_NoElementTakesKeyboardFocus()
        {
            _sim.CreateGroup(_sim.Hire("a", "warrior"));
            _sim.Hire("b", "warrior");

            StartPanel();

            var focusable = new List<string>();
            _document.rootVisualElement.Query<VisualElement>().ForEach(element =>
            {
                if (element.focusable)
                {
                    focusable.Add($"{element.GetType().Name} '{element.name}'");
                }
            });
            Assert.That(focusable, Is.Empty);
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

        private int RejectionCount()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            return query.CalculateEntityCount();
        }

        private int RadiusRequests()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SetSearchRadiusRequest>());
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

        /// <summary>Groups the characters, sends them to the field, watches them and runs one presentation frame.</summary>
        private void WatchInField(params Entity[] characters)
        {
            var group = _sim.CreateGroup(characters);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _container.Resolve<IReadOnlyList<ILateTickable>>()[0].LateTick();
        }

        private List<Foldout> CharacterViews()
        {
            return _document.rootVisualElement.Query<Foldout>(className: CharacterView.Class).ToList();
        }

        /// <summary>The Select button of the character at this index in PersistentId order.</summary>
        private Button SelectButtonOf(int index)
        {
            return CharacterViews()[index].Q<Button>(CharacterView.SelectName);
        }

        /// <summary>The Rejoin button of the group at this index in PersistentId order.</summary>
        private Button RejoinButtonOf(int index)
        {
            return _document.rootVisualElement.Query<VisualElement>(className: GroupView.Class).ToList()[index].Q<Button>(GroupView.RejoinName);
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
