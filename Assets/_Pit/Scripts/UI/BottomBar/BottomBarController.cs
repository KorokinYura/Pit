using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Sim.Roster;
using Pit.UI.Windowing;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine.InputSystem;

namespace Pit.UI.BottomBar
{
    /// <summary>
    /// The bottom bar: every frame it reads the selected character and redraws what changed, and it turns the player's
    /// clicks, keys and drags into commands for the character the bar shows. It keeps each character's visible page, for
    /// the session only. A "place" is a slot's place on the visible page.
    /// </summary>
    public sealed class BottomBarController
    {
        private readonly BottomBarView _view;
        private readonly BottomBarReader _reader;
        private readonly CharacterOrders _orders;
        private readonly ICharacterCommandSender _commands;
        private readonly ContentAssetIndex _assets;
        private readonly WindowStack _windows;
        private readonly Rejections _rejections;
        private readonly Controls _controls;
        private readonly UiConfig _config;
        // By PersistentId; a character not in it is on the first page.
        private readonly Dictionary<ulong, int> _pages = new Dictionary<ulong, int>();
        private InputAction[]? _slotKeys;
        private float _now;
        private float _rejectionEnd;
        private float _cooldownEnd;
        // Whose cooldown message shows.
        private Entity _cooling;
        // The dragged slot: whose, which, and what the player saw in it. No one's: nothing is dragged.
        private Entity _draggedFrom;
        private int _draggedIndex;
        private BottomBarSlot _dragged;

        public BottomBarController(BottomBarView view, BottomBarReader reader, CharacterOrders orders, ICharacterCommandSender commands, ContentAssetIndex assets, WindowStack windows, Rejections rejections, Controls controls, UiConfig config)
        {
            _view = view;
            _reader = reader;
            _orders = orders;
            _commands = commands;
            _assets = assets;
            _windows = windows;
            _rejections = rejections;
            _controls = controls;
            _config = config;
            view.SlotUsed = UseSlot;
            view.SlotLooped = ToggleLoop;
            view.DragStarted = StartDrag;
            view.Dropped = Drop;
            view.DragEnded = EndDrag;
            view.PageTurned = TurnPage;
            view.ArrowHovered = OnArrowHovered;
            view.LockToggled = ToggleLock;
            view.AutoToggled = () => _orders.ToggleAuto(Shown.Character);
            view.WindowAsked = id => _windows.Open(id, Shown.Character);
            view.ShowLock(IsLocked);
        }

        /// <summary>The visible page of the shown character, from 0; always one its skill bar has.</summary>
        public int Page
        {
            get
            {
                _pages.TryGetValue(Shown.Id, out int page);
                return math.min(page, PageCount - 1);
            }
        }

        /// <summary>The pages of the shown character's skill bar, at least 1.</summary>
        public int PageCount => math.max(1, (Shown.Slots.Count + SlotsPerPage - 1) / SlotsPerPage);

        /// <summary>Whether the player may not change what is in which slot: one lock for all characters, closed at every start.</summary>
        public bool IsLocked { get; private set; } = true;

        /// <summary>What the player sees on the bar.</summary>
        private BottomBarSnapshot Shown => _reader.Snapshot.Value;

        private int SlotsPerPage => _view.Slots.Count;

        private bool IsDragging => _draggedFrom != Entity.Null;

        /// <summary>Every frame, after the presentation.</summary>
        public void Refresh(float unscaledTime)
        {
            _now = unscaledTime;
            // Before the new reading: a key, like a click, acts on what the player saw.
            ReadKeys();
            _reader.Read();
            if (IsDragging && _draggedFrom != Shown.Character)
            {
                StopDrag();
            }

            _view.Draw(_reader.Snapshot, Page, PageCount);
            _view.ShowWindowButtons(CanOpen(WindowId.Inventory), CanOpen(WindowId.Stats), CanOpen(WindowId.Skills));
            _view.Animate(unscaledTime);
            ShowRejection();
            HideOldCooldown();
        }

        /// <summary>
        /// Uses a slot by hand: a left click or its key. An empty or missing slot sends nothing; nor does one that isn't
        /// ready, which says how long it still cools down. One that can't be used anyway is sent, for the simulation to
        /// say why.
        /// </summary>
        public void UseSlot(int place)
        {
            if (!TryGetFilled(place, out int index, out var slot))
            {
                return;
            }

            if (slot.SecondsLeft == 0 || !slot.CanBeUsed)
            {
                _orders.UseSlot(Shown.Character, index, slot.Content);
            }
            else if (_orders.TakesOrders(Shown.Character))
            {
                ShowCooldown(slot);
            }
        }

