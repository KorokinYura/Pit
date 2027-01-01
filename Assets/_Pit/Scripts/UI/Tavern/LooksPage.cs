using System;
using Pit.Commands;
using Pit.Presentation.Input;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.UI.Common;
using Unity.Entities;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// The tavern window's Appearance tab (decision 53, named Looks in code), the <see cref="TavernController"/>'s for one
    /// opening: the living characters in the hub, one chosen (the first row at first, and when the chosen one leaves the
    /// hub), drawn in its own equipment without the helmet, its look in an editor of its own with the body fixed (a hired
    /// character's body never changes, Yura 2026-12-18), so Hire's rolled look never leaks into it nor its into Hire's.
    /// Choosing a character, or coming back to the tab, loads the character's look and drops an unapplied change silently;
    /// a look the character gets elsewhere is followed while the editor holds no change. Reset puts the character's look
    /// back; Apply, on while the editor's look differs, sends it once and is held until a tick has run. When the hold lets
    /// go, the character's look equal to the one sent says "Look changed: &lt;name&gt;."; otherwise the newest of a look
    /// change's own refusals the window sees is said, and the editor keeps the change. An empty list says so and blanks the
    /// editor and the drawing. A look change is free (Yura, 2026-12-17): no rule beyond SetAppearanceSystem's. Dismiss asks
    /// <see cref="DismissRule"/> once a tick, off with its reason in the tooltip, then the player in the shared dialog; Yes
    /// asks the rule again for the character the dialog named, whoever is chosen by then, and sends that one.
    /// </summary>
    public sealed class LooksPage
    {
        private readonly TavernView _view;
        private readonly TavernReader _reader;
        private readonly ICharacterCommandSender _sender;
        private readonly Rejections _rejections;
        private readonly TickHold<Entity> _hold;
        private readonly TickClock _clock;
        private readonly ConfirmDialog _confirm;
        private readonly DismissReader _dismissals;
        private readonly TickHold<Entity> _dismissHold;
        private readonly OwnReasons _dismissReasons = new OwnReasons(RosterRefusals.DismissGone, RosterRefusals.DismissAway, LocationRefusals.HubClosed, RosterRefusals.DismissReentering, RosterRefusals.DismissDead, RosterRefusals.DismissLast, RosterRefusals.DismissNoRoom);
        private readonly WindowLine _line;
        private readonly OwnReasons _own = new OwnReasons(RosterRefusals.UnknownLook, RosterRefusals.LookTwice, RosterRefusals.NotACharacter, RosterRefusals.BodyFixed);
        private readonly int _helmet = default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet);
        // What the drawing wears: the chosen one's equipment with the helmet slot empty.
        private EquipmentSlot[] _worn = Array.Empty<EquipmentSlot>();
        // Whose worn slots, at which of its versions, _worn holds.
        private HubCharacter? _wornOf;
        private uint _wornVersion;
        private HubCharacter? _chosen;
        // The character's look as last loaded into the editor or followed; to be loaded again when false.
        private Appearance _loaded;
        private bool _isLoaded;
        // The rows' version: the list's, or the chosen one, changed.
        private uint _rowsVersion;
        private uint _hubVersion;
        private Entity _rowsChosen;
        // The look change sent and not decided yet.
        private Entity _sentTo;
        private string _sentName = "";
        private Appearance _sentLook;
        private bool _isWaiting;
        // The rule's answer for the chosen one and its words, asked again on a new tick or another choice.
        private DismissCheck _dismissCheck;
        private string _whyNoDismiss = "";
        private uint _askedAt;
        private Entity _askedFor;
        // The dismissal sent and not decided yet.
        private Entity _dismissed;
        private string _dismissedName = "";
        private bool _isDismissing;

        public LooksPage(TavernView view, TavernReader reader, ICharacterCommandSender sender, TickClock clock, Rejections rejections, UiConfig config, ConfirmDialog confirm, DismissReader dismissals)
        {
            _view = view;
            _reader = reader;
            _sender = sender;
            _rejections = rejections;
            _clock = clock;
            _confirm = confirm;
            _dismissals = dismissals;
            _hold = new TickHold<Entity>(clock);
            _dismissHold = new TickHold<Entity>(clock);
            _line = new WindowLine(config);
            Editor = new LookEditor(reader.Options, isBodyFixed: true);
        }

        /// <summary>The look Looks' editor changes.</summary>
        public LookEditor Editor { get; }

        /// <summary>The chosen character; none while the hub is empty or before the tab was shown.</summary>
        public Entity Chosen => _chosen?.Character ?? Entity.Null;

        public Appearance Look => Editor.Look;

        /// <summary>The tab is shown again: the chosen one's look is loaded at the next frame, an unapplied change dropped.</summary>
        public void Enter()
        {
            _isLoaded = false;
        }

        /// <summary>The frame's time, before anything is said.</summary>
        public void Advance(float now)
        {
            _line.Advance(now);
        }

        /// <summary>A listed character chosen: its look loaded, an unapplied change dropped.</summary>
        public void Choose(Entity character)
        {
            var listed = Find(character);
            if (listed == null)
            {
                return;
            }

            ChooseListed(listed);
        }

        /// <summary>The chosen character's look back in the editor.</summary>
        public void Reset()
        {
            if (_chosen != null)
            {
                Editor.Show(_chosen.Look);
            }
        }

        /// <summary>The editor's look sent once for the chosen character while nothing is held and it differs from the character's.</summary>
        public void Apply()
        {
            if (_chosen == null || _hold.IsAny || Editor.Look.Equals(_chosen.Look))
            {
                return;
            }

            _sentTo = _chosen.Character;
            _sentName = _chosen.Name;
            _sentLook = Editor.Look;
            _sender.SetAppearance(_sentTo, _sentLook);
            _hold.Hold(_sentTo);
            _isWaiting = true;
            _view.DrawLooksButtons(true, false);
        }

        /// <summary>Asks the player whether the chosen character shall go, while the simulation would take it and nothing is held.</summary>
        public void AskToDismiss()
        {
            if (_chosen == null || _dismissHold.IsAny || _dismissals.Check(_chosen.Character, _reader.Snapshot.Value.CharacterCount) != DismissCheck.Allowed)
            {
                return;
            }

            // The one asked about: another may be chosen by the answer.
            var character = _chosen.Character;
            string name = _chosen.Name;
            _confirm.Ask(_view, DismissQuestion.Title, new DismissQuestion().Of(name, _chosen.Level, _chosen.ClassName), () => Dismiss(character, name));
        }

        /// <summary>The sent orders, once their holds let go (on either tab): first the look change, then the dismissal.</summary>
        public void Decide()
        {
            DecideLook();
            DecideDismissal();
        }

        /// <summary>
        /// The sent look change: the character wearing the look sent says so; otherwise
        /// the change's own words among the tick's rejections (none when they were lost in a frame that ran several ticks).
        /// </summary>
        private void DecideLook()
        {
            if (!_isWaiting || _hold.IsAny)
            {
                return;
            }

            _isWaiting = false;
            if (_reader.TryLookOf(_sentTo, out var look) && look.Equals(_sentLook))
            {
                _line.Say(TavernTexts.LookChanged + _sentName + ".", true);
                return;
            }

            _line.Say(_own.NewestIn(_rejections.Reasons) ?? "", false);
        }

        /// <summary>The sent dismissal: the character gone says so; otherwise the dismissal's own words among the tick's rejections.</summary>
        private void DecideDismissal()
        {
            if (!_isDismissing || _dismissHold.IsAny)
            {
                return;
            }

            _isDismissing = false;
            if (!_reader.TryLookOf(_dismissed, out _))
            {
                _line.Say(TavernTexts.Dismissed + _dismissedName + ".", true);
                return;
            }

            _line.Say(_dismissReasons.NewestIn(_rejections.Reasons) ?? "", false);
        }

        /// <summary>The player's Yes. The world may have changed under the question: what the simulation would refuse now is said, not sent.</summary>
        private void Dismiss(Entity character, string name)
        {
            var check = _dismissals.Check(character, _reader.Snapshot.Value.CharacterCount);
            if (check != DismissCheck.Allowed)
            {
                _line.Say(new DismissRule().ReasonOf(check).ToString(), false);
                return;
            }

            _dismissed = character;
            _dismissedName = name;
            _sender.Dismiss(character);
            _dismissHold.Hold(character);
            _isDismissing = true;
            _view.DrawDismiss(false, "");
        }

        /// <summary>One frame on Looks: the hub read, the chosen one kept or the first chosen, then everything drawn that changed.</summary>
        public void Frame(float now)
        {
            _reader.ReadHub();
            var hub = _reader.Hub;
            var current = _chosen == null ? null : Find(_chosen.Character);
            if (current != null)
            {
                // The same character, listed again after it left and came back.
                _chosen = current;
            }
            else
            {
                if (hub.Count > 0)
                {
                    ChooseListed(hub[0]);
                }
                else
                {
                    _chosen = null;
                }
            }

            if (_reader.HubVersion != _hubVersion || Chosen != _rowsChosen)
            {
                _hubVersion = _reader.HubVersion;
                _rowsChosen = Chosen;
                _rowsVersion++;
            }

            _view.DrawHub(hub, Chosen, _rowsVersion);
            _view.DrawLooksBlank(_chosen == null);
            if (_chosen != null)
            {
                Load(_chosen);
                _view.LookRows.Draw(Editor.Look, _reader.Options);
                _view.DrawPlate(_chosen.Name);
                _view.Look.Show(_chosen.ClassId, Editor.Look, Worn(), false, now);
            }

            bool isChanged = _chosen != null && !Editor.Look.Equals(_chosen.Look);
            _view.DrawLooksButtons(isChanged, isChanged && !_hold.IsAny);
            DrawDismiss();
            _view.DrawLooksMessage(_line.Text, _line.IsSuccess);
        }

        /// <summary>Off for no one and while a dismissal is held, or with the rule's reason while the simulation would refuse it.</summary>
        private void DrawDismiss()
        {
            if (_chosen == null || _dismissHold.IsAny)
            {
                _view.DrawDismiss(false, "");
                return;
            }

            if (_askedFor != _chosen.Character || _askedAt != _clock.Tick)
            {
                _askedFor = _chosen.Character;
                _askedAt = _clock.Tick;
                var check = _dismissals.Check(_askedFor, _reader.Snapshot.Value.CharacterCount);
                if (check != _dismissCheck)
                {
                    _dismissCheck = check;
                    _whyNoDismiss = check == DismissCheck.Allowed ? "" : new DismissRule().ReasonOf(check).ToString();
                }
            }

            _view.DrawDismiss(_dismissCheck == DismissCheck.Allowed, _whyNoDismiss);
        }

        private void ChooseListed(HubCharacter listed)
        {
            _chosen = listed;
            _isLoaded = false;
        }

        /// <summary>The character's look into the editor when it is to be loaded, or when it changed while the editor held no change.</summary>
        private void Load(HubCharacter chosen)
        {
            if (!_isLoaded)
            {
                _isLoaded = true;
                _loaded = chosen.Look;
                Editor.Show(chosen.Look);
                return;
            }

            if (!chosen.Look.Equals(_loaded))
            {
                if (Editor.Look.Equals(_loaded))
                {
                    Editor.Show(chosen.Look);
                }

                _loaded = chosen.Look;
            }
        }

        /// <summary>The chosen one's worn slots as the hub read keeps them, the helmet slot left empty (decision 46); copied when it changed.</summary>
        private ReadOnlySpan<EquipmentSlot> Worn()
        {
            var chosen = _chosen!;
            if (chosen != _wornOf || chosen.Version != _wornVersion)
            {
                _wornOf = chosen;
                _wornVersion = chosen.Version;
                var worn = chosen.Worn;
                if (_worn.Length != worn.Length)
                {
                    _worn = new EquipmentSlot[worn.Length];
                }

                worn.CopyTo(_worn);
                if (_helmet < _worn.Length)
                {
                    _worn[_helmet].ItemId = default;
                }
            }

            return _worn;
        }

        private HubCharacter? Find(Entity character)
        {
            var hub = _reader.Hub;
            for (int i = 0; i < hub.Count; i++)
            {
                if (hub[i].Character == character)
                {
                    return hub[i];
                }
            }

            return null;
        }
    }
}
