using System.Text;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Sim.Content;

namespace Pit.UI.Common
{
    /// <summary>
    /// What an armor piece's text says of its set (Yura's reference, 2026-12-20, answer 10): the tooltip's one line "Cloth
    /// set (2/4)", and the card's block, the set's pieces (those worn in <see cref="UiConfig.SetLitColor"/>, the others in
    /// <see cref="UiConfig.SetDimColor"/>) and its steps ("2 pieces: Physical defense +1", reached ones lit). What is worn,
    /// the count and the reached steps are the snapshot's (<see cref="WornSets"/>, the simulation's rule); the steps' texts
    /// are <see cref="ContentFacts.SetSteps"/>, in the baked order that the reached steps' indices follow, and which set an
    /// item is in and its pieces are the baked content's too (<see cref="ContentFacts.SetPieces"/>); the assets give only the
    /// names and the armor types. This only writes them, into a text that reads markup, the content's words inside noparse. It allocates nothing once warm.
    /// </summary>
    public sealed class ItemSetText
    {
        private const string Indent = "  ";
        private const string Separator = ", ";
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
            return _facts.TryGetSetOf(item, out _);
        }

        /// <summary>"Cloth set (2/4)", on a line of its own after what the text holds; nothing for an item of no set.</summary>
        public void AppendLine(StringBuilder text, ContentId item, in WornSets worn)
        {
            if (_facts.TryGetSetOf(item, out var set))
            {
                AppendHeader(NewLine(text), set, worn);
            }
        }

        /// <summary>
        /// The set's block after what the text holds: its header, its pieces indented and its steps, a line each; nothing for
        /// an item of no set. A set with several pieces for a slot has a line an armor type, as the set lists them.
        /// </summary>
        public void AppendBlock(StringBuilder text, ContentId item, in WornSets worn)
        {
            if (!_facts.TryGetSetOf(item, out var set))
            {
                return;
            }

            AppendHeader(NewLine(text), set, worn);
            var pieces = _facts.SetPieces(set);
            bool isLinePerType = pieces.Count > _facts.MostWornOf(set);
            var previous = ArmorType.None;
            for (int i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];
                var type = _assets.TryGetItem(piece, out var asset) ? asset.Armor : ArmorType.None;
                bool isFirst = i == 0 || !isLinePerType || type != previous;
                previous = type;
                (isFirst ? NewLine(text) : text).Append(worn.IsWorn(piece) ? _lit : _dim).Append(isFirst ? Indent : Separator);
                default(RawText).Append(text, _assets.ItemName(piece)).Append(EndColor);
            }

            var steps = _facts.SetSteps(set);
            for (int step = 0; step < steps.Count; step++)
            {
                NewLine(text).Append(worn.IsReached(set, step) ? _lit : _dim).Append(steps[step]).Append(EndColor);
            }
        }

        // Out of how many can be worn at once: a set may have several pieces for a slot.
        private void AppendHeader(StringBuilder text, ContentId set, in WornSets worn)
        {
            var number = default(NumberText);
            default(RawText).Append(text, _assets.SetName(set)).Append(" (");
            number.AppendWhole(text, worn.CountOf(set)).Append('/');
            number.AppendWhole(text, _facts.MostWornOf(set)).Append(')');
        }

        private StringBuilder NewLine(StringBuilder text)
        {
            return text.Length > 0 ? text.Append('\n') : text;
        }
    }
}
