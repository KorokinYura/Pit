using System;
using Pit.ContentAssets;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Progression;
using Pit.Sim.Setup;
using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;

namespace Pit.Authoring
{
    /// <summary>
    /// Every simulation setting and balance value in one place. Baking puts the config, the rules singletons, physics
    /// settings and the starting clock, id allocator and random state on one entity. Defaults are the plan's values.
    /// </summary>
    public sealed class SimConfigAuthoring : MonoBehaviour, ISimSettings
    {
        [Header("Simulation")]
        [Min(1)]
        public int TicksPerSecond = 10;
        [Tooltip("Seed of the simulation random; 0 is not a valid seed and is treated as 1.")]
        public uint RandomSeed = 1;
        [Min(1f)]
        public float LocationSpacing = 1000f;
        [Min(0)]
        [Tooltip("How many ticks after its last group left a location stands still: nobody in it moves or fights until a group comes. Long enough for its enemies to walk home. 0: no location ever does.")]
        public int FreezeDelayTicks = 300;

        [Header("A new game")]
        [Tooltip("Where the first character begins, at the location's entry; a new game has only this location open. Not the hub nor a boss location. Empty: every location is open and the first group stays in the hub.")]
        public LocationAsset? StartLocation;

        [Header("Roster and items")]
        [Min(1)]
        public int InventorySlotCount = 20;
        [Min(1)]
        [Tooltip("How many filled slots (stacks) the shared stash holds; a partly filled stack still takes more of its item when it is full.")]
        public int StashCapacity = 1000;
        [Min(1)]
        public int SkillBarSlotCount = 30;
        [Min(1)]
        [Tooltip("How many characters the player may have at all, in groups and without one, the dead too; no more are hired. A save with more keeps them.")]
        public int CharacterLimit = 100;
        [Min(1)]
        [Tooltip("How many characters may be in groups at once at the start of a game; quest rewards raise it.")]
        public int StartingActiveCharacterLimit = 3;
        [Range(0, 100)]
        [Tooltip("A new character's heal threshold: below this percent of MaxHp autobattle drinks a healing potion or uses a heal skill.")]
        public int DefaultHealThresholdPercent = 50;
        [Range(0, 100)]
        [Tooltip("A new character's mana threshold: below this percent of MaxMana autobattle drinks a mana potion or uses a skill that restores mana. Below it the character also keeps its own mana: a looped skill that costs mana and restores an ally's waits.")]
        public int DefaultManaThresholdPercent = 30;
        [Min(1)]
        [Tooltip("How many quests the quest log holds at once.")]
        public int MaxActiveQuests = 5;
        [Min(0)]
        [Tooltip("How many ticks a character stays fallen before Rejoin can bring it back into its group's location.")]
        public int RejoinDelayTicks = 0;
        [Min(1)]
        [Tooltip("How many ticks a character raised by a skill takes to get up from where it lay; until then it counts as dead.")]
        public int RiseTicks = 10;
        [Min(1)]
        [Tooltip("How many ticks a group stays in a boss's den once the boss is dead, to pick up its loot; then it is home.")]
        public int BossRunLootTicks = 300;
        [Min(1)]
        [Tooltip("How many ticks a group of which nobody lives stays in a boss's den; then it is home, alive.")]
        public int BossRunWipeTicks = 30;
        [Min(0.001f)]
        [Tooltip("How far apart (edge to edge) two living characters in one location may stand for one to hand the other an item. Above 0.")]
        public float HandOverDistance = 2f;
        [Min(1.4143f)]
        [Tooltip("How far a living character's body may stand from an NPC to talk to it, to take its quests and to claim them. At least the square root of 2: from the middle of every cell beside it.")]
        public float TalkRange = 1.5f;
        [Min(0.001f)]
        [Tooltip("How near a living character's body comes to a passage between locations to find it and to go through it. Above 0.")]
        public float PassageRange = 1f;

        [Header("Loot")]
        [Min(1)]
        public int GroundItemDespawnTicks = 600;
        [Min(0f)]
        [Tooltip("How near (edge to edge) a living enemy keeps autobattle from walking to a body and from picking up loot (a calm passive one doesn't), and, calm or not, makes it spend mana on a buff without a target; a calm one not on such a walk.")]
        public float LootSafeRadius = 5f;
        [Min(0f)]
        public float PickupRadius = 0.3f;
        [Min(0f)]
        public float LootScatter = 0.3f;

