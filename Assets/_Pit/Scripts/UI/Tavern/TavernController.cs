using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using Random = Unity.Mathematics.Random;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// The tavern window (decisions 45 to 53), a global building window opened by the tavern and by a new game, on Hire.
    /// Each opening starts on Hire with a new random name (from the body's list of names) and look, the first class that
    /// can be the first character chosen while no one is hired, else the first class. The editor (<see cref="LookEditor"/>)
    /// changes the body, the hairstyle, the beard and the skin tone; Random look rolls a new valid look (on Appearance,
    /// with the character's body: a hired character's body never changes, Yura 2026-12-18); the die draws another name
    /// (never the one shown, while the list has two or more); a body change redraws a name the die or the opening drew and
    /// keeps a typed one. Hire asks the simulation's <see cref="HireRule"/> through the read: off with its reason in the
    /// tooltip; on, it sends the trimmed name, the class and the look once and is held until a tick has run. The plate
    /// under the drawing shows that trimmed name. When the hold lets go, a character hired since with the sent name says
    /// "Hired: &lt;name&gt;." and a new name and look are rolled; otherwise the newest of the hire's own refusals the
    /// window sees is said, and the editor keeps what it had. The window's randomness is its own (a seed from its factory),
    /// never the simulation's. It closes itself when the view leaves the hub view. Appearance (decision 53, Looks in code)
    /// is its <see cref="LooksPage"/>, with an editor of its own; a frame reads and draws only the tab shown, and each tab
    /// decides its own sent command whichever is shown. The editor's controls change the shown tab's look.
    /// </summary>
    public sealed class TavernController : IWindow, IOpensOnTab
    {
        private readonly TavernView _view;
        private readonly TavernReader _reader;
        private readonly TavernNames _names;
        private readonly ISimCommandSender _sender;
        private readonly Rejections _rejections;
        private readonly WatchedLocation _watched;
        private readonly IWindowOpener _windows;
        private readonly PortraitLook _portrait;
        private readonly LookEditor _editor;
        private readonly TickHold<ContentId> _hold;
        private readonly WindowLine _line;
        private readonly OwnReasons _own = new OwnReasons(RosterRefusals.NoName, RosterRefusals.UnknownClass, RosterRefusals.NotStarter, RosterRefusals.UnknownLook, RosterRefusals.NoGold);
        // HireRule's words per refusal, each made once: the same words as the simulation's.
        private string? _noName;
        private string? _unknownClass;
        private string? _notStarter;
        private string? _unknownLook;
        private string? _noGold;
        private readonly System.Func<ClassFacts, string> _reasonOf;
        private Random _random;
        private ContentId _chosen;
        private bool _isRolled;
        // The name the die or the opening drew; a typed name differs from it.
        private string _drawnName = "";
        // The name field's text as last turned into a name, and that name.
        private string? _nameText;
        private FixedString64Bytes _name;
        // The name as Hire sends it and "Hired: <name>." says it: trimmed.
        private string _plateName = "";
        private float _now;
        // The hire sent and not decided yet.
        private FixedString64Bytes _sentName;
        private ulong _sentAfter;
        private bool _isWaiting;
        private bool _isClosed;

        /// <param name="seed">The window's own randomness: its names and looks.</param>
        public TavernController(TavernView view, TavernReader reader, TavernNames names, TickClock clock, ISimCommandSender sender, ICharacterCommandSender characters, Rejections rejections, WatchedLocation watched, UiConfig config, IWindowOpener windows, uint seed)
        {
            _view = view;
            _reader = reader;
            _names = names;
            _sender = sender;
            _rejections = rejections;
            _watched = watched;
            _windows = windows;
            _portrait = view.Look;
            _editor = new LookEditor(reader.Options, isBodyFixed: false);
            Looks = new LooksPage(view, reader, characters, clock, rejections, config);
            _hold = new TickHold<ContentId>(clock);
            _line = new WindowLine(config);
            // CreateFromIndex hashes the index and takes any value but uint.MaxValue.
            _random = Random.CreateFromIndex(seed == uint.MaxValue ? seed - 1 : seed);
            _reasonOf = ReasonOf;

            view.TabClicked = ShowTab;
            view.ClassClicked = Choose;
            view.DieClicked = DrawName;
            view.BodyClicked = body => Edit(editor => editor.SetBody(body));
            view.HairClicked = step => Edit(editor => editor.StepHair(step));
            view.BeardClicked = step => Edit(editor => editor.StepBeard(step));
            view.SkinClicked = tone => Edit(editor => editor.ChooseSkin(tone));
            view.RandomClicked = () => Edit(editor => editor.Show(Roll(editor)));
            view.HireClicked = Hire;
            view.CharacterClicked = character => Act(() => Looks.Choose(character));
            view.ResetClicked = () => Act(Looks.Reset);
            view.ApplyClicked = () => Act(Looks.Apply);
            Frame();
        }

        public WindowId Id => WindowId.Tavern;

        public WindowKind Kind => WindowKind.Global;

        public Entity Character => Entity.Null;

        /// <summary>The Looks tab's own state.</summary>
        public LooksPage Looks { get; }

        /// <summary>The look the editor shows.</summary>
        public Appearance Look => _editor.Look;

        /// <summary>The chosen class; none before the content is read.</summary>
        public ContentId Chosen => _chosen;

        public void Refresh(float now)
        {
            if (!_watched.IsHub)
            {
                _windows.Close(this);
                return;
            }

            _now = now;
            _line.Advance(now);
            Looks.Advance(now);
            Frame();
        }

        public void Close()
        {
            _isClosed = true;
        }

        /// <summary>The tavern and a new game open it on Hire, also when it was open on Looks (decision 45).</summary>
        public void ShowOpeningTab()
        {
            ShowTab(TavernTab.Hire);
        }

        /// <summary>Shows a tab, as its own tab's click does.</summary>
        public void ShowTab(TavernTab tab)
        {
            if (_isClosed)
            {
                return;
            }

            if (tab == TavernTab.Looks && _view.Tab != tab)
            {
                Looks.Enter();
            }

            _view.ShowTab(tab);
            Frame();
        }

        /// <summary>One frame: the read, the first roll, both tabs' sent commands decided, then the shown tab's frame.</summary>
        private void Frame()
        {
            _reader.Read();
            if (!_isRolled && _reader.HasContent)
            {
                _isRolled = true;
                _editor.Show(_reader.Roll(_random.NextUInt()));
                DrawName();
            }

            Decide();
            Looks.Decide();
            if (_view.Tab == TavernTab.Looks)
            {
                Looks.Frame(_now);
                return;
            }

            FrameHire();
        }

        /// <summary>Hire's frame: the class chosen, then everything drawn that changed.</summary>
        private void FrameHire()
        {
            var read = _reader.Snapshot.Value;
            var chosen = ChosenOf(read.Classes, read.HiredCount);
            _chosen = chosen?.Id ?? default;
            _view.DrawClasses(read.Classes, _chosen, _reader.Snapshot.Version, _reasonOf);
            _view.DrawClass(chosen);
            _view.DrawEditor(_editor.Look, _reader.Options);
            ReadName(_view.Name.Text);
            _view.DrawPlate(_plateName);
            if (chosen != null)
            {
                _portrait.Show(chosen.Id, _editor.Look, chosen.Equipment, false, _now);
            }

            if (read.HasEconomy)
            {
                var economy = read.Economy;
                long cost = economy.CalculateHireCost(read.HiredCount);
                _view.DrawPrice(cost, read.Gold < cost, economy.FreeHiresLeft(read.HiredCount));
            }

            DrawHire();
            _view.DrawMessage(_line.Text, _line.IsSuccess);
        }

        /// <summary>The chosen class while it is listed; else the first that can be the first character while no one is hired, else the first.</summary>
        private ClassFacts? ChosenOf(IReadOnlyList<ClassFacts> classes, int hiredCount)
        {
            ClassFacts? first = null;
            for (int i = 0; i < classes.Count; i++)
            {
                if (classes[i].Id == _chosen)
                {
                    return classes[i];
                }

                if (first == null && (hiredCount > 0 || classes[i].IsStarter))
                {
                    first = classes[i];
                }
            }

            return first ?? (classes.Count > 0 ? classes[0] : null);
        }

        /// <summary>A class's reason it can't be the first character now; empty while it can or someone is hired.</summary>
        private string ReasonOf(ClassFacts facts)
        {
            return _reader.Snapshot.Value.HiredCount == 0 && !facts.IsStarter ? WordsOf(HireCheck.NotStarter) : "";
        }

        /// <summary>The name field's text turned into a name, and the plate's trimmed name, when the text changed.</summary>
        private void ReadName(string text)
        {
            if (ReferenceEquals(text, _nameText))
            {
                return;
            }

            _nameText = text;
            _name = default;
            _name.CopyFromTruncated(text);
            _plateName = new CharacterNames().Trim(_name).ToString();
        }

        /// <summary>Off while a hire is held, or with HireRule's reason in its tooltip while the simulation would refuse it.</summary>
        private void DrawHire()
        {
            if (_hold.IsAny || _chosen.IsNone)
            {
                _view.DrawHire(false, "");
                return;
            }

            var answer = _reader.Check(_name, _chosen, _editor.Look);
            _view.DrawHire(answer == HireCheck.Allowed, WordsOf(answer));
        }

        /// <summary>The answer's words, empty for Allowed.</summary>
        private string WordsOf(HireCheck answer)
        {
            return answer switch
            {
                HireCheck.Allowed => "",
                HireCheck.NoName => _noName ??= ReasonText(answer),
                HireCheck.UnknownClass => _unknownClass ??= ReasonText(answer),
                HireCheck.NotStarter => _notStarter ??= ReasonText(answer),
                HireCheck.UnknownLook => _unknownLook ??= ReasonText(answer),
                HireCheck.NoGold => _noGold ??= ReasonText(answer),
                // A refusal added later and not cached here: still its words.
                _ => ReasonText(answer),
            };
        }

        private string ReasonText(HireCheck answer)
        {
            return new HireRule().ReasonOf(answer).ToString();
        }

        /// <summary>
        /// The sent hire, once its hold let go: hired (a character with the sent name and a newer id exists) says so and rolls
        /// a new name and look; otherwise the hire's own words among the tick's rejections (none when they were lost in a
        /// frame that ran several ticks).
        /// </summary>
        private void Decide()
        {
            if (!_isWaiting || _hold.IsAny)
            {
                return;
            }

            _isWaiting = false;
            if (_reader.IsHired(_sentAfter, _sentName))
            {
                _line.Say(TavernTexts.Hired + _sentName.ToString() + ".", true);
                _editor.Show(_reader.Roll(_random.NextUInt()));
                DrawName();
                return;
            }

            _line.Say(_own.NewestIn(_rejections.Reasons) ?? "", false);
        }

        /// <summary>The trimmed name, the class and the look, sent once while nothing is held and the rule allows it.</summary>
        private void Hire()
        {
            if (_isClosed || _view.Tab != TavernTab.Hire || _hold.IsAny || _chosen.IsNone)
            {
                return;
            }

            ReadName(_view.Name.Text);
            if (_reader.Check(_name, _chosen, _editor.Look) != HireCheck.Allowed)
            {
                return;
            }

            _sentName = new CharacterNames().Trim(_name);
            _sentAfter = _reader.HighestId();
            _sender.Hire(_sentName, _chosen, _editor.Look);
            _hold.Hold(_chosen);
            _isWaiting = true;
            _view.DrawHire(false, "");
        }

        private void Choose(ContentId classId)
        {
            if (_isClosed || classId.IsNone)
            {
                return;
            }

            _chosen = classId;
            Frame();
        }

        /// <summary>Another name from the body's list, never the one shown while the list has two or more; empty for an empty list.</summary>
        private void DrawName()
        {
            if (_isClosed)
            {
                return;
            }

            var names = _names.Of(_editor.Look.Body);
            string shown = _view.Name.Text;
            string name = "";
            if (names.Count == 1)
            {
                name = names[0];
            }
            else if (names.Count > 1)
            {
                int current = IndexOf(names, shown);
                if (current < 0)
                {
                    name = names[_random.NextInt(names.Count)];
                }
                else
                {
                    int index = _random.NextInt(names.Count - 1);
                    name = names[index >= current ? index + 1 : index];
                }
            }

            _drawnName = name;
            _view.Name.Show(name);
        }

        /// <summary>
        /// A change of the shown tab's look; on Hire a new body redraws a drawn name from its own list and keeps a typed one;
        /// on Looks nothing changes while no one is chosen.
        /// </summary>
        private void Edit(System.Action<LookEditor> change)
        {
            if (_isClosed || !_reader.HasContent)
            {
                return;
            }

            if (_view.Tab == TavernTab.Looks)
            {
                if (Looks.Chosen != Entity.Null)
                {
                    change(Looks.Editor);
                }

                Frame();
                return;
            }

            var body = _editor.Look.Body;
            change(_editor);
            if (_editor.Look.Body != body && string.Equals(_view.Name.Text, _drawnName, System.StringComparison.Ordinal))
            {
                DrawName();
            }

            Frame();
        }

        /// <summary>A Looks action, while the window is open on Looks, then the frame that shows it.</summary>
        private void Act(System.Action action)
        {
            if (_isClosed || _view.Tab != TavernTab.Looks)
            {
                return;
            }

            action();
            Frame();
        }

        /// <summary>A new random look for an editor: with its body when the body is fixed.</summary>
        private Appearance Roll(LookEditor editor)
        {
            uint seed = _random.NextUInt();
            return editor.IsBodyFixed ? _reader.Roll(seed, editor.Look.Body) : _reader.Roll(seed);
        }

        private int IndexOf(IReadOnlyList<string> names, string name)
        {
            for (int i = 0; i < names.Count; i++)
            {
                if (string.Equals(names[i], name, System.StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
