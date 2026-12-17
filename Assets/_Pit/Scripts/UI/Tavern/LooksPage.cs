using System;
using Pit.Commands;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.UI.Common;
using Unity.Entities;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// The tavern window's Looks tab (decision 53), the <see cref="TavernController"/>'s for one opening: the living
    /// characters in the hub, one chosen (the first row at first, and when the chosen one leaves the hub), drawn in its own
    /// equipment without the helmet, its look in an editor of its own, so Hire's rolled look never leaks into it nor its
    /// into Hire's. Choosing a character, or coming back to the tab, loads the character's look and drops an unapplied
    /// change silently; a look the character gets elsewhere is followed while the editor holds no change. Reset puts the
    /// character's look back; Apply, on while the editor's look differs, sends it once and is held until a tick has run. When
    /// the hold lets go, the character's look equal to the one sent says "Look changed: &lt;name&gt;."; otherwise the newest
    /// of a look change's own refusals the window sees is said, and the editor keeps the change. An empty list says so and
    /// blanks the editor and the drawing. A look change is free (Yura, 2026-12-17): no rule beyond SetAppearanceSystem's.
    /// </summary>
    public sealed class LooksPage
    {
        private readonly TavernView _view;
        private readonly TavernReader _reader;
        private readonly ICharacterCommandSender _sender;
        private readonly Rejections _rejections;
        private readonly TickHold<Entity> _hold;
        private readonly WindowLine _line;
        private readonly OwnReasons _own = new OwnReasons(RosterRefusals.UnknownLook, RosterRefusals.LookTwice, RosterRefusals.NotACharacter);
        private readonly int _helmet = default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet);
        // What the drawing wears: the chosen one's equipment with the helmet slot empty.
        private EquipmentSlot[] _worn = Array.Empty<EquipmentSlot>();
        private ItemsReader? _items;
        private uint _itemsVersion;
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

        public LooksPage(TavernView view, TavernReader reader, ICharacterCommandSender sender, TickClock clock, Rejections rejections, UiConfig config)
        {
            _view = view;
            _reader = reader;
            _sender = sender;
            _rejections = rejections;
            _hold = new TickHold<Entity>(clock);
            _line = new WindowLine(config);
            Editor = new LookEditor(reader.Options);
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

        /// <summary>
        /// The sent look change, once its hold let go (on either tab): the character wearing the look sent says so; otherwise
        /// the change's own words among the tick's rejections (none when they were lost in a frame that ran several ticks).
        /// </summary>
        public void Decide()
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
                    _items = null;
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
                _view.DrawEditor(Editor.Look, _reader.Options);
                _view.DrawPlate(_chosen.Name);
                _view.Look.Show(_chosen.ClassId, Editor.Look, Worn(), false, now);
            }

            bool isChanged = _chosen != null && !Editor.Look.Equals(_chosen.Look);
            _view.DrawLooksButtons(isChanged, isChanged && !_hold.IsAny);
            _view.DrawLooksMessage(_line.Text, _line.IsSuccess);
        }

        private void ChooseListed(HubCharacter listed)
        {
            if (listed != _chosen)
            {
                _chosen = listed;
                _items = null;
            }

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

        /// <summary>The chosen one's equipment from its own items read, the helmet slot left empty (decision 46).</summary>
        private ReadOnlySpan<EquipmentSlot> Worn()
        {
            bool isNew = _items == null;
            _items ??= _reader.ItemsOf(_chosen!.Character);
            _items.Read();
            var snapshot = _items.Snapshot;
            if (isNew || snapshot.Version != _itemsVersion)
            {
                _itemsVersion = snapshot.Version;
                var worn = snapshot.Value.Worn;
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
