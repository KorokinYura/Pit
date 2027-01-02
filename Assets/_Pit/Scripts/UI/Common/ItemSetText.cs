using System.Text;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Sim.Content;

namespace Pit.UI.Common
{
    /// <summary>
    /// What an armor piece's text says of its set (Yura's reference, 2026-12-20, answer 10): the tooltip's one line "Cloth
    /// set (2/4)", and the card's block, the set's pieces (those that count for it in <see cref="UiConfig.SetLitColor"/>, the
    /// others in <see cref="UiConfig.SetDimColor"/>) and its steps ("2 pieces: Physical defense +1", reached ones lit). Which of an
    /// item's sets it shows, which pieces count for it, the count and the reached steps are the simulation's rule's, over the gear of
    /// the snapshot (<see cref="WornSets"/>); the steps' texts are <see cref="ContentFacts.SetSteps"/>, in the baked order that the
    /// reached steps' indices follow, and a set's pieces are the baked content's too (<see cref="ContentFacts.SetPieces"/>); the
    /// assets give only the names. This only writes them, into a text that reads markup, the content's words inside noparse. It
    /// allocates nothing once warm.
    /// </summary>
    public sealed class ItemSetText
    {
        private const string Indent = "  ";
        private const string EndColor = ColorTag.End;

        private readonly ContentAssetIndex _assets;
        private readonly ContentFacts _facts;
        // The markup of the two colors, made once (ColorUtility allocates).
        private readonly string _lit;
        private readonly string _dim;

        public ItemSetText(ContentAssetIndex assets, UiConfig config, ContentFacts facts)
        {
            _assets = assets;
            _facts = facts;
            _lit = default(ColorTag).Of(config.SetLitColor);
            _dim = default(ColorTag).Of(config.SetDimColor);
        }

        /// <summary>Whether the item belongs to a set, which its text says.</summary>
        public bool HasSet(ContentId item)
        {
            return _facts.IsSetPiece(item);
        }

        /// <summary>"Cloth set (2/4)", on a line of its own after what the text holds; nothing for an item of no set.</summary>
        public void AppendLine(StringBuilder text, ContentId item, in WornSets worn)
        {
            if (_facts.TryGetSetOf(item, worn, out var set))
            {
                AppendHeader(NewLine(text), set, worn);
            }
        }

        /// <summary>
        /// The set's block, a line each, after what the text holds: its header, its pieces indented and its steps; nothing
        /// for an item of no set.
        /// </summary>
        public void AppendBlock(StringBuilder text, ContentId item, in WornSets worn)
        {
            if (!_facts.TryGetSetOf(item, worn, out var set))
            {
                return;
            }

            AppendHeader(NewLine(text), set, worn);
            var pieces = _facts.SetPieces(set);
            for (int i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];
                NewLine(text).Append(worn.IsCounted(set, piece) ? _lit : _dim).Append(Indent);
                default(RawText).Append(text, _assets.ItemName(piece)).Append(EndColor);
            }

            var steps = _facts.SetSteps(set);
            for (int step = 0; step < steps.Count; step++)
            {
                NewLine(text).Append(worn.IsReached(set, step) ? _lit : _dim).Append(steps[step]).Append(EndColor);
            }
        }

        private void AppendHeader(StringBuilder text, ContentId set, in WornSets worn)
        {
            var number = default(NumberText);
            default(RawText).Append(text, _assets.SetName(set)).Append(" (");
            number.AppendWhole(text, worn.CountOf(set)).Append('/');
            number.AppendWhole(text, _facts.SetPieces(set).Count).Append(')');
        }

        private StringBuilder NewLine(StringBuilder text)
        {
            return text.Length > 0 ? text.Append('\n') : text;
        }
    }
}
