using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Groups;
using Pit.UI.NewGame;
using Pit.UI.Npc;
using Pit.UI.Statistics;
using Pit.UI.TopBar;
using Pit.UI.Training;
using Pit.UI.Village;
using Pit.UI.Windowing;
using UnityEngine;
using VContainer.Unity;

namespace Pit.UI
{
    /// <summary>
    /// Drives the UI once per frame, after the presentation loop of the same frame: the scale, Esc (the save message first; with nothing else to take it, it opens the settings), the character windows' keys, the groups' waiting
    /// reorders, the quests' read (one for the quests window and the panel's mark, read while the window is closed too), the content's facts the tooltips say and the selected character's set pieces they count, the recipes the player knows, the save's messages, a new game's creation screen (after them) and the curtain over it all until the load is done, a talk with an NPC that opens its window, the open windows (so one closed this frame reads nothing), the group panel, the top bar, the bottom bar, the training's quest plate (which reads what the bar read), the hovered building's name, the statistics in the corner, then what
    /// goes with what it came from: the item tooltip, the item card, the confirmation and the drag. At its start, once the input has started and
    /// everything the windows need exists, it names the keys in the tooltips and prewarms the windows' views.
    /// </summary>
    public sealed class UiLoop : IStartable, ILateTickable
    {
        private readonly UiScale _scale;
        private readonly Controls _controls;
        private readonly GroupReorders _reorders;
        private readonly QuestsReader _quests;
        private readonly WindowStack _windows;
        private readonly GroupPanelController _panel;
        private readonly TopBarController _top;
        private readonly BottomBarController _bar;
        private readonly UiDrag _drag;
        private readonly ConfirmDialog _confirm;
        private readonly Aiming _aiming;
        private readonly ItemCard _card;
        private readonly CharacterWindowKeys _windowKeys;
        private readonly ContentFacts _facts;
        private readonly BuildingTip _buildingTip;
        private readonly NewGameScreen _newGame;
        private readonly LoadCurtain _curtain;
        private readonly NpcTalks _npcTalks;
        private readonly MessageDialog _message;
        private readonly SaveMessages _messages;
        private readonly SelectedSets _selectedSets;
        private readonly KnownRecipes _knownRecipes;
        private readonly ItemTooltip _itemTooltip;
        private readonly StatisticsController _statistics;
        private readonly QuestPlateController _plate;

        public UiLoop(UiScale scale, Controls controls, GroupReorders reorders, QuestsReader quests, WindowStack windows, GroupPanelController panel, TopBarController top, BottomBarController bar, UiDrag drag, ConfirmDialog confirm, Aiming aiming, ItemCard card, CharacterWindowKeys windowKeys, ContentFacts facts, BuildingTip buildingTip, NewGameScreen newGame, LoadCurtain curtain, NpcTalks npcTalks, MessageDialog message, SaveMessages messages, SelectedSets selectedSets, KnownRecipes knownRecipes, ItemTooltip itemTooltip, StatisticsController statistics, QuestPlateController plate)
        {
            _scale = scale;
            _controls = controls;
            _reorders = reorders;
            _quests = quests;
            _windows = windows;
            _panel = panel;
            _top = top;
            _bar = bar;
            _drag = drag;
            _confirm = confirm;
            _aiming = aiming;
            _card = card;
            _windowKeys = windowKeys;
            _facts = facts;
            _buildingTip = buildingTip;
            _newGame = newGame;
            _curtain = curtain;
            _npcTalks = npcTalks;
            _message = message;
            _messages = messages;
            _selectedSets = selectedSets;
            _knownRecipes = knownRecipes;
            _itemTooltip = itemTooltip;
            _statistics = statistics;
            _plate = plate;
        }

        public void Start()
        {
            // After the input's start, which the presentation registered first.
            _panel.NameKeys();
            _bar.NameKeys();
            _top.NameKeys();
            _windows.Prewarm();
        }

        public void LateTick()
        {
            _scale.Sync(Screen.height);
            if (_controls.Actions != null && _controls.Actions.Ui.CloseWindow.WasPerformedThisFrame())
            {
                CloseOne();
            }

            _windowKeys.Read();
            _reorders.Sync();
            // Once a frame, before the windows and the panel read it.
            _quests.Read();
            // Before anything draws a tooltip or a card.
            _facts.Read();
            _selectedSets.Read();
            _knownRecipes.Read();
            // The save's messages before a new game's creation screen, which waits for them (decision 68).
            _messages.Sync();
            // Unscaled: the portraits, the running lights, the attacked members' marks and the rejection line go on while the game is paused.
            float now = Time.unscaledTime;
            // After PresentationLoop read the roster and the facts its tooltips say were read.
            _newGame.Sync(now);
            _curtain.Sync();
            // By the quests just read; the window it opens is drawn in the same frame.
            _npcTalks.Sync();
            _windows.Refresh(now);
            _panel.Refresh(now);
            _top.Refresh();
            _bar.Refresh(now);
            // After the bar's read, which says whether the character is on autobattle.
            _plate.Refresh();
            _buildingTip.Refresh();
            // Unscaled: the counter counts real frames at every game speed.
            _statistics.Refresh(Time.unscaledDeltaTime);
            _itemTooltip.Sync();
            _card.Sync();
            _confirm.Sync();
            _drag.Sync();
        }

        /// <summary>
        /// Esc goes to the first that takes it, the save message first; what is under that stays. A text field that is typed in
        /// comes before an aimed skill and the item card: it loses the keyboard to that press whoever else takes it. When
        /// nothing takes it, it opens the settings window (decision 60).
        /// </summary>
        private void CloseOne()
        {
            if (!_message.TryClose() && !_drag.TryCancel() && !_confirm.TryCancel() && !_controls.TryLeaveField() && !_aiming.TryCancel() && !_card.TryClose() && !_windows.TryCloseFocused())
            {
                _windows.TryOpen(WindowId.Settings);
            }
        }
    }
}