        [Header("Stats and combat")]
        [Min(1)]
        public int MinSpeedPercent = 10;
        [Min(0)]
        [Tooltip("The share of its maximum health a character regains every RegenIntervalTicks, in permille (10 = 1%). Enemies don't regenerate, but for one led out (LedOutHealPercent).")]
        public int HpRegenPermille = 10;
        [Min(0)]
        [Tooltip("The share of its maximum mana a character regains every RegenIntervalTicks, in permille (10 = 1%).")]
        public int ManaRegenPermille = 10;
        [Min(0)]
        [Tooltip("Percent added to both attacks, both defenses and the block defense of a character by every level above 1. Health and mana grow by the class's GrowthPerLevel instead.")]
        public int LevelBonusPercent = 1;
        [Min(1)]
        [Tooltip("A base stat of this many points (Strength and the other five, on the class) changes nothing: every point above it adds the percent below to what the stat multiplies, every point below it takes it off, never more than 90%.")]
        public int NeutralBaseStat = 30;
        [Min(0)]
        [Tooltip("A point of Strength: physical attack. In tenths of a percent (30 = 3%), as all of these.")]
        public int StrengthAttackPermille = 30;
        [Min(0)]
        [Tooltip("A point of Strength: the crit power of basic attacks and physical skills. In tenths of a percent.")]
        public int StrengthCritPowerPermille = 10;
        [Min(0)]
        [Tooltip("A point of Dexterity: move speed. Small, since on a long walk a group stretches by it. In tenths of a percent.")]
        public int DexterityMoveSpeedPermille = 5;
        [Min(0)]
        [Tooltip("A point of Dexterity: attack speed. In tenths of a percent.")]
        public int DexterityAttackSpeedPermille = 10;
        [Min(0)]
        [Tooltip("A point of Dexterity: the crit chance of basic attacks and physical skills. In tenths of a percent.")]
        public int DexterityCritChancePermille = 10;
        [Min(0)]
        [Tooltip("A point of Vitality: max health, and health regeneration, a share of it. In tenths of a percent.")]
        public int VitalityMaxHpPermille = 30;
        [Min(0)]
        [Tooltip("A point of Intelligence: magic attack. In tenths of a percent.")]
        public int IntelligenceMagicAttackPermille = 30;
        [Min(0)]
        [Tooltip("A point of Intelligence: the crit power of magic skills. In tenths of a percent.")]
        public int IntelligenceCritPowerPermille = 10;
        [Min(0)]
        [Tooltip("A point of Wisdom: cast speed. In tenths of a percent.")]
        public int WisdomCastSpeedPermille = 10;
        [Min(0)]
        [Tooltip("A point of Wisdom: the crit chance of magic skills. In tenths of a percent.")]
        public int WisdomCritChancePermille = 10;
        [Min(0)]
        [Tooltip("A point of Willpower: max mana, and mana regeneration, a share of it. In tenths of a percent.")]
        public int WillpowerMaxManaPermille = 10;
        [Min(0)]
        [Tooltip("Of a pair of weapons: the percent of the weaker one's attack that is added to the stronger one's.")]
        public int DualWieldWeakerPercent = 20;
        [Min(1)]
        [Tooltip("What a pair of weapons makes of both attacks, in percent. Times DualWieldSpeedPercent it is at least 1 (100% x 100%), so a second weapon never lowers the damage a second.")]
        public int DualWieldAttackPercent = 125;
        [Min(1)]
        [Tooltip("The speed of a pair's basic attack, in percent of the stronger weapon's.")]
        public int DualWieldSpeedPercent = 80;
        [Range(0, 1000)]
        [Tooltip("The most that all a holder's chances to block with a shield (BlockChance) add up to, in tenths of a percent (900 = 90%).")]
        public int MaxBlockChance = 900;
        [Min(1)]
        [Tooltip("Ticks between the two blows of a basic attack with a pair of weapons, shortened by attack speed as the time to the first is.")]
        public int DualWieldHitIntervalTicks = 3;
        [Min(1)]
        [Tooltip("Ticks from a parry to the blow back at the attacker, so that the parry is seen first. The parry's motion takes about half a second.")]
        public int CounterDelayTicks = 4;
        [Min(1)]
        [Tooltip("Health and mana regenerate once every this many ticks, for everyone at once.")]
        public int RegenIntervalTicks = 50;
        [Range(0, 100)]
        [Tooltip("A toggle skill that fell asleep without mana wakes when mana is back at this percent of the maximum.")]
        public int ToggleWakePercent = 30;
        [Min(0)]
        [Tooltip("The least a hit takes, in whole points, however high the defense.")]
        public int MinDamage = 1;
        [Min(1)]
        [Tooltip("The defense against which a hit deals exactly its attack; a hit is attack * this / defense.")]
        public int DefenseUnit = 100;
        [Range(0, 100)]
        public int DamageSpreadPercent = 10;
        [Min(1)]
        public int HalfChanceResist = 100;
        [Min(1)]
        public int XpBase = 50;

