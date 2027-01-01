using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Pit.UI.BottomBar
{
    /// <summary>
    /// The bottom bar: every frame it reads the selected character and redraws what changed, and it turns the player's
    /// clicks, keys and drags into commands for the character the bar shows. It keeps each character's visible page, for
    /// the session only. A "place" is a slot's place on the visible page. Its slots are dragged, and take each other and
    /// what the shown character's windows drag: a consumable or a skill. A toggle's slot is switched, never used or looped.
    /// </summary>
    public sealed class BottomBarController : IDragSource
    {
        private const string LockedLine = "The skill bar is locked.";

        private readonly BottomBarView _view;
        private readonly BottomBarReader _reader;
        private readonly CharacterOrders _orders;
        private readonly Aiming _aiming;
        private readonly ICharacterCommandSender _commands;
        private readonly ContentAssetIndex _assets;
        private readonly SlotLooks _looks;
        private readonly WindowStack _windows;
        private readonly Rejections _rejections;
        private readonly Controls _controls;
        private readonly KeyNames _keys;
        private readonly UiConfig _config;
        private readonly UiDrag _drag;
        // The switches sent since the last tick: a double click is one switch, not one on and one off.
        private readonly TickHold<(Entity Character, ContentId Skill)> _switched;
        // By PersistentId; a character not in it is on the first page.
        private readonly Dictionary<ulong, int> _pages = new Dictionary<ulong, int>();
        private InputAction[]? _slotKeys;
        private float _now;
        private float _rejectionEnd;
        private float _cooldownEnd;
        // Whose cooldown message shows.
        private Entity _cooling;

        public BottomBarController(BottomBarView view, BottomBarReader reader, CharacterOrders orders, Aiming aiming, ICharacterCommandSender commands, ContentAssetIndex assets, SlotLooks looks, WindowStack windows, Rejections rejections, Controls controls, KeyNames keys, UiConfig config, UiDrag drag, TickClock clock)
        {
            _view = view;
            _reader = reader;
            _orders = orders;
            _aiming = aiming;
            _commands = commands;
            _assets = assets;
            _looks = looks;
            _windows = windows;
            _rejections = rejections;
            _controls = controls;
            _keys = keys;
            _config = config;
            _drag = drag;
            _switched = new TickHold<(Entity Character, ContentId Skill)>(clock);
            view.SlotUsed = UseSlot;
            view.SlotLooped = ToggleLoop;
            view.DragStarted = StartDrag;
            MakeTargets();
            view.PageTurned = TurnPage;
            view.ArrowHovered = OnArrowHovered;
            view.LockToggled = ToggleLock;
            view.AutoToggled = () => _orders.ToggleAuto(Shown.Character);
            view.WindowAsked = id => _windows.Toggle(id, Shown.Character);
            view.ShowLock(IsLocked);
            view.PutLinesOver(windows.Layer);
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

        /// <summary>A slot's drag goes on while the layout may be changed and the bar shows the same character.</summary>
        public bool IsStillValid => !IsLocked && _drag.Payload.Character == Shown.Character;

        /// <summary>Once the input has started: the window buttons' and the switch's tooltips name their keys.</summary>
        public void NameKeys()
        {
            var actions = _controls.Actions;
            if (actions != null)
            {
                _view.NameKeys(_keys.Of(actions.Ui.OpenInventory), _keys.Of(actions.Ui.OpenSkills), _keys.Of(actions.Ui.OpenStats), _keys.Of(actions.World.ToggleAuto));
            }
        }

        /// <summary>Every frame, after the presentation.</summary>
        public void Refresh(float unscaledTime)
        {
            _now = unscaledTime;
            // Before the new reading: a key, like a click, acts on what the player saw.
            ReadKeys();
            _reader.Read();
            StopLostAim();
            _view.Draw(_reader.Snapshot, Page, PageCount);
            _view.ShowAimed(FindAimed());
            _view.ShowWindowButtons(!Shown.IsEmpty, _windows.CanOpen(WindowId.Inventory), _windows.CanOpen(WindowId.Stats), _windows.CanOpen(WindowId.Skills));
            _view.Animate(unscaledTime);
            ShowRejection();
            HideOldCooldown();
        }

        /// <summary>
        /// Uses a slot by hand: a left click or its key. An empty or missing slot sends nothing; nor does one that isn't
        /// ready, which says how long it still cools down, also when it lacks only mana, which comes back meanwhile. One that
        /// can't be used anyway is sent, for the simulation to say why. A skill that goes to a place or is used on one enemy or one
        /// ally, and a skill or a scroll that raises while a body lies here, is aimed first (<see cref="Aiming"/>), and the same
        /// slot again does nothing: only a click in the world uses it. Any other goes at once, and a skill aimed meanwhile stays
        /// aimed. A toggle is switched instead, also on autobattle and in the hub.
        /// </summary>
        public void UseSlot(int place)
        {
            if (!TryGetFilled(place, out int index, out var slot) || _aiming.IsAt(Shown.Character, index))
            {
                return;
            }

            if (slot.Toggle != ToggleState.None)
            {
                SwitchToggle(slot);
            }
            else if (slot.IsReady && _aiming.IsAimed(slot.Content))
            {
                _aiming.Begin(Shown.Character, index, slot.Content);
            }
            else if (slot.SecondsLeft == 0 || IsBlocked(slot))
            {
                _orders.UseSlot(Shown.Character, index, slot.Content, default);
            }
            else if (_orders.TakesOrders(Shown.Character))
            {
                ShowCooldown(slot);
            }
        }

        public bool IsOver(GameObject hovered)
        {
            return hovered.transform.IsChildOf(_view.transform);
        }

        /// <summary>A slot let go off the bar is cleared, if it still holds what was dragged.</summary>
        public void Ended(in DragPayload payload, DragEnd end)
        {
            if (end == DragEnd.Elsewhere && payload.Slot < Shown.Slots.Count && Holds(payload.Slot, payload.BarSlot))
            {
                _commands.SetSkillBarSlot(payload.Character, payload.Slot, default, default, false);
            }
        }

        /// <summary>Waiting for its cooldown or mana doesn't help: no item left, a stun or a requirement not met.</summary>
        private bool IsBlocked(in BottomBarSlot slot)
        {
            return slot.IsStunned || slot.Availability == SkillAvailability.Blocked;
        }

        /// <summary>
        /// The aiming ends once its slot, or its item in the bag, can't be used any more, or no body is left to raise with it.
        /// That, no item left, a stun, other gear or too little mana is said as a refusal is. A slot's skill that cools down, since
        /// a use that waited has gone off, shows it on its slot; for an item of the bag, which need not be on the bar, it is said.
        /// </summary>
        private void StopLostAim()
        {
            if (!_aiming.IsOn || _aiming.Character != Shown.Character)
            {
                return;
            }

            bool isFromBag = _aiming.Slot == null;
            // Whoever began the aiming found the item ready, and it changes only with what the reader walks for.
            bool isUnchanged = isFromBag && !_reader.HasWalked;
            BottomBarSlot slot = default;
            if (!isUnchanged && !TryGetAimed(out slot))
            {
                return;
            }

            bool isReady = isUnchanged || slot.IsReady;
            if (isReady && _aiming.HasTarget)
            {
                return;
            }

            _aiming.Lose();
            if (isReady)
            {
                SayLine(HandUseRefusal.NobodyToRaise);
            }
            else if (IsBlocked(slot))
            {
                SayLine(BlockedReason(slot));
            }
            else if (slot.SecondsLeft == 0)
            {
                SayLine(Mana.NotEnough);
            }
            else if (isFromBag)
            {
                SayLine(HandUseRefusal.NotReady);
            }
        }

        /// <summary>The aimed slot as the bar shows it, or the item aimed from the bag as a slot would show it.</summary>
        private bool TryGetAimed(out BottomBarSlot slot)
        {
            if (_aiming.Slot is not int index)
            {
                return _reader.TryReadItem(_aiming.Character, _aiming.ItemId, out slot);
            }

            bool isSlot = index < Shown.Slots.Count;
            slot = isSlot ? Shown.Slots[index] : default;
            return isSlot;
        }

        /// <summary>What the simulation says for a use of a blocked slot, in its order.</summary>
        private string BlockedReason(in BottomBarSlot slot)
        {
            if (!slot.ItemId.IsNone && slot.Count == 0)
            {
                return HandUseRefusal.NoneLeft;
            }

            return slot.IsStunned ? HandUseRefusal.Stunned : SkillRequirements.NotMet;
        }

        /// <summary>The place of the aimed slot; null when none is aimed or it is on another page.</summary>
        private int? FindAimed()
        {
            if (_aiming.Slot is not int index || !_aiming.IsAt(Shown.Character, index))
            {
                return null;
            }

            int place = index - _view.SlotIndex(Page, 0);
            return place >= 0 && place < SlotsPerPage ? place : null;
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
                if (_controls.IsPressed(_slotKeys[i]))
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

        /// <summary>A right click on a place; while a skill is aimed it only ends the aiming, whatever the slot holds.</summary>
        private void ToggleLoop(int place)
        {
            if (_aiming.TryCancel())
            {
                return;
            }

            if (!TryGetFilled(place, out int index, out var slot))
            {
                return;
            }

            if (slot.Toggle != ToggleState.None)
            {
                SayLine(SkillBarFit.ToggleLooped);
            }
            else
            {
                _commands.SetSkillBarSlot(Shown.Character, index, slot.SkillId, slot.ItemId, !slot.IsLooped);
            }
        }

        /// <summary>Off goes on; on and asleep, which is switched on too, go off. The simulation refuses what can't be, and says why.</summary>
        private void SwitchToggle(in BottomBarSlot slot)
        {
            var key = (Shown.Character, slot.SkillId);
            if (!_switched.IsHeld(key))
            {
                _commands.SwitchToggle(Shown.Character, slot.SkillId, slot.Toggle == ToggleState.Off);
                _switched.Hold(key);
            }
        }

        private void TurnPage(int step)
        {
            if (!Shown.IsEmpty)
            {
                _pages[Shown.Id] = math.clamp(Page + step, 0, PageCount - 1);
            }
        }

        /// <summary>Something the bar takes, dragged over a page arrow, turns the page, so it can be dropped there.</summary>
        private void OnArrowHovered(int step)
        {
            if (Takes(_drag.Payload))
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

            _drag.Start(this, _view.Slots[place].gameObject, new DragPayload(Shown.Character, index, slot.Content), _looks.IconOf(slot.SkillId, slot.ItemId));
        }

        /// <summary>A target per place; they live as long as the bar.</summary>
        private void MakeTargets()
        {
            var targets = new List<SlotTarget>();
            for (int i = 0; i < _view.Slots.Count; i++)
            {
                targets.Add(new SlotTarget(this, i));
                _drag.Add(targets[i]);
            }

            _view.Dropped = place => _drag.DropOn(targets[place]);
        }

        private bool Accepts(int place, in DragPayload payload)
        {
            return Takes(payload) && TryGetSlot(place, out int index, out _) && !(payload.Kind == DragKind.BarSlot && payload.Slot == index);
        }

        /// <summary>Whether some slot of the bar takes it now.</summary>
        private bool Takes(in DragPayload payload)
        {
            return !IsLocked && Suits(payload);
        }

        /// <summary>A slot of the shown character's skill bar, or a consumable or a skill of it that can be put there.</summary>
        private bool Suits(in DragPayload payload)
        {
            if (payload.Character != Shown.Character)
            {
                return false;
            }

            return payload.Kind switch
            {
                DragKind.BarSlot => true,
                DragKind.Item => _assets.TryGetItem(payload.ItemId, out var item) && item.Kind == ItemKind.Consumable,
                DragKind.Skill => _assets.TryGetSkill(payload.SkillId, out var skill) && !skill.IsPassive,
                _ => false,
            };
        }

        private void Drop(int place, in DragPayload payload)
        {
            if (IsLocked && Suits(payload))
            {
                SayLine(LockedLine);
            }
            else if (Accepts(place, payload) && TryGetSlot(place, out int index, out var target))
            {
                if (payload.Kind == DragKind.BarSlot)
                {
                    Move(payload, index, target);
                }
                else
                {
                    Put(payload, index);
                }
            }
        }

        /// <summary>The dragged slot moves to an empty one and swaps with a filled one.</summary>
        private void Move(in DragPayload payload, int index, in BottomBarSlot target)
        {
            if (target.IsEmpty)
            {
                _commands.SetSkillBarSlot(payload.Character, index, payload.BarSlot.SkillId, payload.BarSlot.ItemId, payload.BarSlot.IsLooped);
            }
            else
            {
                _commands.SwapSkillBarSlots(payload.Character, payload.Slot, payload.BarSlot, index, target.Content);
            }
        }

        /// <summary>The item or skill goes into a slot; one that is on the bar already moves there with its loop.</summary>
        private void Put(in DragPayload payload, int index)
        {
            var put = new SkillBarSlot { SkillId = payload.SkillId, ItemId = payload.ItemId };
            for (int i = 0; i < Shown.Slots.Count; i++)
            {
                if (Holds(i, put))
                {
                    if (i == index)
                    {
                        return;
                    }

                    put.IsLooped = Shown.Slots[i].IsLooped;
                }
            }

            _commands.SetSkillBarSlot(payload.Character, index, put.SkillId, put.ItemId, put.IsLooped);
        }

        private bool Holds(int index, in SkillBarSlot slot)
        {
            return Shown.Slots[index].SkillId == slot.SkillId && Shown.Slots[index].ItemId == slot.ItemId;
        }

        /// <summary>A drag under way is off once the lock closes.</summary>
        private void ToggleLock()
        {
            IsLocked = !IsLocked;
            _drag.Sync();
            _view.ShowLock(IsLocked);
        }

        /// <summary>A line over the bar, as a refusal's.</summary>
        private void SayLine(string reason)
        {
            _rejectionEnd = _now + _config.RejectionSeconds;
            _view.ShowRejection(reason);
        }

        private void ShowRejection()
        {
            if (_rejections.IsNew)
            {
                SayLine(_rejections.Reasons[_rejections.Reasons.Count - 1]);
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
            _view.ShowCooldown(slot.ItemId.IsNone ? Shown.User.NameOf(slot.SkillId, _assets) : _assets.ItemName(slot.ItemId), slot.SecondsLeft);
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

        /// <summary>The slot at a place, as something dragged finds it.</summary>
        private sealed class SlotTarget : IDropTarget
        {
            private readonly BottomBarController _bar;
            private readonly int _place;

            public SlotTarget(BottomBarController bar, int place)
            {
                _bar = bar;
                _place = place;
            }

            public bool Accepts(in DragPayload payload)
            {
                return _bar.Accepts(_place, payload);
            }

            public void Light(bool isLit)
            {
                _bar._view.Slots[_place].ShowLit(isLit);
            }

            public void Drop(in DragPayload payload)
            {
                _bar.Drop(_place, payload);
            }
        }
    }
}
