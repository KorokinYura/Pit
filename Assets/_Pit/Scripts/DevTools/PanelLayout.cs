using UnityEngine.UIElements;

namespace Pit.DevTools
{
    /// <summary>
    /// The debug panel's fixed parts, built once into the document's root: a collapsible panel with the status line,
    /// Quick start, hiring, the character list, group creation, the group list, the hub view, the display
    /// toggles and the rejected commands.
    /// Elements only; <see cref="DebugPanel"/> wires the buttons and fills the texts. The look comes from the USS classes.
    /// </summary>
    public sealed class PanelLayout
    {
        public const string PanelClass = "pit-debug";
        public const string RowClass = "pit-debug-row";
        public const string HeadingClass = "pit-debug-heading";
        public const string QuickStartName = "quick-start";
        public const string DamageNumbersName = "damage-numbers";
        public const string HealNumbersName = "heal-numbers";

        public PanelLayout(VisualElement root)
        {
            var panel = new VisualElement();
            panel.AddToClassList(PanelClass);
            root.Add(panel);
            var foldout = new Foldout { text = "Debug", value = true };
            panel.Add(foldout);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            foldout.Add(scroll);

            scroll.Add(Status);
            scroll.Add(CreateRow(QuickStart));
            scroll.Add(CreateRow(Classes, Hire));
            scroll.Add(CreateHeading("Characters"));
            scroll.Add(CharacterList);
            scroll.Add(CreateRow(CreateGroup));
            scroll.Add(CreateHeading("Groups"));
            scroll.Add(GroupList);
            scroll.Add(CreateRow(WatchHub));
            scroll.Add(CreateHeading("Display"));
            scroll.Add(CreateRow(DamageNumbers, HealNumbers));
            scroll.Add(CreateHeading("Rejected commands"));
            scroll.Add(Rejections);
        }

        public Label Status { get; } = new Label();

        public Button QuickStart { get; } = new Button { text = "Quick start", name = QuickStartName };

        public DropdownField Classes { get; } = new DropdownField();

        public Button Hire { get; } = new Button { text = "Hire" };

        public VisualElement CharacterList { get; } = new VisualElement();

        public Button CreateGroup { get; } = new Button { text = "Create group from ticked" };

        public VisualElement GroupList { get; } = new VisualElement();

        public Button WatchHub { get; } = new Button { text = "Watch hub" };

        public Label Rejections { get; } = new Label();

        public Toggle DamageNumbers { get; } = new Toggle("Damage numbers") { name = DamageNumbersName };

        public Toggle HealNumbers { get; } = new Toggle("Heal numbers") { name = HealNumbersName };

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
