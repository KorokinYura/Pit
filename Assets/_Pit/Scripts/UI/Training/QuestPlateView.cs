using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace Pit.UI.Training
{
    /// <summary>
    /// The quest plate's prefab in the screen's top right corner, under every window: the training quest's name, its objectives
    /// with their counters and, under a rule, the controls the step needs. As tall as what it says; it takes no pointer. Its rows
    /// are copies of the two templates, made when first needed and kept.
    /// </summary>
    public sealed class QuestPlateView : MonoBehaviour
    {
        public TMP_Text Title = null!;
        [Tooltip("Under the title; copied for each further objective.")]
        public ObjectiveRowView ObjectiveTemplate = null!;
        [Tooltip("The line between the objectives and the controls.")]
        public RectTransform Rule = null!;
        [Tooltip("Copied for each further control.")]
        public ControlRowView ControlTemplate = null!;
        public Sprite MouseLeft = null!;
        public Sprite MouseMiddle = null!;
        public Sprite MouseRight = null!;
        [Tooltip("From objective to objective, in canvas units (manifest questPlate.objectives.pitch).")]
        public float ObjectivePitch;
        [Tooltip("From control to control (questPlate.controls.pitch).")]
        public float ControlPitch;
        [Tooltip("Between the last objective and the rule (questPlate.rule.gap).")]
        public float RuleGap;
        [Tooltip("Between the rule and the first control (questPlate.controls.gap).")]
        public float ControlGap;
        [Tooltip("Under the last row (questPlate.controls.bottom).")]
        public float BottomGap;
        [Tooltip("Of a key's cap, on each side of its name (questPlate.controls.key.pad).")]
        public float CapPadding;
        [Tooltip("A cap is never narrower (questPlate.controls.key.minW).")]
        public float MinCapWidth;
        [Tooltip("Between the key and what it does (questPlate.controls.label.gap).")]
        public float WordsGap;

        private readonly List<ObjectiveRowView> _objectives = new List<ObjectiveRowView>();
        private readonly List<ControlRowView> _controls = new List<ControlRowView>();
        private float _objectivesTop;
        private float _right;

        public RectTransform Rect => (RectTransform)transform;

        /// <summary>What it takes of the corner, from the canvas's right edge to its left one.</summary>
        public float WidthFromEdge => Rect.sizeDelta.x - Rect.anchoredPosition.x;

        public IReadOnlyList<ObjectiveRowView> Objectives => _objectives;

        public IReadOnlyList<ControlRowView> Controls => _controls;

        /// <summary>Colors its objectives (the title and the controls have colors of their own) and hides it; once.</summary>
        public void Attach(UiConfig config)
        {
            ObjectiveTemplate.Words.color = config.TextColor;
            ObjectiveTemplate.Counter.color = config.TextColor;
            _objectives.Add(ObjectiveTemplate);
            _controls.Add(ControlTemplate);
            _objectivesTop = ((RectTransform)ObjectiveTemplate.transform).anchoredPosition.y;
            var words = ControlTemplate.Words.rectTransform;
            _right = words.anchoredPosition.x + words.sizeDelta.x;
            Hide();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        /// <summary>Shows it with this many rows, placed and sized; the rows are written after.</summary>
        public void Show(string title, int objectives, int controls)
        {
            Title.SetText(title);
            Fit(_objectives, objectives);
            Fit(_controls, controls);
            float bottom = _objectivesTop;
            for (int i = 0; i < objectives; i++)
            {
                bottom = PlaceUnder(_objectives[i].transform, _objectivesTop - i * ObjectivePitch);
            }

            Rule.gameObject.SetActive(controls > 0);
            if (controls > 0)
            {
                float top = PlaceUnder(Rule, bottom - RuleGap) - ControlGap;
                for (int i = 0; i < controls; i++)
                {
                    bottom = PlaceUnder(_controls[i].transform, top - i * ControlPitch);
                }
            }

            Rect.sizeDelta = new Vector2(Rect.sizeDelta.x, BottomGap - bottom);
            gameObject.SetActive(true);
        }

        /// <summary>A control's row with a mouse button's picture.</summary>
        public void DrawMouse(int row, Sprite button, string words)
        {
            var view = _controls[row];
            view.Cap.gameObject.SetActive(false);
            view.Mouse.gameObject.SetActive(true);
            view.Mouse.sprite = button;
            DrawWords(view, view.Mouse.rectTransform, words);
        }

        /// <summary>A control's row with a key's cap, as wide as its name.</summary>
        public void DrawKey(int row, string key, string words)
        {
            var view = _controls[row];
            view.Mouse.gameObject.SetActive(false);
            view.Cap.gameObject.SetActive(true);
            view.Key.SetText(key);
            float width = Mathf.Max(MinCapWidth, Mathf.Ceil(view.Key.GetPreferredValues(key).x) + 2f * CapPadding);
            view.Cap.sizeDelta = new Vector2(width, view.Cap.sizeDelta.y);
            DrawWords(view, view.Cap, words);
        }

        public void DrawObjective(int row, StringBuilder words)
        {
            _objectives[row].Words.SetText(words);
        }

        public void DrawCounter(int row, StringBuilder counter)
        {
            _objectives[row].Counter.SetText(counter);
        }

        private void DrawWords(ControlRowView view, RectTransform beside, string words)
        {
            var rect = view.Words.rectTransform;
            float left = beside.anchoredPosition.x + beside.sizeDelta.x + WordsGap;
            rect.anchoredPosition = new Vector2(left, rect.anchoredPosition.y);
            rect.sizeDelta = new Vector2(_right - left, rect.sizeDelta.y);
            view.Words.SetText(words);
        }

        /// <summary>The row's top at <paramref name="y"/>; returns its bottom. Both are negative downwards.</summary>
        private float PlaceUnder(Transform row, float y)
        {
            var rect = (RectTransform)row;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
            return y - rect.sizeDelta.y;
        }

        /// <summary>That many rows shown, the others kept hidden.</summary>
        private void Fit<T>(List<T> rows, int count) where T : MonoBehaviour
        {
            while (rows.Count < count)
            {
                rows.Add(Instantiate(rows[0], transform, false));
            }

            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].gameObject.SetActive(i < count);
            }
        }
    }
}
