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
        public TMP_Text Name = null!;

        /// <summary>The player clicked a mode.</summary>
        public Action<GroupTargetMode>? Clicked { get; set; }

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config)
        {
            Name.color = config.TextColor;
            Focus.onClick.AddListener(() => Clicked?.Invoke(GroupTargetMode.Focus));
            Defend.onClick.AddListener(() => Clicked?.Invoke(GroupTargetMode.Defend));
            Spread.onClick.AddListener(() => Clicked?.Invoke(GroupTargetMode.Spread));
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
