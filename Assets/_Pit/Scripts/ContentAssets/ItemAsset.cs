using System.Collections.Generic;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>An item definition; its key is the asset name.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Item")]
    public sealed class ItemAsset : ScriptableObject
    {
        [Header("Interface")]
        [Tooltip("What the interface calls it; empty: its key. Presentation only, like the icon: no rule reads it.")]
        public string DisplayName = "";
        [TextArea]
        [Tooltip("One line without numbers (they live in the fields below), shown in its tooltip.")]
        public string Description = "";
        [Tooltip("Empty: the interface draws an empty slot.")]
        public Sprite? Icon;
        [Header("Rules")]
        [Tooltip("Keys (asset names) of items that are gone and became this one: a save that names one loads this item. No living item's, and each on one item only.")]
        public List<string> FormerKeys = new List<string>();
        public ItemKind Kind;
        [Min(1)]
        public int MaxStack = 1;
        [Min(0)]
        [Tooltip("The base price in gold: what a shop charges; selling pays a share of it.")]
        public int Price;
        public bool IsSellable = true;
        public ItemRarity Rarity;
        [Header("Equipment")]
        public EquipmentType Equipment;
        [Tooltip("A weapon's or shield's type, exactly one: it decides the hands, so Equipment must match it. None on anything else.")]
        public WeaponType Weapon;
        [Tooltip("A bow's shot or a spear's blow: the basic attack of whoever holds it, in place of its class's. Required on a physical or magic bow and on a spear; empty on anything else.")]
        public SkillAsset? BasicAttack;
        [Min(0)]
        [Tooltip("A weapon's attack speed in percent, 100 = as its holder's own; it multiplies the holder's. Above 0 on every weapon, which needs a flat Attack and MagicAttack above 0 among its Modifiers too: they are its holder's base attacks. 0 on a shield and anything else.")]
        public int AttackSpeed;
        [Tooltip("A helmet's or armor's type, exactly one. Gloves and boots may have one; None: they go with any armor. None on anything else.")]
        public ArmorType Armor;
        [Min(0)]
        public int Rank;
        public List<StatModifierEntry> Modifiers = new List<StatModifierEntry>();
        [Min(0)]
        [Tooltip("0 = can't be enhanced; only main-slot equipment above the starting rank can.")]
        public int MaxEnhancementLevel;
        [Tooltip("Added once per enhancement level while equipped.")]
        public List<StatModifierEntry> EnhancementModifiers = new List<StatModifierEntry>();
        [Tooltip("How the item is drawn on a character; used only by main-slot equipment. Empty clips: not drawn.")]
        public GearLook Look = new GearLook();
        [Header("Scroll")]
        public ScrollCategory ScrollCategory;
        public ScrollType ScrollType;
        [Header("Consumable")]
        [Tooltip("The skill the consumable casts on its user, or, one with Target FallenAlly, on a dead member's body.")]
        public SkillAsset? UseSkill;
        [Tooltip("When autobattle uses it from a looped skill-bar slot; FallenMember goes with a FallenAlly use skill, and only with one.")]
        public ConsumableTrigger UseTrigger;
        [Min(1)]
        [Tooltip("The level the use skill's buff counts at against the exclusive buffs on a unit (a skill's buff counts at the skill's level). Above 1 only on a consumable whose use skill applies an effect.")]
        public int EffectPriority = 1;
        [Header("Recipe")]
        [Tooltip("The recipe an item of kind Recipe teaches the player; required there, empty on anything else. One item per recipe, and none for one known from the start.")]
        public RecipeAsset? TaughtRecipe;
    }
}
