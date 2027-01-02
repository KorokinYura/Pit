using System;
using System.Collections.Generic;
using Pit.Sim.Content;
using UnityEngine;
using UnityEngine.Serialization;

namespace Pit.ContentAssets
{
    /// <summary>A skill definition; its key is the asset name.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Skill")]
    public sealed class SkillAsset : ScriptableObject
    {
        /// <summary>
        /// The ways a cone is drawn for: from straight up the screen over right to straight down, evenly; the ways to the left
        /// are their mirror images, sixteen in all.
        /// </summary>
        public const int DrawnConeWays = 9;

        [Header("Interface")]
        [Tooltip("What the interface calls it; empty: its key. Presentation only, like the icon: no rule reads it.")]
        public string DisplayName = "";
        [TextArea]
        [Tooltip("One line without numbers (they live in the fields below), shown in its tooltip.")]
        public string Description = "";
        [Tooltip("Empty: the interface draws an empty slot.")]
        public Sprite? Icon;
        [Tooltip("Its header in the skills window (active: Physical to Toggle; passive: Class, Weapon, Items). Presentation only: no rule reads it. None for a skill no window lists (an enemy's, a consumable's).")]
        public SkillCategory Category;
        [Tooltip("How a character that uses it moves. Strike is the attack of whatever it holds, a shot for a bow; a figure whose body or any worn piece has no clip of the motion (an enemy's) strikes too. Presentation only: no rule reads it.")]
        public SwingMotion Motion;
        [Tooltip("Its spell as it is born and grows in front of the one who casts it, from the start of the swing until it leaves: the frame goes by the share of the cast that has passed, so it fits every cast speed. Pivot in the middle, drawn facing right. Presentation only. Empty: nothing grows.")]
        public Sprite[] CastClip = Array.Empty<Sprite>();
        [Tooltip("The mark on the ground where its area will fall, from the start of the swing to the impact: the frame goes by the share of the cast that has passed, and it follows the target. Pivot in the middle, drawn for the Area Radius. Presentation only. Only on a skill whose Target is Enemy, with an Area Radius and no Projectile Speed. Empty: no mark.")]
        public Sprite[] CastCircle = Array.Empty<Sprite>();
        [Tooltip("What falls on its area in the cast's last moments: played once, so that it is over at the impact, where the Area Clip goes on; a cast shorter than it shows only its end. Pivot at the place it falls on. Presentation only. Only on a skill that may have a Cast Circle. Empty: nothing falls.")]
        public SpriteClip FallClip = new SpriteClip();
        [Header("Rules")]
        public SkillTarget Target = SkillTarget.Enemy;
        [Tooltip("Edge distance in world units. For a Group skill: the radius from the user's body within which its group's members are reached; above 0. For Enemies Around and Enemies In Cone: how far from the user's body enemies are hit; above 0. With an AreaRadius at least 0.5: a use by hand at a point counts it from the user's center.")]
        public float Range;
        [Min(0f)]
        [Tooltip("The nearest edge distance to its target it can be used from, on every level; below Range. Nearer the use is refused, and nobody steps back for it. 0: none. Only on an active skill used on one enemy: never a toggle, a basic attack or one with an Area Radius.")]
        public float MinRange;
        public int CooldownTicks;
        [Min(0)]
        [Tooltip("Mana a use costs, taken when its swing starts and not given back when the hit is wasted; without enough mana it can't be used. Never on a passive, a basic attack, an enemy's skill or a consumable's use skill.")]
        public int ManaCost;
        [Min(0)]
        [Tooltip("The physical part of a hit: percent of the user's physical attack, divided by the target's physical defense; adds to Magic Damage Percent. Only on a skill used on enemies (Target Enemy, Enemies Around or Enemies In Cone).")]
        public int DamagePercent;
        [Min(0)]
        [Tooltip("The magic part of a hit: percent of the user's magic attack, divided by the target's magic defense; adds to Damage Percent. Only on a skill used on enemies (Target Enemy, Enemies Around or Enemies In Cone).")]
        public int MagicDamagePercent;
        [Tooltip("Which crit stats the skill uses and which speed times its hit: AttackSpeed (Physical) or CastSpeed (Magic). The user's basic attack always uses the basic crit stats and AttackSpeed.")]
        [FormerlySerializedAs("DamageKind")]
        public SkillKind Kind;
        [Min(0)]
        [Tooltip("Ticks from the swing's start to its impact, where the hit lands, at a speed of 100; 0 lands at once. Shortened by AttackSpeed (basic attack, Physical) or CastSpeed (Magic). Using a consumable ignores it; a passive skill keeps 0.")]
        public int ImpactTicks;
        [Range(1, ContentBlobBuilder.MaxHitCount)]
        [Tooltip("How many hits one use lands, one after another, each with its own damage roll, crit and effect chance; mana and cooldown are spent once. A hit that reaches nobody ends the use. Above 1 only on an active skill used on enemies, never a toggle or a basic attack.")]
        public int HitCount = 1;
        [Min(0)]
        [Tooltip("Ticks between two hits at a speed of 100, shortened as Impact Ticks is, never below one. At least 1 with a Hit Count above 1.")]
        public int HitIntervalTicks;
        [Min(0f)]
        [Tooltip("Tiles a second its projectile flies at: the hit leaves at the impact, flies after the target and lands when it reaches it. Keep it well above walking speed, or a target that walks away is never hit. 0: no projectile, the hit lands at the impact. Only on an active skill whose Target is Enemy, never a toggle.")]
        public float ProjectileSpeed;
        [Tooltip("A use starts only when nothing tall stands between the user and its target or the aimed place, as for a shot; else the user walks until the line is clear. Asked only at the start: a target that hides later is still hit. Only on an active skill whose Target is Enemy, never a toggle, one with a Projectile Speed (a shot always needs the line) or one with a Charge Speed.")]
        public bool NeedsClearLine;
        [Tooltip("The flying projectile, a loop (of one frame, if it doesn't change as it flies) drawn pointing right, pivot at its center; it is turned along its way on the screen. Presentation only, but required with a Projectile Speed.")]
        public SpriteClip ProjectileClip = new SpriteClip();
        [Tooltip("Played once on the body its blow or its projectile hits, beside what every hit shows: a blocked hit has it too, a parried one doesn't. Pivot in the middle of the body, drawn for a hit to the right. Presentation only. Only on a skill whose Target is Enemy, without an Area Radius, that does damage. Empty: the hit looks like any other.")]
        public SpriteClip HitClip = new SpriteClip();
        [Tooltip("What its hit does to the ground: played once at the feet of whoever it strikes, one that falls too, drawn as an Area Clip is. A blocked hit has it too, a parried one doesn't, nor one in the shallows. Presentation only. Only on a skill that may have a Hit Clip. Empty: nothing.")]
        public AreaClip StruckClip = new AreaClip();
        [Min(0f)]
        [Tooltip("The hit lands on every enemy of the user this close to its target, in tiles from the target's center to a body's edge, the target included; walls don't stop it. 0: only the target. Only on an active skill whose Target is Enemy, never a toggle or a basic attack.")]
        public float AreaRadius;
        [Range(0, ContentBlobBuilder.MaxConeAngle)]
        [Tooltip("The whole opening, in degrees, of the cone the hit covers from the user toward its target; it keeps the way it had when the swing started. ContentBlobBuilder.MinConeAngle to MaxConeAngle with Target Enemies In Cone, 0 on any other skill.")]
        public int ConeAngle;
        [Min(0)]
        [Tooltip("The most enemies one area hits, the nearest first; 0: all of them. Only on a skill with an Area Radius or with Target Enemies Around or Enemies In Cone.")]
        public int MaxTargets;
        [Tooltip("Played once at the middle of each round area that lands (around the user, around the target or a burst), drawn for the area's size: a part on the ground and strips that stand among the units. Presentation only. Empty: only its hits' own effects; every skill with an area, its own or from an upgrade, ships with one.")]
        public AreaClip AreaClip = new AreaClip();
        [Tooltip("The same for a cone, at the user's feet, a clip for each of the nine ways on the screen: straight up first, then every 22.5 degrees clockwise to straight down; the ways to the left are mirrored. Empty on any other skill.")]
        public AreaClip[] ConeClips = Array.Empty<AreaClip>();
        [Tooltip("The effect its hit applies to each target. A debuff only on a skill used on enemies (Target Enemy, Enemies Around or Enemies In Cone).")]
        public EffectAsset? Effect;
        [Range(0, 1000)]
        [Tooltip("The chance that a debuff lands, in tenths of a percent, before the target's debuff resist. 1000 with a buff or a stun, which always land.")]
        public int EffectChancePermille = 1000;
        [Tooltip("Only with Target Enemies Around: for whoever comes near. On autobattle it is used when the character's target, or an enemy that fights its group, is within the range, and the character never walks up for it.")]
        public bool StrikesWhoComesNear;
        [Min(0f)]
        [Tooltip("Tiles each hit knocks its target back, away from the user (a shot: along its way; a burst: from its middle), on every level; the target's Resistance shortens it, a control immune enemy stays, and a pushed unit loses its swing. 0: none. Only on an active skill used on enemies, never a toggle.")]
        public float PushDistance;
        [Min(0f)]
        [Tooltip("Tiles a second the user runs straight at the target before the blow, through other units, whatever its own speed, on every level; the use needs a way its body fits through, and Impact Ticks counts from the arrival. 0: no charge. Only on a class's or an enemy's active skill with one blow at one enemy (Target Enemy, no Area Radius, no Projectile Speed, Hit Count 1), never a toggle, a basic attack or a consumable's use skill, and nothing upgrades it. Its way in one tick stays within the config's SensorMargin. The streaks of light behind it (PresentationConfig, ChargeStreaks) are drawn for one tile a tick: at a lower speed neighbouring ones overlap, at a higher one they leave gaps.")]
        public float ChargeSpeed;
        [Tooltip("With a target to fight, the enemy uses it not on that one but on the farthest living character it covers within its territory; a taunted enemy only on its taunter. With a Charge Speed its Range may go past the config's MinSearchRadius, up to DefaultSearchRadius, since its user then lands beside the target. Only on an enemy's active skill used on one enemy, never a toggle, a basic attack or one with an Area Radius.")]
        public bool PicksFarthest;
        [Tooltip("The enemy it calls, each time its user's health falls to one of the Health Triggers; they appear Summon Min Distance to Summon Max Distance away with its target as their attacker. Needs Summon Count, Summon Max Distance and Health Triggers. Not a dummy nor a wide enemy (Body Radius 0.5 or more), and it calls nobody itself. Only on an enemy's active skill with Target Self that does nothing else, and that enemy stands only in boss locations. Empty: it calls nobody.")]
        public EnemyAsset? Summon;
        [Range(0, ContentBlobBuilder.MaxSummonCount)]
        [Tooltip("How many enemies one use calls: at least 1 with a Summon, 0 without one.")]
        public int SummonCount;
        [Min(0f)]
        [Tooltip("The nearest the called ones appear, in tiles from its user's center to the center of their cell. At most Summon Max Distance; 0 without a Summon.")]
        public float SummonMinDistance;
        [Min(0f)]
        [Tooltip("The farthest the called ones appear, measured the same way; whoever finds no free cell between the two takes the nearest free one anywhere. Above 0 with a Summon, 0 without one.")]
        public float SummonMaxDistance;
        [Tooltip("Percents of its user's maximum health, each from 1 to 99 and below the one before, at most 4 of them: when its health falls to one or below, the enemy uses the skill before anything else, once for each. Only with a Summon.")]
        public List<int> HealthTriggers = new List<int>();
        [Range(0, 100)]
        [Tooltip("Percent of each target's MaxHp restored at once; adds to Heal Amount and Heal Magic Percent.")]
        public int HealPercent;
        [Min(0)]
        [Tooltip("HP restored to each target at once; adds to Heal Percent and Heal Magic Percent.")]
        public int HealAmount;
        [Min(0)]
        [Tooltip("Percent of the user's magic attack restored to each target at once, may be above 100; adds to Heal Percent and Heal Amount.")]
        public int HealMagicPercent;
        [Range(0, 100)]
        [Tooltip("Percent of each target's MaxMana restored at once; adds to Mana Amount. Only on an active Self, Ally or Group skill.")]
        public int ManaPercent;
        [Min(0)]
        [Tooltip("Points of mana restored to each target at once; adds to Mana Percent. Only on an active Self, Ally or Group skill.")]
        public int ManaAmount;
        [Tooltip("It can't be used on a character that knows it at any level, so never on its user either: two who know it would have endless mana. Only on an active skill whose Target is Ally.")]
        public bool SkipsItsKnowers;
        [Min(1)]
        [Tooltip("On autobattle it is used only when at least this many members in its range, the user counted, are below their own heal thresholds; by hand it asks nothing. Above 1 only on an active skill whose Target is Group and that heals.")]
        public int LeastInNeed = 1;
        [Range(0, 100)]
        [Tooltip("Percent of its maximum health and mana a dead member of the group gets up with: 1 to 100 on a Fallen Ally skill, 0 on any other.")]
        public int RevivePercent;
        [Header("Passive")]
        [Tooltip("Never used; it works through its passive data while the character knows it.")]
        public bool IsPassive;
        public List<StatModifierEntry> PassiveModifiers = new List<StatModifierEntry>();
        [Min(0)]
        public int InventorySlotBonus;
        [Tooltip("A passive only: while the character knows it, a second weapon of one of these types fits the off hand, alone or beside another of them. One-handed types only; none: no weapon fits the off hand.")]
        public WeaponType PairedWeapons;
        [Tooltip("A passive only: while the character knows it, a shield fits the off hand beside a weapon of one of these types. Two-handed melee weapons only; none: a two-handed weapon needs the off hand empty.")]
        public WeaponType ShieldBeside;
        [Tooltip("A passive only: it works only with a weapon of its Weapons in each hand, not in either. Its Weapons must be one-handed types.")]
        public bool NeedsPair;
        [Range(0, 1000)]
        [Tooltip("A passive with Needs Pair only: the chance to parry a basic attack or a physical skill that strikes from near, which cancels the whole hit, in tenths of a percent (150 = 15%). Several such passives add up. Such a passive has no raises.")]
        public int ParryChancePermille;
        [Range(0, 1000)]
        [Tooltip("A passive with a Parry Chance Permille only: the chance to strike the attacker back with the basic attack after a parry, in tenths of a percent (500 = 50%).")]
        public int CounterChancePermille;
        [Tooltip("A passive only: the active skill it makes better while the character knows it and meets this passive's own requirements; several upgrades of one skill add up. An active skill used on enemies, never a basic attack or a toggle. An upgrade has no raises. None: no upgrade.")]
        public SkillAsset? UpgradedSkill;
        [Range(0, ContentBlobBuilder.MaxHitCount)]
        [Tooltip("An upgrade only: how many more hits a use of the upgraded skill lands. That skill needs a Hit Interval Ticks of at least 1, and with all its upgrades it lands at most ContentBlobBuilder.MaxHitCount hits.")]
        public int ExtraHits;
        [Min(0f)]
        [Tooltip("An upgrade only: tiles added to the upgraded skill's Area Radius; a skill without an area gets one around its target. Only when that skill's Target is Enemy.")]
        public float ExtraAreaRadius;
        [Tooltip("An upgrade only: a debuff that every hit of the upgraded skill applies besides that skill's own effect, by this upgrade's Effect Chance Permille. Only one upgrade of a skill may have one.")]
        public EffectAsset? ExtraEffect;
        [Tooltip("An upgrade only: what the interface calls the upgraded skill for a character this upgrade works for; of several such upgrades the one latest on the class's Learnable list names it. Empty: the skill keeps its name. Presentation only, like Display Name: no rule reads it.")]
        public string UpgradedName = "";
        [Header("Toggle")]
        [Tooltip("Switched on and off instead of used: its effect works while it is on and its mana lasts. Active, with Target Self and an effect of its own that lasts 0 ticks and has no exclusive group; no damage, heal, mana restore, mana cost, cooldown or impact ticks. Never looped, and never a basic attack, an enemy's skill or a consumable's use skill.")]
        public bool IsToggle;
        [Tooltip("A toggle only: of a group, a character has one switched on, the newest whatever the levels. Empty: none.")]
        public string ToggleGroup = "";
        [Min(0)]
        [Tooltip("A toggle only: mana taken every second while it works, in hundredths of a point (50 is half a point). Without that much it falls asleep.")]
        public int ManaDrain;
        [Header("Requirements")]
        [Tooltip("Usable (a passive: works) only while the character holds a weapon of one of these types, in either hand; none: no weapon needed. Never on a basic attack, a consumable's use skill, an enemy's skill, or a passive that gives the hands a right or adds inventory slots.")]
        public WeaponType Weapons;
        [Tooltip("A passive only: works only while the character's body armor is of one of these types; none: any armor or none.")]
        public ArmorType Armors;
        [Header("Levels")]
        [Tooltip("The fields above are level 1; these are levels 2 and up, in order, each with its needs. Empty: one level. Never on a basic attack, an enemy's skill, a consumable's use skill, or a passive that gives the hands a right or adds inventory slots.")]
        public List<SkillLevelEntry> Raises = new List<SkillLevelEntry>();
    }
}
