using System;
using System.Collections.Generic;
using System.Text;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;

namespace Pit.DevTools
{
    /// <summary>
    /// The Debug window's content: the world's tools and the rejected commands on the left; on the right the selected
    /// character's place. It tells <see cref="DebugController"/> what the player clicked and redraws what changed.
    /// </summary>
    public sealed class DebugView : MonoBehaviour, IViewReset
    {
        private const string TickWord = "Tick ";
        private const string SpeedSign = "x";

        public WindowView Frame = null!;
        public TMP_Text Status = null!;
        public TextButton QuickStart = null!;
        public HoverTip QuickStartTip = null!;
        [Tooltip("One per DevToolsConfig.Speeds, in their order.")]
        public ChoiceButton[] Speeds = null!;
        [Tooltip("The speeds' words, in the buttons' order.")]
        public TMP_Text[] SpeedLabels = null!;
        public CountField Gold = null!;
        public TextButton AddGold = null!;
        public TextButton Kill = null!;
        public HoverTip KillTip = null!;
        public TextButton Heal = null!;
        public HoverTip HealTip = null!;
        [Tooltip("The rejected commands' rows, from the top; the first DevToolsConfig.RejectionCount are used.")]
        public MessageLine[] Rejections = null!;
        [Tooltip("Shown while no command was rejected yet.")]
        public TMP_Text NoRejections = null!;
        [Tooltip("The right column: the selected character's place.")]
        public RectTransform Character = null!;

        private readonly StringBuilder _text = new StringBuilder(32);
        private DevToolsConfig _tools = null!;
        private UiConfig _config = null!;
        // As last drawn; null for not drawn since the view was made or forgot an opening.
        private uint? _tick;
        private int? _speed;
        private uint? _rejections;
        private string? _whyNoQuickStart;
        private string? _whyNoKill;
        private string? _whyNoHeal;

        public Action? QuickStartAsked { get; set; }

        /// <summary>With the speed's index in <see cref="DevToolsConfig.Speeds"/>.</summary>
        public Action<int>? SpeedChosen { get; set; }

        /// <summary>With the gold typed in.</summary>
        public Action<int>? GoldAsked { get; set; }

        public Action? KillAsked { get; set; }

        public Action? HealAsked { get; set; }

        /// <summary>Once, when the window is made.</summary>
        public void Attach(DevToolsConfig tools, UiConfig config, Tooltip tooltip)
        {
            if (tools.Speeds.Length > Speeds.Length || tools.RejectionCount > Rejections.Length)
            {
                throw new InvalidOperationException($"{tools.name}: the Debug window has {Speeds.Length} speed buttons and {Rejections.Length} rows of rejected commands, fewer than its Speeds or RejectionCount.");
            }

            _tools = tools;
            _config = config;
            foreach (var button in new[] { QuickStart, AddGold, Kill, Heal })
            {
                button.Attach(config);
            }

            foreach (var tip in new[] { QuickStartTip, KillTip, HealTip })
            {
                tip.Attach(tooltip, "", "");
            }

            foreach (var row in Rejections)
            {
                row.Attach(tooltip);
                row.gameObject.SetActive(false);
            }

            for (int i = 0; i < Speeds.Length; i++)
            {
                int index = i;
                bool isUsed = i < tools.Speeds.Length;
                Speeds[i].gameObject.SetActive(isUsed);
                SpeedLabels[i].text = isUsed ? SpeedSign + tools.Speeds[i] : "";
                Speeds[i].onClick.AddListener(() => SpeedChosen?.Invoke(index));
            }

            Gold.Attach(config, tools.MaxGiveGold);
            QuickStart.onClick.AddListener(() => QuickStartAsked?.Invoke());
            AddGold.onClick.AddListener(() => GoldAsked?.Invoke(Gold.Value));
            Kill.onClick.AddListener(() => KillAsked?.Invoke());
            Heal.onClick.AddListener(() => HealAsked?.Invoke());
        }

        public void DrawTick(uint tick)
        {
            if (tick != _tick)
            {
                _tick = tick;
                Status.SetText(default(NumberText).AppendGrouped(_text.Clear().Append(TickWord), tick));
            }
        }

        /// <param name="whyNot">Why it is off, as its tooltip says; "" for on.</param>
        public void DrawQuickStart(string whyNot)
        {
            DrawControl(QuickStart, QuickStartTip, whyNot, ref _whyNoQuickStart);
        }

        /// <param name="whyNot">Why it is off, as its tooltip says; "" for on.</param>
        public void DrawKill(string whyNot)
        {
            DrawControl(Kill, KillTip, whyNot, ref _whyNoKill);
        }

        /// <param name="whyNot">Why it is off, as its tooltip says; "" for on.</param>
        public void DrawHeal(string whyNot)
        {
            DrawControl(Heal, HealTip, whyNot, ref _whyNoHeal);
        }

        public void DrawSpeed(int chosen)
        {
            if (chosen == _speed)
            {
                return;
            }

            _speed = chosen;
            for (int i = 0; i < _tools.Speeds.Length; i++)
            {
                bool isChosen = _tools.Speeds[i] == chosen;
                Speeds[i].Choose(isChosen);
                SpeedLabels[i].color = isChosen ? _config.ChosenColor : _config.TextColor;
            }
        }

        /// <param name="lines">The newest first.</param>
        /// <param name="version">Changes when the lines do.</param>
        public void DrawRejections(IReadOnlyList<string> lines, uint version)
        {
            if (version == _rejections)
            {
                return;
            }

            _rejections = version;
            for (int i = 0; i < Rejections.Length; i++)
            {
                bool isUsed = i < lines.Count;
                Rejections[i].gameObject.SetActive(isUsed);
                if (isUsed)
                {
                    Rejections[i].Show(lines[i]);
                    Rejections[i].Text.color = i == 0 ? _config.TextColor : _config.HotkeyColor;
                }
            }

            NoRejections.gameObject.SetActive(lines.Count == 0);
        }

        public void Forget()
        {
            QuickStartAsked = null;
            SpeedChosen = null;
            GoldAsked = null;
            KillAsked = null;
            HealAsked = null;
            _tick = null;
            _speed = null;
            _rejections = null;
            _whyNoQuickStart = null;
            _whyNoKill = null;
            _whyNoHeal = null;
            Gold.Forget();
            foreach (var row in Rejections)
            {
                row.Forget();
            }
        }

        private void DrawControl(TextButton button, HoverTip tip, string whyNot, ref string? drawn)
        {
            if (whyNot == drawn)
            {
                return;
            }

            drawn = whyNot;
            button.interactable = whyNot.Length == 0;
            tip.Say(whyNot, "");
        }
    }
}
