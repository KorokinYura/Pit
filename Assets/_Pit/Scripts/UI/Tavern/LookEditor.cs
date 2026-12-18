using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Roster;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// The look the tavern's editor changes (decision 51), on both tabs: the body, the hairstyle and the beard stepped by
    /// their arrows through the content's order and wrapping (the hairstyles the look's body's own list, decision 59; the
    /// beards' list is none, then the beards), the skin tone chosen. A body change takes the new body's hairstyle at the
    /// same place in its list. The female body never carries a beard: choosing it drops the beard and the beard's arrows
    /// step nothing. It offers only the options the content has (<see cref="LookOptions"/>), so every look it makes from a
    /// valid one is valid.
    /// A hired character's editor (Appearance) has its body fixed (Yura, 2026-12-18): choosing a body changes nothing.
    /// </summary>
    public sealed class LookEditor
    {
        private readonly LookOptions _options;
        private Appearance _look;

        /// <param name="isBodyFixed">A hired character's: the body is the one shown, never chosen.</param>
        public LookEditor(LookOptions options, bool isBodyFixed)
        {
            _options = options;
            IsBodyFixed = isBodyFixed;
        }

        public Appearance Look => _look;

        /// <summary>Whether the body stays the one shown (Appearance's editor): <see cref="SetBody"/> changes nothing.</summary>
        public bool IsBodyFixed { get; }

        /// <summary>Whether the beard row is on: only the male body has a beard.</summary>
        public bool HasBeard => _look.Body == BodyType.Male;

        /// <summary>The look from now on (a rolled one, or a character's).</summary>
        public void Show(in Appearance look)
        {
            _look = look;
        }

        /// <summary>
        /// The body (Hire only), with the new body's hairstyle at the current one's place in the old body's list, wrapped by
        /// the new list's length; the new body's first when the current one is not in the old body's list.
        /// </summary>
        public void SetBody(BodyType body)
        {
            if (IsBodyFixed || body == _look.Body)
            {
                return;
            }

            int index = IndexOf(_options.HairstylesOf(_look.Body), _look.Hair);
            var hairstyles = _options.HairstylesOf(body);
            _look.Hair = hairstyles.Count == 0 ? default : hairstyles[index < 0 ? 0 : index % hairstyles.Count];
            _look.Body = body;
            if (body != BodyType.Male)
            {
                _look.Beard = default;
            }
        }

        /// <param name="step">1 for the next, -1 for the previous.</param>
        public void StepHair(int step)
        {
            _look.Hair = Step(_options.HairstylesOf(_look.Body), _look.Hair, step, false);
        }

        /// <param name="step">1 for the next, -1 for the previous.</param>
        public void StepBeard(int step)
        {
            if (HasBeard)
            {
                _look.Beard = Step(_options.Beards, _look.Beard, step, true);
            }
        }

        /// <summary>A skin tone the content has.</summary>
        public void ChooseSkin(ContentId tone)
        {
            if (IndexOf(_options.SkinTones, tone) >= 0)
            {
                _look.Skin = tone;
            }
        }

        /// <summary>The option a step away, wrapping; with <paramref name="hasNone"/> none comes first.</summary>
        private ContentId Step(IReadOnlyList<ContentId> options, ContentId current, int step, bool hasNone)
        {
            int count = options.Count + (hasNone ? 1 : 0);
            if (count == 0)
            {
                return default;
            }

            int index = hasNone && current.IsNone ? 0 : IndexOf(options, current);
            if (index < 0)
            {
                // An option the content lost: the arrows start over from an end.
                return options.Count == 0 ? default : step > 0 ? options[0] : options[options.Count - 1];
            }

            if (hasNone && !current.IsNone)
            {
                index++;
            }

            int next = ((index + step) % count + count) % count;
            return hasNone ? (next == 0 ? default : options[next - 1]) : options[next];
        }

        private int IndexOf(IReadOnlyList<ContentId> options, ContentId id)
        {
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i] == id)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
