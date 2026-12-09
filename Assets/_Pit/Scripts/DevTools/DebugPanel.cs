using System;
using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation.Follow;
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
    /// The debug panel's controller. It builds the <see cref="PanelLayout"/> once the document has a root and wires
    /// every button. Every frame it collects rejections and advances Quick start;
    /// <see cref="DevToolsConfig.RefreshPerSecond"/> times a second it reads the world, refreshes the texts and rebuilds
    /// only the rows whose set of entities changed. It never writes the world: every button makes exactly one sender call
    /// (Quick start starts <see cref="QuickStart"/>, Select only selects and follows, a target mode button sends that
    /// mode), a search distance slider hands its
    /// value to <see cref="SearchRadiusEdits"/>, which sends it, a look picker sends the character's look with the picked
    /// part changed (the female body without a beard), at most once per simulation tick, and the pickers keep it shown
    /// until the world shows it, and each display toggle sets one
    /// <see cref="DisplaySettings"/> switch and saves the settings once (until Plan 05's settings window).
    /// </summary>
    public sealed class DebugPanel : IStartable, ITickable
    {
        private readonly UIDocument _document;
        private readonly DebugSnapshotReader _reader;
        private readonly GroupDraft _draft;
        private readonly QuickStart _quickStart;
        private readonly Recruiter _recruiter;
        private readonly ISimCommandSender _commands;
        private readonly IItemCommandSender _items;
        private readonly ICharacterCommandSender _characterCommands;
        private readonly SearchRadiusEdits _radiusEdits;
        private readonly Selection _selection;
        private readonly CameraRig _camera;
        private readonly PointerBlockers _blockers;
        private readonly PanelPointer _pointer;
        private readonly DevToolsConfig _config;
        private readonly DisplaySettings _settings;
        private readonly ISettingsStore _settingsStore;
        private readonly List<CharacterView> _characters = new List<CharacterView>();
        private readonly List<GroupView> _groups = new List<GroupView>();
        private PanelLayout? _layout;
        private DebugSnapshot? _snapshot;
        private float _nextRefresh;

        public DebugPanel(UIDocument document, DebugSnapshotReader reader, GroupDraft draft, QuickStart quickStart, Recruiter recruiter, ISimCommandSender commands, IItemCommandSender items, ICharacterCommandSender characterCommands, SearchRadiusEdits radiusEdits, Selection selection, CameraRig camera, PointerBlockers blockers, PanelPointer pointer, DevToolsConfig config, DisplaySettings settings, ISettingsStore settingsStore)
        {
            _document = document;
            _reader = reader;
            _draft = draft;
            _quickStart = quickStart;
            _recruiter = recruiter;
            _commands = commands;
            _items = items;
            _characterCommands = characterCommands;
            _radiusEdits = radiusEdits;
            _selection = selection;
            _camera = camera;
            _blockers = blockers;
            _pointer = pointer;
            _config = config;
            _settings = settings;
            _settingsStore = settingsStore;
        }

        public void Start()
        {
            // PanelPointer blocks nothing while the document has no panel, or after it is gone.
            _blockers.Add(_pointer);
        }

        public void Tick()
        {
            _reader.CollectRejections();
            _quickStart.Advance();
            if (_reader.TryReadTick(out uint tick))
            {
                _radiusEdits.Send(tick);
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
            layout.CreateGroup.clicked += () =>
            {
                _commands.CreateGroup(_draft.Take());
                layout.CreateGroup.SetEnabled(false);
            };
            layout.WatchHub.clicked += () => _commands.ObserveGroup(Entity.Null);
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
            _draft.Sync(snapshot);
            layout.Status.text = $"Tick {snapshot.Tick}   Gold {snapshot.Gold}   Active limit {snapshot.ActiveCharacterLimit}";
            layout.QuickStart.SetEnabled(!_quickStart.IsRunning);
            SetChoices(layout.Classes, snapshot.ClassKeys);
            RefreshCharacters(layout, snapshot);
            RefreshGroups(layout, snapshot);
            layout.CreateGroup.SetEnabled(_draft.Count > 0);
            layout.Rejections.text = snapshot.Rejections.Count > 0 ? string.Join("\n", snapshot.Rejections) : "none";
        }

        private void RefreshCharacters(PanelLayout layout, DebugSnapshot snapshot)
        {
            var rows = snapshot.Characters;
            if (!SameEntities(rows, _characters))
            {
                if (!snapshot.HasSearchRange)
                {
                    // New rows would get an empty slider range: the rows wait for a frame that has DecisionRules.
                    return;
                }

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
                    var view = CreateCharacterView(row.Entity, layout, snapshot);
                    view.Root.value = openCharacters.Contains(row.Entity);
                    layout.CharacterList.Add(view.Root);
                    _characters.Add(view);
                }
            }

            var watched = FindWatchedGroup(snapshot);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                // Choices first: setting them may reset a value that Show then sets.
                SetChoices(_characters[i].Hair, snapshot.AppearanceKeys.Hairstyles);
                SetChoices(_characters[i].Beard, snapshot.AppearanceKeys.Beards);
                SetChoices(_characters[i].Skin, snapshot.AppearanceKeys.SkinTones);
                // As Selection takes it: a living member of the watched group, in its location.
                bool isSelectable = row.Group != Entity.Null && row.Group == watched && row.MaxHealth > 0 && row.Health > 0;
                _characters[i].Show(row, isSelectable, _selection.Selected == row.Entity, _draft.Contains(row.Entity), !_radiusEdits.IsEditing(row.Entity, snapshot.Tick), !_characters[i].IsLookHeld(snapshot.Tick));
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
                SetChoices(_groups[i].Locations, snapshot.LocationKeys);
            }
        }

        private CharacterView CreateCharacterView(Entity character, PanelLayout layout, DebugSnapshot snapshot)
        {
            var view = new CharacterView(character, snapshot.MinSearchRadius, snapshot.MaxSearchRadius);
            DisableFocus(view.Root);
            view.Mode.clicked += () => _commands.SetControlMode(character, view.CurrentMode == ControlMode.Auto ? ControlMode.Manual : ControlMode.Auto);
            view.Select.clicked += () =>
            {
                // Selecting also brings the camera back from a free pan.
                if (_selection.TrySelect(character))
                {
                    _camera.Follow();
                }
            };
            view.Unload.clicked += () => _items.Unload(character);
            view.SearchRadius.RegisterValueChangedCallback(change => _radiusEdits.Want(character, change.newValue));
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
            view.Draft.RegisterValueChangedCallback(change =>
            {
                if (change.newValue != _draft.Contains(character))
                {
                    _draft.Toggle(character);
                }

                layout.CreateGroup.SetEnabled(_draft.Count > 0);
            });
            return view;
        }

        private GroupView CreateGroupView(Entity group)
        {
            var view = new GroupView(group);
            DisableFocus(view.Root);
            view.Send.clicked += () =>
            {
                string locationKey = view.Locations.value;
                if (!string.IsNullOrEmpty(locationKey))
                {
                    _commands.SendGroup(group, new ContentId(locationKey));
                }
            };
            view.Recall.clicked += () => _commands.RecallGroup(group);
            view.Rejoin.clicked += () => _commands.RejoinGroup(group);
            view.Disband.clicked += () => _commands.DisbandGroup(group);
            view.Watch.clicked += () => _commands.ObserveGroup(group);
            foreach (var (mode, button) in view.Modes)
            {
                button.clicked += () => _commands.SetGroupTargetMode(group, mode);
            }

            return view;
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
        /// The EventSystem sends Enter (Submit) and the arrow keys (Navigate) to the focused element, and the game uses
        /// those keys for following and steering: a button focused by its click would be pressed again by Enter. Nothing
        /// in the panel takes focus; the mouse needs none (dropdowns still open on a click).
        /// </summary>
        private void DisableFocus(VisualElement subtree)
        {
            subtree.Query<VisualElement>().ForEach(element => element.focusable = false);
        }

        private Entity FindWatchedGroup(DebugSnapshot snapshot)
        {
            foreach (var group in snapshot.Groups)
            {
                if (group.IsWatched)
                {
                    return group.Entity;
                }
            }

            return Entity.Null;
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