        [Header("Movement")]
        [Min(0f)]
        public float BaseMoveSpeed = 2.5f;
        [Min(1)]
        public int RepathIntervalTicks = 5;
        [Min(0.001f)]
        public float WaypointReachDistance = 0.1f;
        [Min(0f)]
        public float RetargetDistance = 0.5f;
        [Min(0f)]
        public float YieldDistance = 0.1f;
        [Tooltip("Extra reach of unit sensor queries, since the physics world is one step old: at least the fastest unit's speed per tick.")]
        [Min(0f)]
        public float SensorMargin = 1f;
        [Min(0.001f)]
        [Tooltip("Tiles a second a knocked back unit flies at. Above 0; its way in one tick stays within SensorMargin.")]
        public float PushSpeed = 8f;
        [Min(0.001f)]
        [Tooltip("Edge distance to its target within which a charge has arrived and its blow starts. More than a unit of 100% speed walks in a tick (BaseMoveSpeed / TicksPerSecond), since the target steps on after the runner aimed. So it covers a target at the ordinary walking speed; one much faster that runs away outlasts the charge, which then ends without a blow.")]
        public float ChargeStopDistance = 0.4f;
        [Tooltip("Gap between neighbouring bodies when a group enters a location in formation.")]
        [Min(0f)]
        public float FormationGap = 0.2f;
        [Tooltip("How many cells one path search may expand; past it the unit walks a partial path toward the target and searches again once past the leg's middle, at its end, or when stuck (StuckDistance).")]
        [Min(1)]
        public int MaxSearchNodes = 8000;
        [Tooltip("A unit whose way left along its path shrank by less than this since the last repath check made no progress (held against a wall or blocked) and searches again. Above 0, and below what the slowest unit (MinSpeedPercent of BaseMoveSpeed) walks in RepathIntervalTicks, so a slowed unit is not taken for a stuck one; keep it well below, so a slowest unit that waits a tick or two of the interval still counts as progressing.")]
        [Min(0.001f)]
        public float StuckDistance = 0.05f;

        [Header("AI")]
        [Min(0f)]
        public float ReturnHomeDistance = 0.2f;
        [Min(1)]
        [Tooltip("An enemy that was attacked (damage, a knockback or a debuff, landed or not) goes for its attacker, one inside its territory (the enemy's LeashRange), while no character it can reach is in its aggro range, and walks home once nobody has attacked it for this many ticks. A call for help from its clan counts as an attack on it. For as long a passive enemy also goes for whoever is in its aggro range.")]
        public int RetaliationTicks = 50;
        [Range(0, 100)]
        [Tooltip("An enemy that loses its target because that one stands outside its territory (the enemy's LeashRange) regains this percent of its maximum health every second until it is home or has a target again. 0 gives nothing back.")]
        public int LedOutHealPercent = 20;
        [Min(1)]
        [Tooltip("An enemy, or a character on autobattle, remembers whom it goes after while its way there is longer than the straight line by more than this percent: round a grove, a fence or water. A lone tree should stay below it.")]
        public int DetourPercent = 25;
        [Min(0)]
        [Tooltip("A unit that remembers its target follows it for as long as that way was and this percent of it more, though it no longer sees it: room for a crowd in a narrow place. Whoever walks off is given up on after it.")]
        public int ChaseRoomPercent = 25;
        [Range(1, 100)]
        [Tooltip("A unit that follows a remembered target pays for the way it really walks. One that others block pays this percent of the step it could walk, so waiting in a crowd costs little and a chase blocked for good still ends.")]
        public int BlockedStepPercent = 25;
        [Min(0f)]
        [Tooltip("A skill that reaches at least this far (edge distance) is used from the nearest place that covers its target when water or a fence stands between; one that reaches less has to be beside its target, so its user goes round. Above the melee ranges, at most the resurrection scroll's.")]
        public float MinStandRange = 1.5f;
        [Min(1)]
        [Tooltip("How much one search for such a place may cost while there is a way round: the map cells it looks at and its lines of sight together. One that runs out changes nothing: the unit walks on and asks again. With no way at all the path search's own limit (MaxSearchNodes) holds.")]
        public int StandSearchCells = 600;
        [Min(1)]
        [Tooltip("How many map cells and lines of sight all such searches of one tick may cost together. The search that passes it is still finished; whoever asks after it goes on as before and asks again in the next tick. A skill used by hand never waits.")]
        public int StandCellsPerTick = 1600;
        [Min(0f)]
        [Tooltip("A new character's autobattle search distance: how far from its body (edge distance) it looks for enemies and loot. An enemy's charge that Picks Farthest may reach this far and no farther (checked at bake).")]
        public float DefaultSearchRadius = 12f;
        [Min(0f)]
        [Tooltip("The smallest search distance a character can set; no enemy attack or enemy-targeted skill may reach farther, but for a charge that Picks Farthest, up to Default Search Radius (checked at bake). Above 0.")]
        public float MinSearchRadius = 5f;
        [Min(0f)]
        [Tooltip("The largest search distance a character can set.")]
        public float MaxSearchRadius = 20f;
        [Min(0.001f)]
        [Tooltip("How far from its body (edge distance) a character under manual control looks for an enemy to attack by itself, while its auto-attack is on and it has no order. At least MinSearchRadius, so it answers whoever can hit it.")]
        public float AutoAttackRadius = 5f;
        [Min(0f)]
        [Tooltip("Defend: a member other than the leader skips enemies farther than its search distance + this from the leader, and walks back to the leader when idle and farther than this (edge distances).")]
        public float RegroupDistance = 4f;
        [Min(0f)]
        [Tooltip("A member walking back to its leader stops this far from it (edge distance). At most RegroupDistance.")]
        public float RegroupStopDistance = 2f;
        [Min(0f)]
        [Tooltip("A character ordered to follow an ally walks to it while farther than this from it (edge distance).")]
        public float FollowDistance = 2f;
        [Min(0f)]
        [Tooltip("A character walking to the ally it follows stops this far from it (edge distance). At most FollowDistance.")]
        public float FollowStopDistance = 1f;
        [Min(1)]
        [Tooltip("A character on autobattle whose path to its target (an enemy, or a dead member's body it walks to so as to raise it) failed does not walk to that one again for this many ticks (it remembers up to DroppedTarget.Capacity such targets; with more, it starts no walk toward a new target before RepathIntervalTicks have passed since its failed search). Long enough to fight the reachable enemies meanwhile, so each unreachable one costs one failed search per wait instead of one every RepathIntervalTicks; short enough that a target that moved away from the obstacle is tried again soon.")]
        public int UnreachableRetryTicks = 100;
        [Min(1)]
        [Tooltip("A character on autobattle whose walk to a dead member's body or to loot is held up, mostly by calm enemies in a narrow place, or finds no way to loot, attacks for this many ticks as if that weren't there. Long enough to get to an enemy within the default search distance: one it can't hit in time it walks to and back from again and again. At most UnreachableRetryTicks.")]
        public int HeldUpRetryTicks = 60;

