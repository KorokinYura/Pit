using UnityEngine.UIElements;

namespace Pit.DevTools
{
    /// <summary>
    /// The debug panel's fixed parts, built once into the document's root: a collapsible panel with the status line,
    /// Quick start, the gold test tool, hiring, the character list, the group list and the rejected commands.
    /// Elements only; <see cref="DebugPanel"/> wires the buttons and fills the texts. The look comes from the USS classes.
    /// </summary>
    public sealed class PanelLayout
    {
        public const string PanelClass = "pit-debug";
        public const string RowClass = "pit-debug-row";
        public const string HeadingClass = "pit-debug-heading";
        /// <summary>A typed number field (gold, a give's count).</summary>
        public const string NumberClass = "pit-debug-number";
        public const string QuickStartName = "quick-start";
        public const string ClassesName = "classes";
        public const string GoldName = "gold";
        public const string AddGoldName = "add-gold";

        public PanelLayout(VisualElement root)
        {
            var panel = new VisualElement();
            panel.AddToClassList(PanelClass);
            root.Add(panel);
            var foldout = new Foldout { text = "Debug", value = true };
            panel.Add(foldout);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            foldout.Add(scroll);

            Gold.AddToClassList(NumberClass);
            scroll.Add(Status);
            scroll.Add(CreateRow(QuickStart));
            scroll.Add(CreateRow(Gold, AddGold));
            scroll.Add(CreateRow(Classes, Hire));
            scroll.Add(CreateHeading("Characters"));
            scroll.Add(CharacterList);
            scroll.Add(CreateHeading("Groups"));
            scroll.Add(GroupList);
            scroll.Add(CreateHeading("Rejected commands"));
            scroll.Add(Rejections);
        }

        public Label Status { get; } = new Label();

        public Button QuickStart { get; } = new Button { text = "Quick start", name = QuickStartName };

        /// <summary>The gold to add: typed, a whole number.</summary>
        public TextField Gold { get; } = new TextField("Gold") { name = GoldName };

        public Button AddGold { get; } = new Button { text = "Add gold", name = AddGoldName };

        public DropdownField Classes { get; } = new DropdownField { name = ClassesName };

        public Button Hire { get; } = new Button { text = "Hire" };

        public VisualElement CharacterList { get; } = new VisualElement();

        public VisualElement GroupList { get; } = new VisualElement();

        public Label Rejections { get; } = new Label();

        private VisualElement CreateRow(params VisualElement[] children)
        {
            var row = new VisualElement();
            row.AddToClassList(RowClass);
            foreach (var child in children)
            {
                row.Add(child);
            }

            return row;
        }

        private Label CreateHeading(string text)
        {
            var heading = new Label(text);
            heading.AddToClassList(HeadingClass);
            return heading;
        }
    }
}
