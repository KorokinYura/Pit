using System;
using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.UI.BottomBar;
using Pit.UI.Quests;
using Pit.UI.Statistics;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.UI.Training
{
    /// <summary>
    /// The quest plate, there while the game has a character and the training isn't finished: the taken quest with its counters
    /// and the step's controls; once its objectives are met, or while none is taken, whom to talk to; a met step no NPC gave stays as it is. Controls that do nothing
    /// give way to the one that helps: on autobattle those that need manual control (<see cref="StepControls"/>), and all of them once
    /// nobody in the watched group lives; one that leads to where the group is already is left out. The keys are those bound to the input actions. It writes only what changed. The
    /// statistics stand beside it.
    /// </summary>
    public sealed class QuestPlateController
    {
        private const string LeftButton = "<Mouse>/leftButton";
        private const string MiddleButton = "<Mouse>/middleButton";
        private const string RightButton = "<Mouse>/rightButton";

        private readonly QuestPlateView _view;
        private readonly StatisticsView _statistics;
        private readonly TrainingProgress _training;
        private readonly RosterReader _roster;
        private readonly WatchedLocation _watched;
        private readonly BottomBarReader _bar;
        private readonly Controls _controls;
        private readonly KeyNames _keys;
        private readonly QuestLines _lines;
        private readonly ContentAssetIndex _assets;
        private readonly Dictionary<ContentId, StepControls> _steps = new Dictionary<ContentId, StepControls>();
        private readonly StepControls _talk;
        // Of a training quest the config names no step for.
        private readonly StepControls _none;
        private readonly TrainingControl[] _rejoin;
        private readonly StringBuilder _text = new StringBuilder(64);
        // As last looked at; none before the first frame.
        private (uint Version, bool HasCharacter, bool IsAuto, bool IsWipedOut, ContentId Location)? _seen;
        // As last drawn, its counters aside; no quest while it is hidden.
        private (QuestFacts? Quest, bool IsTaken, TrainingControl[] Controls) _drawn = (null, false, Array.Empty<TrainingControl>());
        private int4 _progress;

        public QuestPlateController(QuestPlateView view, StatisticsView statistics, TrainingProgress training, RosterReader roster, WatchedLocation watched, BottomBarReader bar, Controls controls, KeyNames keys, ContentAssetIndex assets, UiConfig config)
        {
            _view = view;
            _statistics = statistics;
            _training = training;
            _roster = roster;
            _watched = watched;
            _bar = bar;
            _controls = controls;
            _keys = keys;
            _assets = assets;
            _lines = new QuestLines(assets);
            foreach (var step in config.TrainingSteps)
            {
                _steps.Add(new ContentId(step.Quest.name), new StepControls(step.Controls, config.AutobattleOffControl));
            }

            _talk = new StepControls(new[] { config.TalkControl }, config.AutobattleOffControl);
            _none = new StepControls(Array.Empty<TrainingControl>(), config.AutobattleOffControl);
            _rejoin = new[] { config.RejoinControl };
        }

        /// <summary>Every frame, after the quests', the roster's and the bar's reads.</summary>
        public void Refresh()
        {
            if (_controls.Actions == null)
            {
                return;
            }

            var now = (_training.Version, HasCharacter: _roster.Snapshot.Value.CharacterCount > 0, _bar.Snapshot.Value.IsAuto, IsWipedOut: IsWipedOut(), Location: _watched.Id);
            if (now == _seen)
            {
                return;
            }

            _seen = now;
            if (now.HasCharacter && _training.TryFindCurrent(out var quest, out var row))
            {
                bool isTaken = row.State == QuestState.Taken || quest.Giver.IsNone;
                Draw(quest, isTaken, now.IsWipedOut ? _rejoin : ControlsOf(quest.Id, isTaken).While(now.IsAuto, HasObjectiveIn(quest, now.Location)), row.Progress);
                _statistics.StandBeside(_view.WidthFromEdge);
            }
            else
            {
                _drawn = (null, false, Array.Empty<TrainingControl>());
                _view.Hide();
                _statistics.StandBeside(0f);
            }
        }

        /// <summary>Nobody in the watched group, out in its location, lives: no order and no key of a step does anything.</summary>
        private bool IsWipedOut()
        {
            var roster = _roster.Snapshot.Value;
            if (!_watched.IsLocation || !roster.TryFindGroup(_watched.Group, out var group))
            {
                return false;
            }

            for (int i = 0; i < group.MemberCount; i++)
            {
                if (!roster.MemberOf(group, i).IsDead)
                {
                    return false;
                }
            }

            return group.MemberCount > 0;
        }

        private bool HasObjectiveIn(QuestFacts quest, ContentId location)
        {
            for (int o = 0; o < quest.Objectives.Count; o++)
            {
                // None is an objective of any location, and no location watched.
                if (location != default && quest.Objectives[o].LocationId == location)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The step's; to talk once it is met or while it isn't taken.</summary>
        private StepControls ControlsOf(ContentId quest, bool isTaken)
        {
            if (!isTaken)
            {
                return _talk;
            }

            return _steps.TryGetValue(quest, out var step) ? step : _none;
        }

        private void Draw(QuestFacts quest, bool isTaken, TrainingControl[] controls, in int4 progress)
        {
            bool isSame = _drawn == (quest, isTaken, controls);
            if (!isSame)
            {
                _drawn = (quest, isTaken, controls);
                _view.Show(_assets.QuestName(quest.Id), isTaken ? quest.Objectives.Count : 1, controls.Length);
                DrawControls(controls);
            }

            if (isTaken)
            {
                DrawObjectives(quest, progress, isSame);
            }
            else if (!isSame)
            {
                _view.DrawObjective(0, _lines.AppendTalk(_text.Clear(), quest.Giver));
                _view.DrawCounter(0, _text.Clear());
            }

            _progress = progress;
        }

        /// <param name="isSame">Their words are drawn already: only the counters that changed.</param>
        private void DrawObjectives(QuestFacts quest, in int4 progress, bool isSame)
        {
            for (int o = 0; o < quest.Objectives.Count; o++)
            {
                var objective = quest.Objectives[o];
                if (!isSame)
                {
                    _view.DrawObjective(o, _lines.AppendShortNeed(_text.Clear(), objective));
                }

                if (!isSame || progress[o] != _progress[o])
                {
                    _text.Clear();
                    _view.DrawCounter(o, HasCounter(objective) ? _lines.AppendCount(_text, objective, progress[o]) : _text);
                }
            }
        }

        /// <summary>Not for the only quest's one talk: that it is still to do is all there is to say.</summary>
        private bool HasCounter(in QuestObjective objective)
        {
            return objective.Kind != QuestObjectiveKind.TalkTo;
        }

        private void DrawControls(TrainingControl[] controls)
        {
            for (int i = 0; i < controls.Length; i++)
            {
                string path = _keys.FirstPathOf(_controls.Actions!.FindAction(controls[i].Action, true));
                var button = MouseButtonOf(path);
                if (button != null)
                {
                    _view.DrawMouse(i, button, controls[i].Text);
                }
                else
                {
                    _view.DrawKey(i, _keys.NameOf(path), controls[i].Text);
                }
            }
        }

        /// <summary>The picture of the mouse button bound; null for a key.</summary>
        private Sprite? MouseButtonOf(string path)
        {
            return path switch
            {
                LeftButton => _view.MouseLeft,
                MiddleButton => _view.MouseMiddle,
                RightButton => _view.MouseRight,
                _ => null,
            };
        }
    }
}