        [Header("Economy")]
        [Min(0)]
        public long StartingGold = 0;
        [Min(0)]
        public int HireCost = 1000;
        [Min(0)]
        [Tooltip("How many first characters are hired for free.")]
        public int FreeHires = 1;
        [Range(0, 100)]
        public int SellPricePercent = 25;
        [Tooltip("The crystal item that dismantling and broken items yield.")]
        public ItemAsset? Crystal;
        [Min(1)]
        public int CrystalValue = 500;
        [Tooltip("How many recent sales the shop keeps for buyback; 0 turns buyback off. At most 999: the shop's count box fits \"999/999\".")]
        [Range(0, 999)]
        public int BuybackCapacity = 10;

        [Header("Enhancement")]
        [Tooltip("Success chance in permille of a scroll on an item of each level: entry 0 is +0 → +1. Past the table an item can't be enhanced.")]
        public int[] EnhanceSuccessChancePermille = { 1000, 1000, 1000, 1000, 600, 600, 400, 400, 100, 100 };

        /// <summary>Keeps the chance table within 0…1000 per entry and within what EnhancementRules can hold, so the inspector shows what will be baked; CreateEnhancementRules clamps again for values set from code.</summary>
        private void OnValidate()
        {
            int capacity = new EnhancementRules().SuccessChancePermille.Capacity;
            if (EnhanceSuccessChancePermille.Length > capacity)
            {
                System.Array.Resize(ref EnhanceSuccessChancePermille, capacity);
            }

            for (int level = 0; level < EnhanceSuccessChancePermille.Length; level++)
            {
                EnhanceSuccessChancePermille[level] = math.clamp(EnhanceSuccessChancePermille[level], 0, 1000);
            }
        }

