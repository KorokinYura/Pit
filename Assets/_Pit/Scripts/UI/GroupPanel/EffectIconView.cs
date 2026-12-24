using System.Text;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.GroupPanel
{
    /// <summary>
    /// One buff or debuff beside a member, with its name, what it does at the strength it has on the member and the time
    /// left, or that it lasts while its toggle is on, in the tooltip. It takes the clicks on it and does nothing, or they
    /// would reach the group's frame, its parent.
    /// </summary>
    public sealed class EffectIconView : PointerTip, IPointerClickHandler
    {
        [Tooltip("Opaque, under the icon; the pointer finds it.")]
        public Image Back = null!;
        [Tooltip("The ring over the icon.")]
        public Image Frame = null!;
        public Image Icon = null!;
        public Sprite Buff = null!;
        public Sprite Debuff = null!;

        private ContentAssetIndex _assets = null!;
        private ContentFacts _facts = null!;
        private RosterEffect _drawn;

        /// <summary>Once, before the first draw.</summary>
        /// <param name="beside">The rect the tooltip stands right of.</param>
        public void Attach(ContentAssetIndex assets, ContentFacts facts, Tooltip tooltip, RectTransform beside)
        {
            _assets = assets;
            _facts = facts;
            Wire(tooltip, beside);
            Frame.sprite = Buff;
            Icon.enabled = false;
        }

        public void Show(in RosterEffect effect)
        {
            gameObject.SetActive(true);
            if (effect.Equals(_drawn))
            {
                return;
            }

            if (effect.Id != _drawn.Id)
            {
                var icon = _assets.EffectIcon(effect.Id);
                Icon.sprite = icon;
                Icon.enabled = icon != null;
            }

            if (effect.IsDebuff != _drawn.IsDebuff)
            {
                Frame.sprite = effect.IsDebuff ? Debuff : Buff;
            }

            _drawn = effect;
            Refresh();
        }

        /// <summary>Until the next <see cref="Show"/>.</summary>
        public void Hide()
        {
            gameObject.SetActive(false);
            Leave();
        }

        public void OnPointerClick(PointerEventData pointer)
        {
        }

        protected override bool TryDescribe(out string name, StringBuilder body)
        {
            name = _assets.EffectName(_drawn.Id);
            // The tooltip's body reads markup: the content's words go in as they are.
            string description = _assets.EffectDescription(_drawn.Id);
            if (description.Length > 0)
            {
                default(RawText).Append(body, description).Append('\n');
            }

            AddLine(body, _facts.Effect(_drawn.Id, _drawn.PowerPercent, _drawn.HitDamage));
            if (_drawn.IsEndless)
            {
                body.Append("While switched on");
            }
            else
            {
                default(NumberText).AppendWhole(body, _drawn.SecondsLeft).Append(" s left");
            }

            return true;
        }

        private void AddLine(StringBuilder body, string line)
        {
            if (line.Length > 0)
            {
                body.Append(line).Append('\n');
            }
        }
    }
}
