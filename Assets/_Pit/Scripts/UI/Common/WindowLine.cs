namespace Pit.UI.Common
{
    /// <summary>
    /// A village window's line (the shop's, the quests', the forge's): a refusal or a success, shown for
    /// UiConfig.RejectionSeconds from when it was said. The same words said again count their time anew; empty words say
    /// nothing. Its owner advances it to the frame's time before the frame says anything, and draws <see cref="Text"/>.
    /// </summary>
    public sealed class WindowLine
    {
        private readonly UiConfig _config;
        private float _now;
        private float _saidAt;

        public WindowLine(UiConfig config)
        {
            _config = config;
        }

        /// <summary>What it says; empty for nothing.</summary>
        public string Text { get; private set; } = "";

        /// <summary>A success's line (the success color), else a refusal's (the warning color).</summary>
        public bool IsSuccess { get; private set; }

        /// <summary>The frame's time: a line said RejectionSeconds ago or more goes.</summary>
        public void Advance(float now)
        {
            _now = now;
            if (Text.Length > 0 && now - _saidAt >= _config.RejectionSeconds)
            {
                Text = "";
            }
        }

        public void Say(string text, bool isSuccess)
        {
            if (text.Length == 0)
            {
                return;
            }

            Text = text;
            IsSuccess = isSuccess;
            _saidAt = _now;
        }
    }
}