        /// <summary>Throws ArgumentException unless HandOverDistance &gt; 0, TalkRange is finite and ≥ √2, PassageRange is finite and &gt; 0, 0 ≤ DefaultManaThresholdPercent ≤ 100, RiseTicks, BossRunLootTicks and BossRunWipeTicks ≥ 1 and FreezeDelayTicks ≥ 0.</summary>
        public SimConfig CreateSimConfig()
        {
            if (!(HandOverDistance > 0f))
            {
                throw new ArgumentException($"SimConfigAuthoring needs HandOverDistance ({HandOverDistance}) > 0.");
            }

            if (!(TalkRange >= math.SQRT2) || math.isinf(TalkRange))
            {
                throw new ArgumentException($"SimConfigAuthoring needs a finite TalkRange ({TalkRange}) >= the square root of 2.");
            }

            if (!(PassageRange > 0f) || math.isinf(PassageRange))
            {
                throw new ArgumentException($"SimConfigAuthoring needs a finite PassageRange ({PassageRange}) > 0.");
            }

            if (DefaultManaThresholdPercent < 0 || DefaultManaThresholdPercent > 100)
            {
                throw new ArgumentException($"SimConfigAuthoring needs 0 <= DefaultManaThresholdPercent ({DefaultManaThresholdPercent}) <= 100.");
            }

            if (RiseTicks < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs RiseTicks ({RiseTicks}) >= 1.");
            }

            if (BossRunLootTicks < 1 || BossRunWipeTicks < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs BossRunLootTicks ({BossRunLootTicks}) and BossRunWipeTicks ({BossRunWipeTicks}) >= 1.");
            }

            if (FreezeDelayTicks < 0)
            {
                throw new ArgumentException($"SimConfigAuthoring needs FreezeDelayTicks ({FreezeDelayTicks}) >= 0.");
            }

            return new SimConfig
            {
                TicksPerSecond = TicksPerSecond,
                RandomSeed = Seed,
                GroundItemDespawnTicks = GroundItemDespawnTicks,
                InventorySlotCount = InventorySlotCount,
                StashCapacity = StashCapacity,
                SkillBarSlotCount = SkillBarSlotCount,
                CharacterLimit = CharacterLimit,
                StartingActiveCharacterLimit = StartingActiveCharacterLimit,
                LootSafeRadius = LootSafeRadius,
                PickupRadius = PickupRadius,
                LootScatter = LootScatter,
                LocationSpacing = LocationSpacing,
                FreezeDelayTicks = FreezeDelayTicks,
                DefaultHealThresholdPercent = DefaultHealThresholdPercent,
                DefaultManaThresholdPercent = DefaultManaThresholdPercent,
                MaxActiveQuests = MaxActiveQuests,
                RejoinDelayTicks = RejoinDelayTicks,
                RiseTicks = RiseTicks,
                BossRunLootTicks = BossRunLootTicks,
                BossRunWipeTicks = BossRunWipeTicks,
                HandOverDistance = HandOverDistance,
                TalkRange = TalkRange,
                PassageRange = PassageRange,
            };
        }

        public StartLocation CreateStartLocation()
        {
            return new StartLocation { LocationId = StartLocation != null ? new ContentId(StartLocation.name) : default };
        }

        /// <summary>Throws ArgumentException when StartLocation is the hub, which no group can be sent to, a boss location, which asks for a key, or isn't in the catalog.</summary>
        public void CheckStartLocation(ContentCatalog catalog)
        {
            if (StartLocation == null)
            {
                return;
            }

            if (StartLocation.IsHub || StartLocation.KeyItem != null || !catalog.Assets.Contains(StartLocation))
            {
                throw new ArgumentException($"SimConfigAuthoring.StartLocation is '{StartLocation.name}': a new game begins in a location of the content catalog that is not the hub and needs no key.");
            }
        }

        /// <summary>
        /// Throws ArgumentException unless both regenerations' permille, the level's bonus, every base stat's and
        /// DualWieldWeakerPercent are ≥ 0, NeutralBaseStat, DualWieldAttackPercent and DualWieldSpeedPercent ≥ 1, and the last two
        /// together make at least 1, and MaxBlockChance is 0 to 1000.
        /// </summary>
        public StatRules CreateStatRules()
        {
            if (MaxBlockChance < 0 || MaxBlockChance > 1000)
            {
                throw new ArgumentException($"SimConfigAuthoring needs MaxBlockChance ({MaxBlockChance}) in 0...1000.");
            }

            if (HpRegenPermille < 0 || ManaRegenPermille < 0)
            {
                throw new ArgumentException($"SimConfigAuthoring needs HpRegenPermille ({HpRegenPermille}) >= 0 and ManaRegenPermille ({ManaRegenPermille}) >= 0.");
            }

            if (NeutralBaseStat < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs NeutralBaseStat ({NeutralBaseStat}) >= 1.");
            }

            var bonuses = new[]
            {
                (nameof(LevelBonusPercent), LevelBonusPercent),
                (nameof(StrengthAttackPermille), StrengthAttackPermille),
                (nameof(StrengthCritPowerPermille), StrengthCritPowerPermille),
                (nameof(DexterityMoveSpeedPermille), DexterityMoveSpeedPermille),
                (nameof(DexterityAttackSpeedPermille), DexterityAttackSpeedPermille),
                (nameof(DexterityCritChancePermille), DexterityCritChancePermille),
                (nameof(VitalityMaxHpPermille), VitalityMaxHpPermille),
                (nameof(IntelligenceMagicAttackPermille), IntelligenceMagicAttackPermille),
                (nameof(IntelligenceCritPowerPermille), IntelligenceCritPowerPermille),
                (nameof(WisdomCastSpeedPermille), WisdomCastSpeedPermille),
                (nameof(WisdomCritChancePermille), WisdomCritChancePermille),
                (nameof(WillpowerMaxManaPermille), WillpowerMaxManaPermille),
                (nameof(DualWieldWeakerPercent), DualWieldWeakerPercent),
            };
            foreach (var (field, bonus) in bonuses)
            {
                if (bonus < 0)
                {
                    throw new ArgumentException($"SimConfigAuthoring needs {field} ({bonus}) >= 0.");
                }
            }

            if (DualWieldAttackPercent < 1 || DualWieldSpeedPercent < 1 || (long)DualWieldAttackPercent * DualWieldSpeedPercent < 100 * 100)
            {
                throw new ArgumentException($"SimConfigAuthoring needs DualWieldAttackPercent ({DualWieldAttackPercent}) and DualWieldSpeedPercent ({DualWieldSpeedPercent}) >= 1 and their product >= 100 * 100: a second weapon would lower the damage a second.");
            }

            return new StatRules
            {
                MinSpeedPercent = MinSpeedPercent,
                HpRegenPermille = HpRegenPermille,
                ManaRegenPermille = ManaRegenPermille,
                LevelBonusPercent = LevelBonusPercent,
                NeutralBaseStat = NeutralBaseStat,
                StrengthAttackPermille = StrengthAttackPermille,
                StrengthCritPowerPermille = StrengthCritPowerPermille,
                DexterityMoveSpeedPermille = DexterityMoveSpeedPermille,
                DexterityAttackSpeedPermille = DexterityAttackSpeedPermille,
                DexterityCritChancePermille = DexterityCritChancePermille,
                VitalityMaxHpPermille = VitalityMaxHpPermille,
                IntelligenceMagicAttackPermille = IntelligenceMagicAttackPermille,
                IntelligenceCritPowerPermille = IntelligenceCritPowerPermille,
                WisdomCastSpeedPermille = WisdomCastSpeedPermille,
                WisdomCritChancePermille = WisdomCritChancePermille,
                WillpowerMaxManaPermille = WillpowerMaxManaPermille,
                DualWieldWeakerPercent = DualWieldWeakerPercent,
                DualWieldAttackPercent = DualWieldAttackPercent,
                DualWieldSpeedPercent = DualWieldSpeedPercent,
                MaxBlockChance = MaxBlockChance,
            };
        }

