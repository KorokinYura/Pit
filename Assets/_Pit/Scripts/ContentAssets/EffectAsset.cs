using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A buff or debuff definition; its key is the asset name.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Effect")]
    public sealed class EffectAsset : ScriptableObject
    {
        [Header("Interface")]
        [Tooltip("What the interface calls it; empty: its key. Presentation only, like the icon: no rule reads it.")]
        public string DisplayName = "";
        [TextArea]
        [Tooltip("One line without numbers (they live in the fields below), shown in its tooltip.")]
        public string Description = "";
        [Tooltip("Small, in a buff's or a debuff's frame. Empty: the frame alone.")]
        public Sprite? Icon;
        [Tooltip("Plays once around the unit's feet at each hit of its damage or healing over time, seen from the front (never mirrored). Empty: the number alone. Presentation only.")]
        public SpriteClip TickClip = new SpriteClip();
        [Tooltip("Plays once at the feet of each unit the effect lands on, also when it starts anew: a circle on the ground under it and strips that stand behind and before its body. Empty: nothing shows. Presentation only.")]
        public AreaClip LandingClip = new AreaClip();
        [Tooltip("A sign over the head of every unit that holds the effect, pivot at its bottom, at its own size and never mirrored; of several effects with one the oldest's shows (a buff that replaced one of its group counts as old as that one). Empty: none. Presentation only.")]
        public Sprite? Mark;
        [Tooltip("A sign that moves, in place of a still one: loops over the head as long as the effect is held, placed and chosen as Mark is. An effect has one of the two at most. Empty: none. Presentation only.")]
        public SpriteClip MarkClip = new SpriteClip();
        [Tooltip("Multiplies the colors of the body and gear of every unit that holds the effect; of several effects with one the oldest's shows (a buff that replaced one of its group counts as old as that one); a stun's has no precedence. A channel above 1 brightens, so that a tint need not darken. White: none. Presentation only.")]
        [ColorUsage(false, true)]
        public Color HolderTint = Color.white;
        [Tooltip("The shots of the Launched Skill as they wait over the head of whoever holds the effect, in the order they fly: as many as its Hit Count. Presentation only. Only with a Launched Skill, and required with one.")]
        public WaitingShot[] WaitingShots = Array.Empty<WaitingShot>();
        [Header("Rules")]
        public bool IsDebuff;
        [Min(0)]
        [Tooltip("0: endless, which a toggle skill's effect must be and no other may.")]
        public int DurationTicks = 1;
        public List<StatModifierEntry> Modifiers = new List<StatModifierEntry>();
        [Min(0)]
        [Tooltip("Damage over time, or healing with Hits Heal: percent of its source's physical attack each hit takes, past defense, or gives. The attack is the one the effect landed with. 0: none.")]
        public int HitAttackPercent;
        [Min(0)]
        [Tooltip("The same of its source's magic attack; a hit counts both parts.")]
        public int HitMagicAttackPercent;
        [Min(1)]
        [Tooltip("Ticks between two hits, counted by the game's clock, the same for everyone. The duration must be a multiple of it, so every application makes the same number of hits. Read only with one of the two percents.")]
        public int HitIntervalTicks = 10;
        [Tooltip("Its hits give health instead of taking it: healing over time. Of two on a unit the one that heals more a hit stays, whatever their levels. On: a buff with hits, without modifiers or an exclusive group. Off: an effect with hits is a debuff.")]
        public bool HitsHeal;
        [Tooltip("The exclusive group of a buff: of a group, a unit holds one effect at a time, and a new one replaces it only at a higher level, or at an equal level when it lasts at least as long as the time left on the held one. Empty: none (the effect is still exclusive with itself). Never on a debuff.")]
        public string ExclusiveGroup = "";
        [Tooltip("A taunt: an enemy with it attacks only the one who applied it, wherever that goes, while it can get at it; it ends at once when that one falls or leaves. Only on a debuff, and only on one that characters' skills used on enemies apply.")]
        public bool IsTaunt;
        [Tooltip("A stun: a unit with it neither moves, uses anything nor picks loot up, and its swing or cast is lost. It lands without a roll, and a new one starts the time anew. Only on a debuff that is no taunt, and only on a skill whose effect chance is 1000.")]
        public bool IsStun;
        [Tooltip("The skill whose shots the effect sends off by itself while a character holds it: at the enemy of the character's last swing, else at the nearest one that fights its group. Of that skill the Hit Count is how many shots there are, the Hit Interval Ticks the time from one launch to the next, the Cooldown Ticks how soon a shot that left is back; its damage counts at the effect's strength. A plain shot at one enemy that nobody uses by itself, without mana, requirements or raises. Only on a buff that no enemy gets. None: it launches nothing.")]
        public SkillAsset? LaunchedSkill;
    }
}
