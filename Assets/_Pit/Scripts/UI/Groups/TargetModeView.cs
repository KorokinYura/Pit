using System;
using Pit.Sim.Roster;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Groups
{
    /// <summary>The three toggles of a group's autobattle target mode, with the chosen one's name.</summary>
    public sealed class TargetModeView : MonoBehaviour
    {
        public ChoiceButton Focus = null!;
        public ChoiceButton Defend = null!;
        public ChoiceButton Spread = null!;
        public HoverTip FocusTip = null!;
        public HoverTip DefendTip = null!;
        public HoverTip SpreadTip = null!;
        public TMP_Text Name = null!;

        /// <summary>The player clicked a mode.</summary>
        public Action<GroupTargetMode>? Clicked { get; set; }

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config, Tooltip tooltip)
        {
            Name.color = config.TextColor;
            FocusTip.Attach(tooltip, GroupTargetMode.Focus.ToString(), "All attack the leader's target and stay near the leader.");
            DefendTip.Attach(tooltip, GroupTargetMode.Defend.ToString(), "Stay near the leader. Enemies that attack the group come first.");
            SpreadTip.Attach(tooltip, GroupTargetMode.Spread.ToString(), "Each attacks an enemy of their own.");
            Focus.onClick.AddListener(() => Clicked?.Invoke(GroupTargetMode.Focus));
            Defend.onClick.AddListener(() => Clicked?.Invoke(GroupTargetMode.Defend));
            Spread.onClick.AddListener(() => Clicked?.Invoke(GroupTargetMode.Spread));
        }

        /// <summary>For a pooled window's next opening: none chosen, so the next show draws its mode.</summary>
        public void Forget()
        {
            Clicked = null;
            Focus.Choose(false);
            Defend.Choose(false);
            Spread.Choose(false);
        }

        public void Show(GroupTargetMode mode)
        {
            if (ButtonOf(mode).IsChosen)
            {
                return;
            }

            Focus.Choose(mode == GroupTargetMode.Focus);
            Defend.Choose(mode == GroupTargetMode.Defend);
            Spread.Choose(mode == GroupTargetMode.Spread);
            Name.SetText(mode.ToString());
        }

        private ChoiceButton ButtonOf(GroupTargetMode mode)
        {
            return mode switch
            {
                GroupTargetMode.Focus => Focus,
                GroupTargetMode.Spread => Spread,
                _ => Defend,
            };
        }
    }
}