        /// <summary>
        /// Throws ArgumentException unless 0 ≤ DamageSpreadPercent ≤ 100, DefenseUnit ≥ 1, DualWieldHitIntervalTicks ≥ 1, CounterDelayTicks ≥ 1 and
        /// MinDamage ≥ 0 fits an int in hundredths.
        /// </summary>
        public CombatRules CreateCombatRules()
        {
            if (MinDamage < 0 || MinDamage > int.MaxValue / StatRules.Point)
            {
                throw new ArgumentException($"SimConfigAuthoring needs 0 <= MinDamage ({MinDamage}) <= {int.MaxValue / StatRules.Point}.");
            }

            if (DefenseUnit < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs DefenseUnit ({DefenseUnit}) >= 1.");
            }

            if (DamageSpreadPercent < 0 || DamageSpreadPercent > 100)
            {
                throw new ArgumentException($"SimConfigAuthoring needs 0 <= DamageSpreadPercent ({DamageSpreadPercent}) <= 100.");
            }

            if (DualWieldHitIntervalTicks < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs DualWieldHitIntervalTicks ({DualWieldHitIntervalTicks}) >= 1.");
            }

            if (CounterDelayTicks < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs CounterDelayTicks ({CounterDelayTicks}) >= 1.");
            }

            return new CombatRules
            {
                MinDamage = MinDamage * StatRules.Point,
                DefenseUnit = DefenseUnit,
                DamageSpreadPercent = DamageSpreadPercent,
                DualWieldHitIntervalTicks = DualWieldHitIntervalTicks,
                CounterDelayTicks = CounterDelayTicks,
            };
        }

        /// <summary>Throws ArgumentException unless RegenIntervalTicks ≥ 1 and 0 ≤ ToggleWakePercent ≤ 100.</summary>
        public RegenRules CreateRegenRules()
        {
            if (RegenIntervalTicks < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs RegenIntervalTicks ({RegenIntervalTicks}) >= 1.");
            }

            if (ToggleWakePercent < 0 || ToggleWakePercent > 100)
            {
                throw new ArgumentException($"SimConfigAuthoring needs 0 <= ToggleWakePercent ({ToggleWakePercent}) <= 100.");
            }

            return new RegenRules { IntervalTicks = RegenIntervalTicks, ToggleWakePercent = ToggleWakePercent };
        }

        public EffectRules CreateEffectRules()
        {
            return new EffectRules { HalfChanceResist = HalfChanceResist };
        }

        public LevelingRules CreateLevelingRules()
        {
            return new LevelingRules { XpBase = XpBase };
        }

