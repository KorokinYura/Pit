using System;
using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation.Input;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.UI.Common;
using Pit.UI.Settings;
using Pit.UI.Tavern;
using Unity.Collections;
using Random = Unity.Mathematics.Random;

namespace Pit.UI.NewGame
{
    /// <summary>
    /// A new game's creation screen: it begins with a random look and name and the first starter class chosen, changes them
    /// as the tavern's Hire does (<see cref="LookEditor"/>, <see cref="TavernNames"/>: a body change redraws a drawn name
    /// and keeps a typed one), and draws the character as it will be. Begin asks the simulation's <see cref="HireRule"/>
    /// through the read: off with its reason in the tooltip; on, it sends the trimmed name, the class and the look once and
    /// is held until a tick has run, then a refusal is said and everything stays as chosen. Once there is a character Begin
    /// stays off: the screen goes when the character stands in the location (<see cref="NewGameScreen"/>). Back goes
    /// to the menu and keeps nothing: a game without a character is never written. Its randomness is its own (a seed), never the
    /// simulation's.
    /// </summary>
    public sealed class NewGameController
    {
        private readonly NewGameView _view;
        private readonly TavernReader _reader;
        private readonly TavernNames _names;
        private readonly INewGameCommandSender _sender;
        private readonly Rejections _rejections;
        private readonly LookEditor _editor;
        private readonly TickHold<ContentId> _hold;
        private readonly WindowLine _line;
        private readonly OwnReasons _own = new OwnReasons(RosterRefusals.TooMany, RosterRefusals.NoName, RosterRefusals.UnknownClass, RosterRefusals.NotStarter, RosterRefusals.UnknownLook, RosterRefusals.NoGold, RosterRefusals.GameBegun);
        private Random _random;
        private ContentId _chosen;
        // The content's classes are drawn and the first look and name rolled.
        private bool _isDrawn;
        // The name the die drew; a typed name differs from it.
        private string _drawnName = "";
        // The name field's text as last turned into a name, that name and its trimmed words for the plate.
        private string? _nameText;
        private FixedString64Bytes _name;
        private string _plateName = "";
        // The rule's last answer and its words.
        private HireCheck _answer = HireCheck.Allowed;
        private string _whyNot = "";
        private bool _isWaiting;

        /// <param name="seed">The screen's own randomness: its names and looks.</param>
        public NewGameController(NewGameView view, TavernReader reader, TavernNames names, TickClock clock, INewGameCommandSender sender, IGameExit exit, Rejections rejections, UiConfig config, uint seed)
        {
            _view = view;
            _reader = reader;
            _names = names;
            _sender = sender;
            _rejections = rejections;
            _editor = new LookEditor(reader.Options, isBodyFixed: false);
            _hold = new TickHold<ContentId>(clock);
            _line = new WindowLine(config);
            // CreateFromIndex hashes the index and takes any value but uint.MaxValue.
            _random = Random.CreateFromIndex(seed == uint.MaxValue ? seed - 1 : seed);

            view.ClassClicked = Choose;
            view.DieClicked = DrawName;
            view.LookRows.BodyClicked = body => Edit(editor => editor.SetBody(body));
            view.LookRows.HairClicked = step => Edit(editor => editor.StepHair(step));
            view.LookRows.BeardClicked = step => Edit(editor => editor.StepBeard(step));
            view.LookRows.SkinClicked = tone => Edit(editor => editor.ChooseSkin(tone));
            view.LookRows.RandomClicked = () => Edit(editor => editor.Show(_reader.Roll(_random.NextUInt())));
            view.BeginClicked = Begin;
            view.BackClicked = exit.SaveAndLeave;
        }

        /// <summary>The look the rows show.</summary>
        public Appearance Look => _editor.Look;

        /// <summary>The chosen class; none before the content is read.</summary>
        public ContentId Chosen => _chosen;

