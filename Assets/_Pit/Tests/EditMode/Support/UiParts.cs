using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Skills;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// What the interface's parts share, on a stage's canvas, as the UI container builds it. The shipped prefabs. The facts
    /// of the content are read from the stage's world once, here.
    /// </summary>
    public sealed class UiParts
    {
        /// <param name="selection">The stage's selection, whose character's set pieces a stash's or shop's item card counts; null for one of its own.</param>
        public UiParts(UiStage ui, ContentAssetIndex assets, Controls controls, Selection? selection = null)
        {
            var canvas = ui.Canvas.transform;
            Selection = selection ?? new Selection(ui.World, new WatchedLocation(ui.World), new CharacterPlace(ui.World), new CharacterHealth(ui.World));
            SelectedSets = new SelectedSets(ui.World, Selection);
            KnownRecipes = new KnownRecipes(ui.World);
            KnownRecipes.Read();
            Tooltip = Object.Instantiate(ui.Config.TooltipPrefab, canvas, false);
            Tooltip.Attach(ui.Config);
            Looks = new SlotLooks(assets, ui.Config, KnownRecipes);
            Facts = new ContentFacts(ui.World, ui.Config, assets);
            Facts.Read();
            ItemText = new ItemText(assets, ui.Config, Facts, new ItemSetText(assets, ui.Config, Facts), SelectedSets, KnownRecipes);
            ItemTooltip = new ItemTooltip(Tooltip, ItemText);
            SkillTooltip = new SkillTooltip(Tooltip, assets, Facts);
            SkillNeeds = new SkillNeedsText(assets, ui.Config);
            DragIcon = Object.Instantiate(ui.Config.DragIconPrefab, canvas, false);
            DragIcon.Attach(ui.Config);
            Drag = new UiDrag(DragIcon, Tooltip);
            Card = Object.Instantiate(ui.Config.ItemCardPrefab, canvas, false);
            Card.Attach(ui.Config, Tooltip, ItemText);
            Confirm = Object.Instantiate(ui.Config.ConfirmDialogPrefab, canvas, false);
            Confirm.Attach(ui.Config, controls, Tooltip);
            Message = Object.Instantiate(ui.Config.MessageDialogPrefab, canvas, false);
            Message.Attach(ui.Config, controls, Tooltip, Folders, Exit, new SaveMessageText(Settings));
            Messages = new SaveMessages(Notices, Message, controls, Drag);
        }

        public Tooltip Tooltip { get; }

        public Selection Selection { get; }

        /// <summary>The selected character's set pieces, read when a test reads them.</summary>
        public SelectedSets SelectedSets { get; }

        /// <summary>The recipes the player knows: read here once, then by a stage's frames or by a test.</summary>
        public KnownRecipes KnownRecipes { get; }

        public SlotLooks Looks { get; }

        public ContentFacts Facts { get; }

        /// <summary>The skills window's needs lines (learning, raising).</summary>
        public SkillNeedsText SkillNeeds { get; }

        public ItemText ItemText { get; }

        public ItemTooltip ItemTooltip { get; }

        public SkillTooltip SkillTooltip { get; }

        public DragIcon DragIcon { get; }

        public UiDrag Drag { get; }

        public ItemCard Card { get; }

        public ConfirmDialog Confirm { get; }

        /// <summary>The save message, with its notices, words and buttons' seams.</summary>
        public MessageDialog Message { get; }

        public SaveMessages Messages { get; }

        public SaveNotices Notices { get; } = new SaveNotices();

        /// <summary>The settings the message's words read (the autosave interval).</summary>
        public GameSettings Settings { get; } = TestSettings.Make();

        public RecordingFolderOpener Folders { get; } = new RecordingFolderOpener();

        /// <summary>Where the message's Quit without saving goes: it quits nothing.</summary>
        public RecordingGameExit Exit { get; } = new RecordingGameExit();

        public bool IsDragIconShown => DragIcon.gameObject.activeSelf;

        /// <summary>The end of a frame, as the UI loop's.</summary>
        public void Sync()
        {
            SelectedSets.Read();
            ItemTooltip.Sync();
            Card.Sync();
            Confirm.Sync();
            Drag.Sync();
        }
    }
}
