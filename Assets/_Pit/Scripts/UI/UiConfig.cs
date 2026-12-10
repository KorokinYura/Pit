using Pit.UI.Windowing;
using TMPro;
using UnityEngine;

namespace Pit.UI
{
    /// <summary>
    /// Every look-and-feel value of the UI and its prefabs. Sizes are in art pixels (canvas units); the canvas draws each
    /// as a whole number of screen pixels (<see cref="Common.UiScale"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/UI Config")]
    public sealed class UiConfig : ScriptableObject
    {
        [Header("Scale and text")]
        [Tooltip("The UI is drawn at the largest whole scale at which the screen is at least this many pixels times it tall, at least 1.")]
        public int ReferenceHeight;
        [Tooltip("The pixel font: a point-sampled bitmap font asset at its native size.")]
        public TMP_FontAsset Font = null!;
        [Tooltip("The size of every text: the font's native size or a whole multiple of it, else its pixels blur.")]
        public int TextSize;

        [Header("Text colors")]
        public Color TextColor;
        [Tooltip("Bright: stack counts, the page number, health and mana values.")]
        public Color DigitColor;
        [Tooltip("Muted: a slot's hotkey digit.")]
        public Color HotkeyColor;
        public Color DisabledTextColor;

        [Header("Slots")]
        [Tooltip("An item slot's background by rarity, indexed by the rarity value divided by 10 (common first).")]
        public Color[] RarityColors = new Color[0];
        public SkillRoleColors SkillRoleColors;
        [Tooltip("Seconds of one lap of the light running round a looped slot; all looped slots run in phase.")]
        public float LoopLapSeconds;

        [Header("Bottom bar")]
        [Tooltip("The skill bar slots shown at once: one page.")]
        public int SlotsPerPage;
        [Tooltip("How long the reason of a refused action shows, in seconds.")]
        public float RejectionSeconds;
        public GameObject? BottomBarPrefab;

        [Header("Windows")]
        [Tooltip("One prefab per window id.")]
        public WindowPrefab[] WindowPrefabs = new WindowPrefab[0];
    }
}