        /// <summary>
        /// Throws ArgumentException unless MaxSearchNodes ≥ 1 and 0 &lt; StuckDistance &lt; the slowest unit's walk in
        /// RepathIntervalTicks (BaseMoveSpeed × MinSpeedPercent / 100 × RepathIntervalTicks / TicksPerSecond), PushSpeed is finite
        /// and &gt; 0, and ChargeStopDistance is finite and above an ordinary unit's walk in a tick.
        /// </summary>
        public MovementRules CreateMovementRules()
        {
            if (MaxSearchNodes < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs MaxSearchNodes ({MaxSearchNodes}) >= 1.");
            }

            if (!(PushSpeed > 0f && float.IsFinite(PushSpeed)))
            {
                throw new ArgumentException($"SimConfigAuthoring needs a finite PushSpeed ({PushSpeed}) > 0: a knockback would never end.");
            }

            var rules = new MovementRules
            {
                BaseMoveSpeed = BaseMoveSpeed,
                RepathIntervalTicks = RepathIntervalTicks,
                WaypointReachDistance = WaypointReachDistance,
                RetargetDistance = RetargetDistance,
                YieldDistance = YieldDistance,
                SensorMargin = SensorMargin,
                FormationGap = FormationGap,
                MaxSearchNodes = MaxSearchNodes,
                StuckDistance = StuckDistance,
                PushSpeed = PushSpeed,
                ChargeStopDistance = ChargeStopDistance,
            };

            // The slowest unit's walk comes from the rules' own speed formula, so the check cannot drift from it.
            float slowestWalk = rules.CalculateMoveSpeed(MinSpeedPercent) * RepathIntervalTicks / TicksPerSecond;
            if (!(StuckDistance > 0f && StuckDistance < slowestWalk))
            {
                throw new ArgumentException($"SimConfigAuthoring needs 0 < StuckDistance ({StuckDistance}) < BaseMoveSpeed ({BaseMoveSpeed}) * MinSpeedPercent ({MinSpeedPercent}) / 100 * RepathIntervalTicks ({RepathIntervalTicks}) / TicksPerSecond ({TicksPerSecond}) = {slowestWalk}, so a slowed unit is not taken for a stuck one.");
            }

            float ordinaryStep = rules.CalculateMoveSpeed(100) / TicksPerSecond;
            if (!(ChargeStopDistance > ordinaryStep && float.IsFinite(ChargeStopDistance)))
            {
                throw new ArgumentException($"SimConfigAuthoring needs a finite ChargeStopDistance ({ChargeStopDistance}) > BaseMoveSpeed ({BaseMoveSpeed}) / TicksPerSecond ({TicksPerSecond}) = {ordinaryStep}: a charge would never arrive at a target that walks away.");
            }

            return rules;
        }

        /// <summary>
        /// Throws ArgumentException unless 0 &lt; MinSearchRadius ≤ DefaultSearchRadius ≤ MaxSearchRadius and
        /// RegroupStopDistance ≤ RegroupDistance, FollowStopDistance ≤ FollowDistance, a finite AutoAttackRadius ≥ MinSearchRadius,
        /// UnreachableRetryTicks ≥ 1, 1 ≤ HeldUpRetryTicks ≤ UnreachableRetryTicks, RetaliationTicks ≥ 1, 0 ≤ LedOutHealPercent ≤ 100, DetourPercent ≥ 1,
        /// ChaseRoomPercent ≥ 0, 1 ≤ BlockedStepPercent ≤ 100, MinStandRange &gt; 0, StandSearchCells ≥ 1 and StandCellsPerTick ≥ 1.
        /// </summary>
        public DecisionRules CreateDecisionRules()
        {
            if (!(MinSearchRadius > 0f && MinSearchRadius <= DefaultSearchRadius && DefaultSearchRadius <= MaxSearchRadius))
            {
                throw new ArgumentException($"SimConfigAuthoring needs 0 < MinSearchRadius ({MinSearchRadius}) <= DefaultSearchRadius ({DefaultSearchRadius}) <= MaxSearchRadius ({MaxSearchRadius}).");
            }

            if (!(AutoAttackRadius >= MinSearchRadius && float.IsFinite(AutoAttackRadius)))
            {
                throw new ArgumentException($"SimConfigAuthoring needs a finite AutoAttackRadius ({AutoAttackRadius}) >= MinSearchRadius ({MinSearchRadius}).");
            }

            if (!(RegroupStopDistance <= RegroupDistance))
            {
                throw new ArgumentException($"SimConfigAuthoring needs RegroupStopDistance ({RegroupStopDistance}) <= RegroupDistance ({RegroupDistance}).");
            }

            if (!(FollowStopDistance <= FollowDistance))
            {
                throw new ArgumentException($"SimConfigAuthoring needs FollowStopDistance ({FollowStopDistance}) <= FollowDistance ({FollowDistance}).");
            }

            if (UnreachableRetryTicks < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs UnreachableRetryTicks ({UnreachableRetryTicks}) >= 1.");
            }

            if (HeldUpRetryTicks < 1 || HeldUpRetryTicks > UnreachableRetryTicks)
            {
                throw new ArgumentException($"SimConfigAuthoring needs 1 <= HeldUpRetryTicks ({HeldUpRetryTicks}) <= UnreachableRetryTicks ({UnreachableRetryTicks}).");
            }

            if (RetaliationTicks < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs RetaliationTicks ({RetaliationTicks}) >= 1.");
            }

            if (LedOutHealPercent < 0 || LedOutHealPercent > 100)
            {
                throw new ArgumentException($"SimConfigAuthoring needs 0 <= LedOutHealPercent ({LedOutHealPercent}) <= 100.");
            }

            if (DetourPercent < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs DetourPercent ({DetourPercent}) >= 1.");
            }

            if (ChaseRoomPercent < 0)
            {
                throw new ArgumentException($"SimConfigAuthoring needs ChaseRoomPercent ({ChaseRoomPercent}) >= 0.");
            }

            if (BlockedStepPercent < 1 || BlockedStepPercent > 100)
            {
                throw new ArgumentException($"SimConfigAuthoring needs 1 <= BlockedStepPercent ({BlockedStepPercent}) <= 100.");
            }

            if (!(MinStandRange > 0f))
            {
                throw new ArgumentException($"SimConfigAuthoring needs MinStandRange ({MinStandRange}) > 0.");
            }

            if (StandSearchCells < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs StandSearchCells ({StandSearchCells}) >= 1.");
            }

            if (StandCellsPerTick < 1)
            {
                throw new ArgumentException($"SimConfigAuthoring needs StandCellsPerTick ({StandCellsPerTick}) >= 1.");
            }

            return new DecisionRules
            {
                ReturnHomeDistance = ReturnHomeDistance,
                RetaliationTicks = RetaliationTicks,
                LedOutHealPercent = LedOutHealPercent,
                DetourPercent = DetourPercent,
                ChaseRoomPercent = ChaseRoomPercent,
                BlockedStepPercent = BlockedStepPercent,
                MinStandRange = MinStandRange,
                StandSearchCells = StandSearchCells,
                StandCellsPerTick = StandCellsPerTick,
                DefaultSearchRadius = DefaultSearchRadius,
                MinSearchRadius = MinSearchRadius,
                MaxSearchRadius = MaxSearchRadius,
                AutoAttackRadius = AutoAttackRadius,
                RegroupDistance = RegroupDistance,
                RegroupStopDistance = RegroupStopDistance,
                FollowDistance = FollowDistance,
                FollowStopDistance = FollowStopDistance,
                UnreachableRetryTicks = UnreachableRetryTicks,
                HeldUpRetryTicks = HeldUpRetryTicks,
            };
        }

