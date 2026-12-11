using System;
using System.Collections.Generic;
using System.Globalization;
using Pit.Commands;
using Pit.Presentation.Input;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace Pit.DevTools
{
    /// <summary>
    /// The debug panel's controller: only what the game's UI doesn't have yet, plus test tools. It builds the
    /// <see cref="PanelLayout"/> once the document has a root and wires every control. Every frame it collects rejections
    /// and advances Quick start; <see cref="DevToolsConfig.RefreshPerSecond"/> times a second it reads the world, refreshes
    /// the texts and rebuilds only the rows whose set of entities changed. It never writes the world: Quick start starts
    /// <see cref="QuickStart"/>, Hire hires through <see cref="Recruiter"/>, Add item and Add gold each make one
    /// <see cref="IDevCommandSender"/> call (the count clamped to 1…<see cref="DevToolsConfig.MaxGiveCount"/>, the item
    /// picked by its index; a gold that is not a whole number of at least 1 sends nothing), a look picker sends the
    /// character's look with the picked part changed (the female body without a beard), at most once per simulation tick,
    /// and the pickers keep it shown until the world shows it, and each display toggle sets one
    /// <see cref="DisplaySettings"/> switch and saves the settings once (until Plan 05's settings window). Only its two
    /// kinds of number field take keyboard focus; while one has it, <see cref="Controls"/> holds the game's keys.
    /// </summary>
    public sealed class DebugPanel : IStartable, ITickable
    {
        private readonly UIDocument _document;
        private readonly DebugSnapshotReader _reader;
        private readonly ItemChoices _itemChoices;
        private readonly QuickStart _quickStart;
        private readonly Recruiter _recruiter;
        private readonly ICharacterCommandSender _characterCommands;
        private readonly IDevCommandSender _dev;
        private readonly PointerBlockers _blockers;
        private readonly PanelPointer _pointer;
        private readonly Controls _controls;
        private readonly PanelKeyboard _keyboard;
        private readonly DevToolsConfig _config;
        private readonly DisplaySettings _settings;
        private readonly ISettingsStore _settingsStore;
        private readonly List<CharacterView> _characters = new List<CharacterView>();
        private readonly List<GroupView> _groups = new List<GroupView>();
        private PanelLayout? _layout;
        private DebugSnapshot? _snapshot;
        /// <summary>The items the pickers list, as of the last refresh.</summary>
        private ItemList _items = new ItemList(new List<ContentId>(), new List<string>());
        private float _nextRefresh;

        public DebugPanel(UIDocument document, DebugSnapshotReader reader, ItemChoices itemChoices, QuickStart quickStart, Recruiter recruiter, ICharacterCommandSender characterCommands, IDevCommandSender dev, PointerBlockers blockers, PanelPointer pointer, Controls controls, PanelKeyboard keyboard, DevToolsConfig config, DisplaySettings settings, ISettingsStore settingsStore)
        {
            _document = document;
            _reader = reader;
            _itemChoices = itemChoices;
            _quickStart = quickStart;
            _recruiter = recruiter;
            _characterCommands = characterCommands;
            _dev = dev;
            _blockers = blockers;
            _pointer = pointer;
            _controls = controls;
            _keyboard = keyboard;
            _config = config;
            _settings = settings;
            _settingsStore = settingsStore;
        }

        public void Start()
        {
            // PanelPointer blocks nothing while the document has no panel, or after it is gone.
            _blockers.Add(_pointer);
            _controls.Add(_keyboard);
        }

        public void Tick()
        {
            _reader.CollectRejections();
            _quickStart.Advance();
            if (_reader.TryReadTick(out uint tick))
            {
                foreach (var view in _characters)
                {
                    SendPickedLook(view, tick);
                }
            }

            var layout = _layout ??= TryBuild();
            if (layout == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (_snapshot != null && now < _nextRefresh)
            {
                return;
            }

            _nextRefresh = now + 1f / Mathf.Max(1, _config.RefreshPerSecond);
            Refresh(layout, _reader.Read());
        }

        /// <summary>Builds the panel once the document has a root (it has none while disabled).</summary>
        private PanelLayout? TryBuild()
        {
            var root = _document != null ? _document.rootVisualElement : null;
            if (root == null)
            {
                return null;
            }

            // The root covers the screen; only the panel itself takes the pointer.
            root.pickingMode = PickingMode.Ignore;
            if (_config.Style != null)
            {
                root.styleSheets.Add(_config.Style);
            }

            var layout = new PanelLayout(root);
            DisableFocus(root);
            layout.QuickStart.clicked += () =>
            {
                _quickStart.Start();
                // Until the next refresh shows it running: a second click must not reach it.
                layout.QuickStart.SetEnabled(false);
            };
            layout.Hire.clicked += () =>
            {
                if (!string.IsNullOrEmpty(layout.Classes.value))
                {
                    _recruiter.Hire(new ContentId(layout.Classes.value));
                }
            };
            layout.AddGold.clicked += () =>
            {
                if (int.TryParse(layout.Gold.value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int amount) && amount >= 1)
                {
                    _dev.GiveGold(amount);
                }
            };
            layout.DamageNumbers.SetValueWithoutNotify(_settings.ShowDamageNumbers);
            layout.DamageNumbers.RegisterValueChangedCallback(change =>
            {
                _settings.ShowDamageNumbers = change.newValue;
                _settingsStore.Save(_settings);
            });
            layout.HealNumbers.SetValueWithoutNotify(_settings.ShowHealNumbers);
            layout.HealNumbers.RegisterValueChangedCallback(change =>
            {
                _settings.ShowHealNumbers = change.newValue;
                _settingsStore.Save(_settings);
            });
            return layout;
        }

        private void Refresh(PanelLayout layout, DebugSnapshot snapshot)
        {
            _snapshot = snapshot;
            _items = _itemChoices.Read();
            layout.Status.text = $"Tick {snapshot.Tick}   Gold {snapshot.Gold}   Active limit {snapshot.ActiveCharacterLimit}";
            layout.QuickStart.SetEnabled(!_quickStart.IsRunning);
            SetChoices(layout.Classes, snapshot.ClassKeys);
            RefreshCharacters(layout, snapshot);
            RefreshGroups(layout, snapshot);
            layout.Rejections.text = snapshot.Rejections.Count > 0 ? string.Join("\n", snapshot.Rejections) : "none";
        }

        private void RefreshCharacters(PanelLayout layout, DebugSnapshot snapshot)
        {
            var rows = snapshot.Characters;
            if (!SameEntities(rows, _characters))
            {
                var openCharacters = new HashSet<Entity>();
                foreach (var view in _characters)
                {
                    if (view.Root.value)
                    {
                        openCharacters.Add(view.Entity);
                    }
                }

                layout.CharacterList.Clear();
                _characters.Clear();
                foreach (var row in rows)
                {
                    var view = CreateCharacterView(row.Entity);
                    view.Root.value = openCharacters.Contains(row.Entity);
                    layout.CharacterList.Add(view.Root);
                    _characters.Add(view);
                }
            }

            for (int i = 0; i < rows.Count; i++)
            {
                // Choices first: setting them may reset a value that Show then sets.
                SetChoices(_characters[i].Hair, snapshot.AppearanceKeys.Hairstyles);
                SetChoices(_characters[i].Beard, snapshot.AppearanceKeys.Beards);
                SetChoices(_characters[i].Skin, snapshot.AppearanceKeys.SkinTones);
                SetChoices(_characters[i].Item, _items.Labels);
                _characters[i].Show(rows[i], !_characters[i].IsLookHeld(snapshot.Tick));
            }
        }

        private void RefreshGroups(PanelLayout layout, DebugSnapshot snapshot)
        {
            var rows = snapshot.Groups;
            if (!SameEntities(rows, _groups))
            {
                layout.GroupList.Clear();
                _groups.Clear();
                foreach (var row in rows)
                {
                    var view = CreateGroupView(row.Entity);
                    layout.GroupList.Add(view.Root);
                    _groups.Add(view);
                }
            }

            for (int i = 0; i < rows.Count; i++)
            {
                _groups[i].Show(rows[i]);
            }
        }

        private CharacterView CreateCharacterView(Entity character)
        {
            var view = new CharacterView(character);
            DisableFocus(view.Root);
            view.AddItem.clicked += () => GiveItem(view);
            view.Body.RegisterValueChangedCallback(change =>
            {
                var look = view.CurrentAppearance;
                if (Enum.TryParse(change.newValue, out BodyType body))
                {
                    look.Body = body;
                    // A woman has no beard: the look stays one the simulation takes.
                    look.Beard = body == BodyType.Female ? default : look.Beard;
                    SendLook(view, look);
                }
            });
            view.Hair.RegisterValueChangedCallback(change =>
            {
                var look = view.CurrentAppearance;
                look.Hair = OptionOf(change.newValue);
                SendLook(view, look);
            });
            view.Beard.RegisterValueChangedCallback(change =>
            {
                var look = view.CurrentAppearance;
                look.Beard = change.newValue == CharacterView.NoBeard ? default : OptionOf(change.newValue);
                SendLook(view, look);
            });
            view.Skin.RegisterValueChangedCallback(change =>
            {
                var look = view.CurrentAppearance;
                look.Skin = OptionOf(change.newValue);
                SendLook(view, look);
            });
            return view;
        }

        private GroupView CreateGroupView(Entity group)
        {
            var view = new GroupView(group);
            DisableFocus(view.Root);
            return view;
        }

        /// <summary>The picked item (by its index in the list shown) and the count, clamped and shown clamped.</summary>
        private void GiveItem(CharacterView view)
        {
            int index = view.Item.index;
            if (index < 0 || index >= _items.Ids.Count)
            {
                return;
            }

            int count = Math.Clamp(view.Count.value, 1, Math.Max(1, _config.MaxGiveCount));
            view.Count.SetValueWithoutNotify(count);
            _dev.GiveItem(view.Entity, _items.Ids[index], count);
        }

        private void SendLook(CharacterView view, Appearance look)
        {
            view.WantLook(look);
            if (_reader.TryReadTick(out uint tick))
            {
                SendPickedLook(view, tick);
            }
        }

        private void SendPickedLook(CharacterView view, uint tick)
        {
            if (view.TakeUnsentLook(tick, out var look))
            {
                _characterCommands.SetAppearance(view.Entity, look);
            }
        }

        /// <summary>The option with this key; none for an empty key (a picker without choices).</summary>
        private ContentId OptionOf(string key)
        {
            return string.IsNullOrEmpty(key) ? default : new ContentId(key);
        }

        /// <summary>
        /// The EventSystem sends Enter (Submit) to the focused element, and the game uses that key for following: a button
        /// focused by its click would be pressed again by it. Nothing in the panel takes focus but the number fields, which
        /// are typed into; the mouse needs none (dropdowns still open on a click).
        /// </summary>
        private void DisableFocus(VisualElement subtree)
        {
            subtree.Query<VisualElement>().ForEach(element => element.focusable = element.focusable && IsInNumberField(element));
        }

        private bool IsInNumberField(VisualElement element)
        {
            for (var current = element; current != null; current = current.parent)
            {
                if (current.ClassListContains(PanelLayout.NumberClass))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether the shown views are the snapshot's rows, in order.</summary>
        private bool SameEntities(IReadOnlyList<IEntityRow> rows, IReadOnlyList<IEntityRow> views)
        {
            if (rows.Count != views.Count)
            {
                return false;
            }

            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Entity != views[i].Entity)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Sets a dropdown's choices when they changed, keeping the chosen one while it is still offered.</summary>
        private void SetChoices(DropdownField dropdown, IReadOnlyList<string> choices)
        {
            var current = dropdown.choices;
            bool same = current != null && current.Count == choices.Count;
            for (int i = 0; same && i < choices.Count; i++)
            {
                same = current![i] == choices[i];
            }

            if (!same)
            {
                dropdown.choices = new List<string>(choices);
            }

            if (!dropdown.choices!.Contains(dropdown.value))
            {
                dropdown.SetValueWithoutNotify(choices.Count > 0 ? choices[0] : string.Empty);
            }
        }
    }
}
