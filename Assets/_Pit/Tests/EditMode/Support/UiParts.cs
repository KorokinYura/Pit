using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.UI.Common;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// What the interface's parts share, on a stage's canvas, as the UI container builds it. The shipped prefabs. The facts
    /// of the content are read from the stage's world once, here.
    /// </summary>
    public sealed class UiParts
    {
        public UiParts(UiStage ui, ContentAssetIndex assets, Controls controls)
        {
            var canvas = ui.Canvas.transform;
            Tooltip = Object.Instantiate(ui.Config.TooltipPrefab, canvas, false);
            Tooltip.Attach(ui.Config);
            Looks = new SlotLooks(assets, ui.Config);
            Facts = new ContentFacts(ui.World, ui.Config);
            Facts.Read();
            ItemText = new ItemText(assets, ui.Config, Facts);
            ItemTooltip = new ItemTooltip(Tooltip, ItemText);
            SkillTooltip = new SkillTooltip(Tooltip, assets, Facts, ui.Config);
            DragIcon = Object.Instantiate(ui.Config.DragIconPrefab, canvas, false);
            DragIcon.Attach(ui.Config);
            Drag = new UiDrag(DragIcon, Tooltip);
            Card = Object.Instantiate(ui.Config.ItemCardPrefab, canvas, false);
            Card.Attach(ui.Config, Tooltip, ItemText);
            Confirm = Object.Instantiate(ui.Config.ConfirmDialogPrefab, canvas, false);
            Confirm.Attach(ui.Config, controls, Tooltip);
        }

        public Tooltip Tooltip { get; }

        public SlotLooks Looks { get; }

        public ContentFacts Facts { get; }

        public ItemText ItemText { get; }

        public ItemTooltip ItemTooltip { get; }

        public SkillTooltip SkillTooltip { get; }

        public DragIcon DragIcon { get; }

        public UiDrag Drag { get; }

        public ItemCard Card { get; }

        public ConfirmDialog Confirm { get; }

        public bool IsDragIconShown => DragIcon.gameObject.activeSelf;

        /// <summary>The end of a frame, as the UI loop's.</summary>
        public void Sync()
        {
            Card.Sync();
            Confirm.Sync();
            Drag.Sync();
        }
    }
}
