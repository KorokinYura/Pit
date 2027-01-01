using System;
using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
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
    /// and the step's controls that do something now (<see cref="StepControls"/>); once its objectives are met, or while none is taken,
    /// whom to talk to, or for a step no NPC gave where to claim it. Once nobody in the watched group lives, how to bring it back
    /// stands for every control but that claim's, which needs nobody alive. The keys are those bound to the input actions. It writes only what changed. The
    /// statistics stand beside it.
    /// </summary>
    public sealed class QuestPlateController
    {
        private const string ClaimWords = "Claim it in the quests window";
        private const string LeftButton = "<Mouse>/leftButton";
        private const string MiddleButton = "<Mouse>/middleButton";
        private const string RightButton = "<Mouse>/rightButton";

        private readonly QuestPlateView _view;
        private readonly StatisticsView _statistics;
        private readonly TrainingProgress _training;
        private readonly RosterReader _roster;
        private readonly WatchedLocation _watched;
        private readonly BottomBarReader _bar;
        private readonly StashCounts _stash;
        private readonly Controls _controls;
        private readonly KeyNames _keys;
        private readonly QuestLines _lines;
        private readonly ContentAssetIndex _assets;
        private readonly Dictionary<ContentId, StepControls> _steps = new Dictionary<ContentId, StepControls>();
        private readonly StepControls _talk;
        // Of a training quest the config names no step for.
        private readonly StepControls _none;
        private readonly TrainingControl[] _rejoin;
        private readonly TrainingControl[] _claim;
        private readonly List<RosterCharacter> _inVillage = new List<RosterCharacter>();
        // The roster _inVillage was filled from; none before the first frame.
        private uint? _seenRoster;
        // What the quest before gave, for a step with a control that brings it into the stash; read at _seenTraining.
        private IReadOnlyList<QuestReward> _materials = Array.Empty<QuestReward>();
        private uint? _seenTraining;
        private readonly StringBuilder _text = new StringBuilder(64);
        // As last looked at; none before the first frame. At most seven in a tuple: one of eight allocates each time it is made.
        private (uint Version, bool HasCharacter, (bool IsSomebody, bool IsAuto) Selected, bool IsWipedOut, (bool IsSomebodyIn, bool AreMaterialsStored) Village, bool IsGroupOut, ContentId Location)? _seen;
        // As last drawn, its counters aside; no quest while it is hidden.
        private (QuestFacts? Quest, PlateWords Words, TrainingControl[] Controls) _drawn = (null, PlateWords.Objectives, Array.Empty<TrainingControl>());
        private int4 _progress;

        public QuestPlateController(QuestPlateView view, StatisticsView statistics, TrainingProgress training, RosterReader roster, WatchedLocation watched, BottomBarReader bar, StashCounts stash, Controls controls, KeyNames keys, ContentAssetIndex assets, UiConfig config)
        {
            _view = view;
            _statistics = statistics;
            _training = training;
            _roster = roster;
            _watched = watched;
            _bar = bar;
            _stash = stash;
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
            _claim = new[] { config.ClaimControl };
        }

        /// <summary>Every frame, after the quests', the roster's and the bar's reads.</summary>
        public void Refresh()
        {
            if (_controls.Actions == null)
            {
                return;
            }

            bool isInVillage = IsSomebodyInVillage();
            var now = (_training.Version, HasCharacter: _roster.Snapshot.Value.CharacterCount > 0, Selected: (IsSomebody: !_bar.Snapshot.Value.IsEmpty, _bar.Snapshot.Value.IsAuto), IsWipedOut: IsWipedOut(), Village: (IsSomebodyIn: isInVillage, AreMaterialsStored: isInVillage && AreMaterialsStored()), IsGroupOut: IsGroupOut(), Location: _watched.Id);
            if (now == _seen)
            {
                return;
            }

            _seen = now;
            if (now.HasCharacter && _training.TryFindCurrent(out var quest, out var row))
            {
                var words = WordsOf(quest, row.State);
                Draw(quest, words, ControlsOf(quest, words, row.Progress, now.Selected.IsSomebody, now.Selected.IsAuto, now.IsWipedOut, now.Village.IsSomebodyIn, now.Village.AreMaterialsStored, now.IsGroupOut, now.Location), row.Progress);
                _statistics.StandBeside(_view.WidthFromEdge);
            }
            else
            {
                _drawn = (null, PlateWords.Objectives, Array.Empty<TrainingControl>());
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

        /// <summary>A living character is in the village, whatever is watched: the Village button alone brings nobody there.</summary>
        private bool IsSomebodyInVillage()
        {
            if (_roster.Snapshot.Version != _seenRoster)
            {
                _seenRoster = _roster.Snapshot.Version;
                _roster.Snapshot.Value.LivingInHub(_inVillage);
            }

            return _inVillage.Count > 0;
        }

        /// <summary>The stash holds all that the quest before the current one gave; false for a step that brings nothing there.</summary>
        private bool AreMaterialsStored()
        {
            if (_training.Version != _seenTraining)
            {
                _seenTraining = _training.Version;
                bool needsThem = _training.TryFindCurrent(out var quest, out _) && _steps.TryGetValue(quest.Id, out var step) && step.NeedsMaterials;
                _materials = needsThem && _training.TryFindFacts(quest.Requires, out var before) ? before.RewardItems : Array.Empty<QuestReward>();
            }

            for (int i = 0; i < _materials.Count; i++)
            {
                if (_stash.Of(_materials[i].ItemId) < _materials[i].Count)
                {
                    return false;
                }
            }

            return _materials.Count > 0;
        }

        /// <summary>One of the player's groups is in a location: watched or not, and also with nobody alive.</summary>
        private bool IsGroupOut()
        {
            var groups = _roster.Snapshot.Value.Groups;
            for (int i = 0; i < groups.Count; i++)
            {
                if (!groups[i].IsInHub && groups[i].MemberCount > 0)
                {
                    return true;
                }
            }

            return false;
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

        private PlateWords WordsOf(QuestFacts quest, QuestState state)
        {
            if (quest.Giver.IsNone)
            {
                return state == QuestState.Ready ? PlateWords.Claim : PlateWords.Objectives;
            }

            return state == QuestState.Taken ? PlateWords.Objectives : PlateWords.Talk;
        }

        private TrainingControl[] ControlsOf(QuestFacts quest, PlateWords words, in int4 progress, bool isSelected, bool isAuto, bool isWipedOut, bool isInVillage, bool areMaterialsStored, bool isGroupOut, ContentId location)
        {
            if (words == PlateWords.Claim)
            {
                return _claim;
            }

            if (isWipedOut)
            {
                return _rejoin;
            }

            var controls = words == PlateWords.Talk ? _talk : _steps.TryGetValue(quest.Id, out var step) ? step : _none;
            return controls.While(isSelected, isAuto, HasObjectiveIn(quest, location), isInVillage, areMaterialsStored, isGroupOut, MetOf(quest, progress));
        }

        /// <summary>The met objectives, a bit each from the first.</summary>
        private int MetOf(QuestFacts quest, in int4 progress)
        {
            int met = 0;
            for (int o = 0; o < quest.Objectives.Count; o++)
            {
                met |= progress[o] >= quest.Objectives[o].Count ? 1 << o : 0;
            }

            return met;
        }

        private void Draw(QuestFacts quest, PlateWords words, TrainingControl[] controls, in int4 progress)
        {
            bool isSame = _drawn == (quest, words, controls);
            if (!isSame)
            {
                _drawn = (quest, words, controls);
                _view.Show(_assets.QuestName(quest.Id), words == PlateWords.Objectives ? quest.Objectives.Count : 1, controls.Length);
                DrawControls(controls);
            }

            if (words == PlateWords.Objectives)
            {
                DrawObjectives(quest, progress, isSame);
            }
            else if (!isSame)
            {
                _view.DrawObjective(0, words == PlateWords.Talk ? _lines.AppendTalk(_text.Clear(), quest.Giver) : _text.Clear().Append(ClaimWords));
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

        /// <summary>What stands over the controls.</summary>
        private enum PlateWords
        {
            Objectives,
            /// <summary>Whom to talk to.</summary>
            Talk,
            /// <summary>Where to claim a step no NPC gave.</summary>
            Claim,
        }
    }
}
