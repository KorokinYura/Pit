using Pit.Presentation.Roster;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Groups
{
    /// <summary>The thin health bar and the dead mark on a character's row. It writes only what changed and decides nothing.</summary>
    public sealed class CharacterHealthView : MonoBehaviour
    {
        public Image Fill = null!;
        [Tooltip("The dead mark.")]
        public Image Dead = null!;

        // Not a share: the first one is drawn.
        private float _share = -1f;
        private bool _isDead;

        /// <summary>For a pooled window's next opening: drawn anew at its next show.</summary>
        public void Forget()
        {
            _share = -1f;
        }

        public void Show(in RosterCharacter character)
        {
            if (character.HealthShare != _share)
            {
                _share = character.HealthShare;
                Fill.fillAmount = _share;
            }

            if (character.IsDead != _isDead)
            {
                _isDead = character.IsDead;
                Dead.enabled = _isDead;
            }
        }
    }
}