        public EconomyRules CreateEconomyRules()
        {
            return new EconomyRules
            {
                StartingGold = StartingGold,
                HireCost = HireCost,
                FreeHires = FreeHires,
                SellPricePercent = SellPricePercent,
                CrystalItemId = Crystal != null ? new ContentId(Crystal.name) : default,
                CrystalValue = CrystalValue,
                BuybackCapacity = BuybackCapacity,
            };
        }

        public EnhancementRules CreateEnhancementRules()
        {
            var rules = new EnhancementRules();
            foreach (int chance in EnhanceSuccessChancePermille)
            {
                if (rules.SuccessChancePermille.Length == rules.SuccessChancePermille.Capacity)
                {
                    break;
                }

                rules.SuccessChancePermille.Add(math.clamp(chance, 0, 1000));
            }

            return rules;
        }

        /// <summary>The simulation's seed as the config and SimRandom take it: 0 is not a valid seed and is read as 1.</summary>
        private uint Seed => math.max(1u, RandomSeed);

        /// <summary>Unity Physics on the ground plane: no gravity.</summary>
        public PhysicsStep CreatePhysicsStep()
        {
            var step = PhysicsStep.Default;
            step.Gravity = float3.zero;
            step.SimulationType = SimulationType.UnityPhysics;
            return step;
        }

        private sealed class Baker : Baker<SimConfigAuthoring>
        {
            public override void Bake(SimConfigAuthoring authoring)
            {
                var entity = GetEntity(TransformUsageFlags.None);
                AddComponent(entity, authoring.CreateSimConfig());
                AddComponent(entity, authoring.CreateStartLocation());
                AddComponent(entity, authoring.CreateStatRules());
                AddComponent(entity, authoring.CreateCombatRules());
                AddComponent(entity, authoring.CreateRegenRules());
                AddComponent(entity, authoring.CreateEffectRules());
                AddComponent(entity, authoring.CreateLevelingRules());
                AddComponent(entity, authoring.CreateMovementRules());
                AddComponent(entity, authoring.CreateDecisionRules());
                // The start location's and the crystal's ids come from their assets' names.
                DependsOn(authoring.StartLocation);
                DependsOn(authoring.Crystal);
                if (authoring.Crystal == null && authoring.CrystalValue > 0)
                {
                    Debug.LogError("SimConfigAuthoring: assign the Crystal item; without it dismantled and broken items yield nothing.", authoring);
                }

                AddComponent(entity, authoring.CreateEconomyRules());
                AddComponent(entity, authoring.CreateEnhancementRules());
                AddComponent(entity, authoring.CreatePhysicsStep());
            }
        }
    }
}