        private void ReadKeys()
        {
            if (_controls.Actions == null)
            {
                return;
            }

            _slotKeys ??= SlotKeys(_controls.Actions.Ui);
            for (int i = 0; i < _slotKeys.Length; i++)
            {
                if (_slotKeys[i].WasPerformedThisFrame())
                {
                    UseSlot(i);
                }
            }
        }

        private InputAction[] SlotKeys(PitControls.UiActions actions)
        {
            return new[]
            {
                actions.Slot1, actions.Slot2, actions.Slot3, actions.Slot4, actions.Slot5,
                actions.Slot6, actions.Slot7, actions.Slot8, actions.Slot9, actions.Slot10,
            };
        }

        private void ToggleLoop(int place)
        {
            if (TryGetFilled(place, out int index, out var slot))
            {
                _commands.SetSkillBarSlot(Shown.Character, index, slot.SkillId, slot.ItemId, !slot.IsLooped);
            }
        }

        private void TurnPage(int step)
        {
            if (!Shown.IsEmpty)
            {
                _pages[Shown.Id] = math.clamp(Page + step, 0, PageCount - 1);
            }
        }

        /// <summary>A slot dragged over a page arrow turns the page, so it can be dropped there.</summary>
        private void OnArrowHovered(int step)
        {
            if (IsDragging)
            {
                TurnPage(step);
            }
        }

        private void StartDrag(int place)
        {
            if (!TryGetFilled(place, out int index, out var slot))
            {
                return;
            }

            _draggedFrom = Shown.Character;
            _draggedIndex = index;
            _dragged = slot;
            _view.ShowDrag(slot);
        }

        /// <summary>The dragged slot moves to an empty one and swaps with a filled one.</summary>
        private void Drop(int place)
        {
            if (IsDragging && TryGetSlot(place, out int index, out var target) && index != _draggedIndex)
            {
                if (target.IsEmpty)
                {
                    _commands.SetSkillBarSlot(_draggedFrom, index, _dragged.SkillId, _dragged.ItemId, _dragged.IsLooped);
                }
                else
                {
                    _commands.SwapSkillBarSlots(_draggedFrom, _draggedIndex, _dragged.Content, index, target.Content);
                }
            }

            StopDrag();
        }

        /// <summary>A slot let go off the bar is cleared, if it still holds what was dragged.</summary>
        private void EndDrag(bool isOverBar)
        {
            if (IsDragging && !isOverBar && _draggedIndex < Shown.Slots.Count && Shown.Slots[_draggedIndex].HoldsSameAs(_dragged))
            {
                _commands.SetSkillBarSlot(_draggedFrom, _draggedIndex, default, default, false);
            }

            StopDrag();
        }

        /// <summary>A drag under way is off once the lock closes.</summary>
        private void ToggleLock()
        {
            IsLocked = !IsLocked;
            StopDrag();
            _view.ShowLock(IsLocked);
        }

        private void StopDrag()
        {
            _draggedFrom = Entity.Null;
            _view.HideDrag();
        }

        private void ShowRejection()
        {
            if (_rejections.IsNew)
            {
                _rejectionEnd = _now + _config.RejectionSeconds;
                _view.ShowRejection(_rejections.Reasons[_rejections.Reasons.Count - 1]);
            }
            else if (_now >= _rejectionEnd)
            {
                _view.HideRejection();
            }
        }

        private void ShowCooldown(in BottomBarSlot slot)
        {
            _cooling = Shown.Character;
            _cooldownEnd = _now + _config.CooldownMessageSeconds;
            _view.ShowCooldown(slot.ItemId.IsNone ? _assets.SkillName(slot.SkillId) : _assets.ItemName(slot.ItemId), slot.SecondsLeft);
        }

        /// <summary>The seconds left go after their time, or with the character they are for.</summary>
        private void HideOldCooldown()
        {
            if (_cooling != Entity.Null && (_now >= _cooldownEnd || _cooling != Shown.Character))
            {
                _cooling = Entity.Null;
                _view.HideCooldown();
            }
        }

        private bool CanOpen(WindowId id)
        {
            return !Shown.IsEmpty && _windows.CanOpen(id);
        }

        private bool TryGetFilled(int place, out int index, out BottomBarSlot slot)
        {
            return TryGetSlot(place, out index, out slot) && !slot.IsEmpty;
        }

        /// <summary>The skill bar slot at a place; false past the page or the skill bar's end.</summary>
        private bool TryGetSlot(int place, out int index, out BottomBarSlot slot)
        {
            index = _view.SlotIndex(Page, place);
            bool isSlot = place < SlotsPerPage && index < Shown.Slots.Count;
            slot = isSlot ? Shown.Slots[index] : default;
            return isSlot;
        }
    }
}
