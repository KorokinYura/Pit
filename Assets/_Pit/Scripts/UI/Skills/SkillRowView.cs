using System.Globalization;
using Pit.Presentation;
using Pit.Sim.Skills;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Skills
{
    /// <summary>
    /// One skill of the Learn list: a skill to learn, or a known skill's next level ("Whirlwind → level 3"), with what
    /// learning or raising it takes and the button (Learn or Raise); its slot doesn't drag. Its tooltip tells it in full;
    /// over the button of one that can't be learned or raised, what is missing. It writes only what changed and decides
    /// nothing.
    /// </summary>
    public sealed class SkillRowView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public SlotView Slot = null!;
        public TMP_Text Name = null!;
        public TMP_Text Description = null!;
        [Tooltip("Over what learning it takes.")]
        public GameObject Needs = null!;
        public TMP_Text Level = null!;
        public Image GoldIcon = null!;
        public TMP_Text Gold = null!;
        [Tooltip("The book's name, cut when there is no room for it.")]
        public TMP_Text Book = null!;
        [Tooltip("How many of it there are, right after its name.")]
        public TMP_Text BookCount = null!;
        public TextButton Learn = null!;
        public HoverArea LearnArea = null!;
        [Tooltip("Between two needs, in art pixels.")]
        public float NeedGap;
        [Tooltip("Between the gold's icon and its amount, after the name, and between the needs and the button.")]
        public float SmallGap;

        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private SkillTooltip _skillTooltip = null!;
        private SkillNeedsText _needsText = null!;
        private SkillRow _drawn;
        private bool _isDead;
        // What the character brings to its skills, for the skill's name and the tooltip.
        private SkillUser _user;
        // The skill's name as written, for this character.
        private string _name = "";
        private bool _isDrawn;
        // What the tooltips say of it.
        private string _needs = "";
        private string _missing = "";
        private bool _isHovered;
        private bool _isLearnHovered;

        /// <summary>As drawn.</summary>
        public ref readonly SkillRow Drawn => ref _drawn;

        private RectTransform Rect => (RectTransform)transform;

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, SkillTooltip skillTooltip, SkillNeedsText needsText)
        {
            _config = config;
            _assets = assets;
            _looks = looks;
            _tooltip = tooltip;
            _skillTooltip = skillTooltip;
            _needsText = needsText;
            Slot.Attach(config);
            Learn.Attach(config);
            Name.color = config.TitleColor;
            Description.color = config.TextColor;
            Slot.IsDraggable = false;
            LearnArea.Entered = () => HoverLearn(true);
            LearnArea.Left = () => HoverLearn(false);
        }

        /// <summary>For a pooled window's next opening: drawn anew at its next show.</summary>
        public void Forget()
        {
            _isDrawn = false;
            _drawn = default;
            _isDead = false;
            _user = default;
            _name = "";
            _needs = "";
            _missing = "";
            Slot.Forget();
        }

        /// <param name="user">What the character brings to its skills, for the skill's name and the tooltip.</param>
        public void Show(in SkillRow row, bool isDead, in SkillUser user)
        {
            if (_isDrawn && row.Equals(_drawn) && isDead == _isDead)
            {
                // The name reads it, and the tooltip: the requirement lines the gear, a shot's range the shot range, an upgraded skill's name, hits and area the upgrades.
                if (!user.Equals(_user))
                {
                    _user = user;
                    if (_user.NameOf(row.Skill, _assets) != _name)
                    {
                        DrawName();
                    }

                    DrawTooltip();
                }

                return;
            }

            _isDrawn = true;
            _drawn = row;
            _isDead = isDead;
            _user = user;
            Slot.Show(_looks.LookOf(row.Skill, default));
            DrawName();
            Learn.Label.SetText(row.IsRaisable ? "Raise" : "Learn");
            Description.SetText(_assets.SkillDescription(row.Skill));
            SetWidth(Name, Rect.rect.width - SmallGap - Name.rectTransform.anchoredPosition.x);
            DrawNeeds();
            DrawTooltip();
        }

        /// <summary>Whether an order to learn or raise it is on its way.</summary>
        public void Hold(bool isHeld)
        {
            Learn.interactable = !isHeld && _drawn.HasEverything && !_isDead;
        }

        public void OnPointerEnter(PointerEventData pointer)
        {
            _isHovered = true;
            DrawTooltip();
        }

        public void OnPointerExit(PointerEventData pointer)
        {
            _isHovered = false;
            DrawTooltip();
        }

        private void HoverLearn(bool isOver)
        {
            _isLearnHovered = isOver;
            DrawTooltip();
        }

        /// <summary>The skill's name for this character; of a raise with the level it reaches.</summary>
        private void DrawName()
        {
            _name = _user.NameOf(_drawn.Skill, _assets);
            Name.SetText(_drawn.IsRaisable ? $"{_name} \u2192 level {_drawn.SkillLevel + 1}" : _name);
        }

        private void DrawNeeds()
        {
            bool hasNeeds = _drawn.IsLearnable || _drawn.IsRaisable;
            float learnLeft = ((RectTransform)Learn.transform).anchoredPosition.x;
            // The button is beside the description's last line.
            SetWidth(Description, (hasNeeds ? learnLeft : Rect.rect.width) - SmallGap - Description.rectTransform.anchoredPosition.x);
            Needs.SetActive(hasNeeds);
            Learn.gameObject.SetActive(hasNeeds);
            _needs = "";
            _missing = "";
            if (!hasNeeds)
            {
                return;
            }

            bool hasGold = _drawn.Gold > 0;
            bool hasBook = !_drawn.Book.IsNone;
            string gold = _drawn.Gold.ToString("N0", CultureInfo.InvariantCulture);
            string book = hasBook ? _assets.ItemName(_drawn.Book) : "";
            string count = _needsText.CountOf(_drawn);
            GoldIcon.gameObject.SetActive(hasGold);
            Gold.gameObject.SetActive(hasGold);
            Book.gameObject.SetActive(hasBook);
            BookCount.gameObject.SetActive(hasBook);

            float left = Put(Level, Level.rectTransform.anchoredPosition.x, _needsText.LevelOf(_drawn), _drawn.HasLevel);
            if (hasGold)
            {
                Place(GoldIcon.rectTransform, left);
                left = Put(Gold, left + GoldIcon.rectTransform.rect.width + SmallGap, gold, _drawn.HasGold);
            }

            if (hasBook)
            {
                Put(BookCount, left, $" {count}", _drawn.HasBook);
                Put(Book, left, book, _drawn.HasBook);
                float end = learnLeft - SmallGap - WidthOf(BookCount);
                SetWidth(Book, Mathf.Min(WidthOf(Book), end - left));
                Place(BookCount.rectTransform, left + Book.rectTransform.rect.width);
            }

            // For the skill's tooltip, whose body reads markup.
            _needs = _needsText.Of(_drawn);
            _missing = !_isDead ? _needsText.MissingOf(_drawn) : _drawn.IsRaisable ? "A dead character can't raise skills" : "A dead character can't learn skills";
        }

        /// <summary>Writes a need as wide as it is; returns where the next one goes.</summary>
        private float Put(TMP_Text text, float left, string need, bool isMet)
        {
            text.color = isMet ? _config.DisabledTextColor : _config.WarningColor;
            text.SetText(need);
            Place(text.rectTransform, left);
            float width = WidthOf(text);
            SetWidth(text, width);
            return left + width + NeedGap;
        }

        private void Place(RectTransform rect, float left)
        {
            rect.anchoredPosition = new Vector2(left, rect.anchoredPosition.y);
        }

        private void SetWidth(TMP_Text text, float width)
        {
            text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(0f, width));
        }

        /// <summary>In whole units, so what comes after it is on whole pixels.</summary>
        private float WidthOf(TMP_Text text)
        {
            return Mathf.Ceil(text.GetPreferredValues(float.PositiveInfinity, float.PositiveInfinity).x);
        }

        private void DrawTooltip()
        {
            if (_isLearnHovered && _missing.Length > 0)
            {
                _tooltip.Show((RectTransform)Learn.transform, Rect, _missing, "");
            }
            else if (_isHovered && _drawn.IsKnown)
            {
                _skillTooltip.ShowKnown(Rect, Rect, _drawn.Skill, _drawn.SkillLevel, _user, _drawn.Availability, _needs);
            }
            else if (_isHovered)
            {
                _skillTooltip.Show(Rect, Rect, _drawn.Skill, _user, _needs);
            }
            // The tooltip may be gone before this, with the scene.
            else if (_tooltip != null && (_tooltip.Hovered == Rect || _tooltip.Hovered == (RectTransform)Learn.transform))
            {
                _tooltip.Hide();
            }
        }

        // A hidden one doesn't hear that the pointer left.
        private void OnDisable()
        {
            _isHovered = false;
            _isLearnHovered = false;
            DrawTooltip();
        }
    }
}
