using System;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using TMPro;
using Unity.Collections;
using UnityEngine;

namespace Pit.UI.Groups
{
    /// <summary>The groups window's create view: the pool to choose from, the chosen in their order, the name, the target mode and Create. It decides nothing.</summary>
    public sealed class CreateGroupView : MonoBehaviour
    {
        [Tooltip("The pool; the chosen ones are marked.")]
        public CharacterListView Candidates = null!;
        public TMP_Text MembersTitle = null!;
        [Tooltip("The chosen ones in the group's order.")]
        public CharacterListView Members = null!;
        public NameField Name = null!;
        public TargetModeView Modes = null!;
        public TextButton CreateButton = null!;

        public Action? CreateAsked { get; set; }

        /// <summary>Once, before the first draw.</summary>
        /// <param name="beside">The rect its rows' tooltips stand right of.</param>
        public void Attach(UiConfig config, Tooltip tooltip, RectTransform beside)
        {
            Candidates.Attach(config, tooltip, beside);
            MembersTitle.color = config.DisabledTextColor;
            Members.Attach(config, tooltip, beside);
            Name.Attach(config, FixedString32Bytes.UTF8MaxLengthInBytes);
            Modes.Attach(config, tooltip);
            CreateButton.Attach(config);
            CreateButton.onClick.AddListener(() => CreateAsked?.Invoke());
        }

        /// <summary>For a pooled window's next opening: as <see cref="Clear"/>, its lists and modes drawn anew.</summary>
        public void Forget()
        {
            CreateAsked = null;
            Name.Forget();
            Candidates.Forget();
            Members.Forget();
            Modes.Forget();
        }

        /// <summary>No name typed and nothing scrolled, for a new group.</summary>
        public void Clear()
        {
            Name.Clear();
            Candidates.ScrollToTop();
            Members.ScrollToTop();
        }

        public void Draw(RosterSnapshot roster, NewGroup draft)
        {
            var pool = roster.Pool;
            for (int i = 0; i < pool.Count; i++)
            {
                Candidates.Show(i, pool[i], draft.Has(pool[i].Character));
            }

            Candidates.EndAt(pool.Count);
            var chosen = draft.Chosen;
            for (int i = 0; i < chosen.Count; i++)
            {
                Members.Show(i, chosen[i], false);
            }

            Members.EndAt(chosen.Count);
            Modes.Show(draft.Mode);
            CreateButton.interactable = draft.CanBeCreated(roster);
        }
    }
}