        /// <summary>Every frame while the screen is open.</summary>
        /// <param name="now">Unscaled: the drawing goes on while the game is paused.</param>
        public void Refresh(float now)
        {
            _view.Center();
            _line.Advance(now);
            _reader.Read();
            var classes = _reader.Snapshot.Value.Classes;
            if (!_isDrawn && _reader.HasContent)
            {
                _isDrawn = true;
                _view.DrawClasses(classes);
                _chosen = FirstStarter(classes);
                _editor.Show(_reader.Roll(_random.NextUInt()));
                DrawName();
            }

            Decide();
            var chosen = Find(classes, _chosen);
            _view.DrawClass(chosen);
            _view.LookRows.Draw(_editor.Look, _reader.Options);
            ReadName();
            _view.DrawPlate(_plateName);
            if (chosen != null)
            {
                _view.Look.Show(chosen.Id, _editor.Look, chosen.Equipment, false, now);
            }

            DrawBegin();
            _view.DrawMessage(_line.Text);
        }

        /// <summary>The sent start, once a tick ran: without a character it was refused, and the screen says the start's own words among the tick's rejections.</summary>
        private void Decide()
        {
            if (!_isWaiting || _hold.IsAny)
            {
                return;
            }

            _isWaiting = false;
            if (!HasBegun)
            {
                _line.Say(_own.NewestIn(_rejections.Reasons) ?? "", false);
            }
        }

        private bool HasBegun => _reader.Snapshot.Value.CharacterCount > 0;

        /// <summary>Off while a start is on its way, or with HireRule's reason in its tooltip while the simulation would refuse it.</summary>
        private void DrawBegin()
        {
            if (_hold.IsAny || HasBegun || _chosen.IsNone)
            {
                _view.DrawBegin(false, "");
                return;
            }

            var answer = _reader.Check(_name, _chosen, _editor.Look);
            if (answer != _answer)
            {
                _answer = answer;
                _whyNot = answer == HireCheck.Allowed ? "" : new HireRule().ReasonOf(answer).ToString();
            }

            _view.DrawBegin(answer == HireCheck.Allowed, _whyNot);
        }

        private void Begin()
        {
            if (_hold.IsAny || HasBegun || _chosen.IsNone)
            {
                return;
            }

            ReadName();
            if (_reader.Check(_name, _chosen, _editor.Look) != HireCheck.Allowed)
            {
                return;
            }

            _sender.StartGame(new CharacterNames().Trim(_name), _chosen, _editor.Look);
            _hold.Hold(_chosen);
            _isWaiting = true;
            _view.DrawBegin(false, "");
        }

        private void Choose(ContentId classId)
        {
            _chosen = classId;
        }

        private void DrawName()
        {
            _drawnName = _names.Draw(_editor.Look.Body, _view.Name.Text, ref _random);
            _view.Name.Show(_drawnName);
        }

        /// <summary>A change of the look; a new body redraws a drawn name from its own list and keeps a typed one.</summary>
        private void Edit(Action<LookEditor> change)
        {
            if (!_isDrawn)
            {
                return;
            }

            var body = _editor.Look.Body;
            change(_editor);
            if (_editor.Look.Body != body && string.Equals(_view.Name.Text, _drawnName, StringComparison.Ordinal))
            {
                DrawName();
            }
        }

        /// <summary>The name field's text turned into a name, and the plate's trimmed name, when the text changed.</summary>
        private void ReadName()
        {
            string text = _view.Name.Text;
            if (ReferenceEquals(text, _nameText))
            {
                return;
            }

            _nameText = text;
            _name = default;
            _name.CopyFromTruncated(text);
            _plateName = new CharacterNames().Trim(_name).ToString();
        }

        private ContentId FirstStarter(IReadOnlyList<ClassFacts> classes)
        {
            for (int i = 0; i < classes.Count; i++)
            {
                if (classes[i].IsStarter)
                {
                    return classes[i].Id;
                }
            }

            return default;
        }

        private ClassFacts? Find(IReadOnlyList<ClassFacts> classes, ContentId id)
        {
            for (int i = 0; i < classes.Count; i++)
            {
                if (classes[i].Id == id)
                {
                    return classes[i];
                }
            }

            return null;
        }
    }
}
