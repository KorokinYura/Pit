using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Runtime content, read by systems through the ContentDatabase singleton.
    /// Every array is sorted by <c>Id.Value</c>; the Find methods binary-search it and return an index or -1.
    /// Callers take entries by reference: <c>ref var skill = ref blob.Skills[index];</c>
    /// </summary>
    public struct ContentBlob
    {
        public BlobArray<ClassBlob> Classes;
        public BlobArray<SkillBlob> Skills;
        public BlobArray<EffectBlob> Effects;
        public BlobArray<EnemyBlob> Enemies;
        public BlobArray<ItemBlob> Items;
        /// <summary>The former keys of the items; only the load of a save reads them (<see cref="CurrentItem"/>).</summary>
        public BlobArray<FormerItemBlob> FormerItems;
        public BlobArray<LootTableBlob> LootTables;
        public BlobArray<LocationBlob> Locations;
        public BlobArray<ShopBlob> Shops;
        public BlobArray<RecipeBlob> Recipes;
        public BlobArray<QuestBlob> Quests;
        public BlobArray<SetBlob> Sets;
        /// <summary>Indices into <see cref="Locations"/> in definition order; registry indices follow it.</summary>
        public BlobArray<int> LocationOrder;
        /// <summary>The characters' look options; empty lists for content without them.</summary>
        public AppearanceOptions Appearance;

        public int FindClass(ContentId id) => Find(ref Classes, id);

        public int FindSkill(ContentId id) => Find(ref Skills, id);

        public int FindEffect(ContentId id) => Find(ref Effects, id);

        public int FindEnemy(ContentId id) => Find(ref Enemies, id);

        public int FindItem(ContentId id) => Find(ref Items, id);

        public int FindLootTable(ContentId id) => Find(ref LootTables, id);

        public int FindLocation(ContentId id) => Find(ref Locations, id);

        public int FindShop(ContentId id) => Find(ref Shops, id);

        public int FindRecipe(ContentId id) => Find(ref Recipes, id);

        public int FindQuest(ContentId id) => Find(ref Quests, id);

        /// <summary>The index of the training's first quest, the one that requires no other; -1 for content without a training.</summary>
        public int FindTrainingRoot()
        {
            for (int i = 0; i < Quests.Length; i++)
            {
                if (Quests[i].IsTraining && Quests[i].RequiredQuestId.IsNone)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Whether any quest names this NPC as its giver.</summary>
        public bool GivesQuest(ContentId npcId)
        {
            bool isGiver = false;
            for (int i = 0; i < Quests.Length && !isGiver; i++)
            {
                isGiver = !Quests[i].GiverId.IsNone && Quests[i].GiverId == npcId;
            }

            return isGiver;
        }

        public int FindSet(ContentId id) => Find(ref Sets, id);

        /// <summary>The item a saved id means now: the one that names it among its former keys, or the id itself.</summary>
        public ContentId CurrentItem(ContentId saved)
        {
            int former = Find(ref FormerItems, saved);
            return former >= 0 ? FormerItems[former].ItemId : saved;
        }

        /// <summary>The skill that using a skill or an item uses: its own, or the item's use skill; none for an item not in the content.</summary>
        public ContentId UsedSkill(ContentId skillId, ContentId itemId)
        {
            if (itemId.IsNone)
            {
                return skillId;
            }

            int item = FindItem(itemId);
            return item >= 0 ? Items[item].UseSkillId : default;
        }

        private int Find<T>(ref BlobArray<T> entries, ContentId id) where T : unmanaged, IContentEntry
        {
            int low = 0;
            int high = entries.Length - 1;
            while (low <= high)
            {
                int middle = low + ((high - low) >> 1);
                int value = entries[middle].Id.Value;
                if (value == id.Value)
                {
                    return middle;
                }

                if (value < id.Value)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return -1;
        }
    }

    /// <summary>A blob entry addressed by a <see cref="ContentId"/>.</summary>
    public interface IContentEntry
    {
        ContentId Id { get; }
    }

    public struct ClassBlob : IContentEntry
    {
        public ContentId Id;
        /// <summary>The definition key, for display and debugging; no rule reads it and saves keep <see cref="Id"/>.</summary>
        public FixedString64Bytes Key;
        public bool IsStarter;
        public StatBlock BaseStats;
        /// <summary>Of MaxHp and MaxMana only; both attacks, both defenses and the block defense grow by StatRules.LevelBonusPercent.</summary>
        public StatBlock GrowthPerLevel;
        /// <summary>The six base stats; no level changes them.</summary>
        public BaseStatBlock CharacterStats;
        public float BodyRadius;
        public ContentId BasicAttackSkillId;
        /// <summary>What a new character's AutoAttack starts with.</summary>
        public bool AutoAttacks;
        public BlobArray<ContentId> SkillIds;
        public BlobArray<LearnableSkillBlob> Learnable;
        /// <summary>What a new character of the class starts wearing, in definition order.</summary>
        public BlobArray<StartingGearBlob> StartingGear;

        ContentId IContentEntry.Id => Id;

        /// <summary>Whether a new character of the class knows the skill, its basic attack too: it is one of <see cref="SkillIds"/>.</summary>
        public bool HasStartingSkill(ContentId skillId)
        {
            for (int i = 0; i < SkillIds.Length; i++)
            {
                if (SkillIds[i] == skillId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The index of the skill in <see cref="Learnable"/>, or -1.</summary>
        public int FindLearnable(ContentId skillId)
        {
            for (int i = 0; i < Learnable.Length; i++)
            {
                if (Learnable[i].SkillId == skillId)
                {
                    return i;
                }
            }

            return -1;
        }
    }

    /// <summary>
    /// The options a character's look is made of, each list in content order (not sorted by id: each body's first
    /// hairstyle and the first skin tone are the defaults). Each hairstyle belongs to one body (decision 56): a body wears
    /// only its own list's. Empty lists only for content without appearance; the build rejects an empty hairstyle list of
    /// either body or empty skin tones otherwise. No key appears twice across the lists. A struct member can't return a
    /// ref to its own blob array (CS8170), so each body's list is chosen inline, and callers outside take
    /// <see cref="MaleHairstyles"/> or <see cref="FemaleHairstyles"/> by ref themselves.
    /// </summary>
    public struct AppearanceOptions
    {
        /// <summary>A key no option may take, kept for "no option" (no beard).</summary>
        public const string ReservedKey = "none";

        /// <summary>The male body's hairstyles; the first is its default.</summary>
        public BlobArray<AppearanceOptionBlob> MaleHairstyles;
        /// <summary>The female body's hairstyles; the first is its default.</summary>
        public BlobArray<AppearanceOptionBlob> FemaleHairstyles;
        /// <summary>Male bodies only; no beard is the default ContentId, never an entry.</summary>
        public BlobArray<AppearanceOptionBlob> Beards;
        public BlobArray<AppearanceOptionBlob> SkinTones;
        /// <summary>The chance, in 0…1000, that a rolled look has the female body.</summary>
        public int FemaleChancePermille;
        /// <summary>The chance, in 0…1000, that a rolled look with the male body has a beard (when there are beards).</summary>
        public int BeardChancePermille;

        /// <summary>The look of a character with no saved one: the male body, the men's first hairstyle, the first skin tone, no beard.</summary>
        public Appearance Default => new Appearance
        {
            Body = BodyType.Male,
            Hair = FirstHairstyle(BodyType.Male),
            Skin = SkinTones.Length > 0 ? SkinTones[0].Id : default,
        };

        /// <summary>Whether the hairstyle is one of this body's; false for any other body and for none.</summary>
        public bool HasHairstyle(BodyType body, ContentId id)
        {
            switch (body)
            {
                case BodyType.Male:
                    return Contains(ref MaleHairstyles, id);
                case BodyType.Female:
                    return Contains(ref FemaleHairstyles, id);
                default:
                    return false;
            }
        }

        /// <summary>The body's default hairstyle: the first of its list; none for an unknown body or an empty list.</summary>
        public ContentId FirstHairstyle(BodyType body)
        {
            switch (body)
            {
                case BodyType.Male:
                    return MaleHairstyles.Length > 0 ? MaleHairstyles[0].Id : default;
                case BodyType.Female:
                    return FemaleHairstyles.Length > 0 ? FemaleHairstyles[0].Id : default;
                default:
                    return default;
            }
        }

        /// <summary>Whether the hairstyle is in either body's list (the save loader tells "the other body's" from "unknown").</summary>
        public bool IsKnownHairstyle(ContentId id) => Contains(ref MaleHairstyles, id) || Contains(ref FemaleHairstyles, id);

        public bool HasBeard(ContentId id) => Contains(ref Beards, id);

        public bool HasSkinTone(ContentId id) => Contains(ref SkinTones, id);

        /// <summary>The one rule for a known body: male or female (a stored byte can hold any other value).</summary>
        public bool IsKnownBody(BodyType body) => body == BodyType.Male || body == BodyType.Female;

        /// <summary>
        /// A known body with a hairstyle of that body's list, a listed skin tone, and a listed beard or none (always none on a
        /// female body).
        /// </summary>
        public bool IsValid(in Appearance look)
        {
            bool isBeardValid = look.Beard.IsNone || (look.Body == BodyType.Male && HasBeard(look.Beard));
            return IsKnownBody(look.Body) && isBeardValid && HasHairstyle(look.Body, look.Hair) && HasSkinTone(look.Skin);
        }

        /// <summary>
        /// A new character's look: <see cref="Roll(uint)"/> with the seed hashed from its PersistentId (both halves) and the
        /// simulation's seed (SimConfig.RandomSeed), so the same seed and the same hires give the same looks.
        /// </summary>
        public Appearance RollFor(ulong persistentId, uint simulationSeed)
        {
            return Roll(math.hash(new uint3((uint)persistentId, (uint)(persistentId >> 32), simulationSeed)));
        }

        /// <summary>
        /// A random look from its own seed, never from SimRandom: a local Random picks the body (female with
        /// <see cref="FemaleChancePermille"/>), then a hairstyle of that body's list and the skin tone, each option equally
        /// likely, then for a male body a beard with <see cref="BeardChancePermille"/> (equally likely among the beards), else
        /// none. An empty list draws nothing and leaves that part none.
        /// </summary>
        public Appearance Roll(uint seed)
        {
            var random = RandomOf(seed);
            var body = IsDrawn(FemaleChancePermille, ref random) ? BodyType.Female : BodyType.Male;
            return RollParts(body, ref random);
        }

        /// <summary>
        /// A random look with this body from its own seed (a hired character's new look: the body never changes): the
        /// hairstyle, the skin tone and, for a male body, the beard, as <see cref="Roll(uint)"/> draws them.
        /// </summary>
        public Appearance Roll(uint seed, BodyType body)
        {
            var random = RandomOf(seed);
            return RollParts(body, ref random);
        }

        /// <summary>A roll's own Random: CreateFromIndex hashes the index and takes any value but uint.MaxValue.</summary>
        private Random RandomOf(uint seed)
        {
            return Random.CreateFromIndex(math.min(seed, uint.MaxValue - 1));
        }

        /// <summary>The body's hairstyle, the skin tone and the beard for a body, in this order from one Random.</summary>
        private Appearance RollParts(BodyType body, ref Random random)
        {
            var look = new Appearance { Body = body };
            if (body == BodyType.Male)
            {
                look.Hair = Pick(ref MaleHairstyles, ref random);
            }
            else if (body == BodyType.Female)
            {
                look.Hair = Pick(ref FemaleHairstyles, ref random);
            }

            look.Skin = Pick(ref SkinTones, ref random);
            if (look.Body == BodyType.Male && Beards.Length > 0 && IsDrawn(BeardChancePermille, ref random))
            {
                look.Beard = Pick(ref Beards, ref random);
            }

            return look;
        }

        /// <summary>A chance in permille: 0 never, 1000 always.</summary>
        private bool IsDrawn(int permille, ref Random random)
        {
            return random.NextInt(1000) < permille;
        }

        private ContentId Pick(ref BlobArray<AppearanceOptionBlob> options, ref Random random)
        {
            return options.Length > 0 ? options[random.NextInt(options.Length)].Id : default;
        }

        private bool Contains(ref BlobArray<AppearanceOptionBlob> options, ContentId id)
        {
            if (id.IsNone)
            {
                return false;
            }

            for (int i = 0; i < options.Length; i++)
            {
                if (options[i].Id == id)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>One appearance option: its id, and its key for display and debugging (no rule reads it).</summary>
    public struct AppearanceOptionBlob
    {
        public ContentId Id;
        public FixedString64Bytes Key;
    }

    /// <summary>A main-slot item a new character starts wearing, and the equipment layout slot it goes into.</summary>
    public struct StartingGearBlob
    {
        public ContentId ItemId;
        /// <summary>An EquipmentLayout index: the first slot that fits the item.</summary>
        public int Slot;
    }

    public struct LearnableSkillBlob
    {
        public ContentId SkillId;
        /// <summary>What learning it takes, as a raise's level takes its own.</summary>
        public SkillNeedsBlob Needs;
    }

    public struct SkillBlob : IContentEntry
    {
        public ContentId Id;
        public SkillTarget Target;
        /// <summary>The nearest edge distance to the target a use may start from, on every level; 0: none (SkillReach.IsTooClose).</summary>
        public float MinRange;
        public SkillKind Kind;
        /// <summary>Ticks from a swing's start to its impact at a speed of 100; see SkillDefinition.ImpactTicks.</summary>
        public int ImpactTicks;
        /// <summary>How many hits one use lands, at least 1; see SkillDefinition.HitCount.</summary>
        public int HitCount;
        /// <summary>Ticks between two hits at a speed of 100; see SkillDefinition.HitIntervalTicks.</summary>
        public int HitIntervalTicks;
        /// <summary>Tiles a second its projectile flies at; 0: none, the hit lands at the impact.</summary>
        public float ProjectileSpeed;
        /// <summary>
        /// A use starts only when nothing tall stands between the user and its target or place (ShotLine.IsClear): every shot, and
        /// a skill that asks for it (SkillDefinition.NeedsClearLine). A charge needs a way for its body instead (<see cref="IsCharge"/>).
        /// </summary>
        public bool NeedsLine;
        /// <summary>On an Enemy skill: tiles from the point of the hit to a body's edge within which every enemy is hit; 0: no area.</summary>
        public float AreaRadius;
        /// <summary>On an EnemiesInCone skill: the whole opening of its cone, in degrees; else 0.</summary>
        public int ConeAngle;
        /// <summary>The most enemies one area hits, the nearest first; 0: no cap.</summary>
        public int MaxTargets;
        public ContentId EffectId;
        public int EffectChancePermille;
        /// <summary>
        /// A class, an enemy or an item names it as its basic attack, so it is nobody's ordinary skill: the basic crit pair,
        /// a cooldown and a swing by attack speed, and one cooldown shared by all of a unit's basic attacks (SkillUsability).
        /// </summary>
        public bool IsBasicAttack;
        public bool IsPassive;
        /// <summary>Switched on and off, never used or looped; see SkillDefinition.IsToggle.</summary>
        public bool IsToggle;
        /// <summary>A toggle's group (the id of its name), of which a character has one switched on; none for no group.</summary>
        public ContentId ToggleGroupId;
        public int InventorySlotBonus;
        /// <summary>A passive: the one-handed weapons its owner may hold in the off hand, alone or beside another of them; None for none (HandRights).</summary>
        public WeaponType PairedWeapons;
        /// <summary>A passive: the two-handed weapons its owner may hold with a shield; None for none (HandRights).</summary>
        public WeaponType ShieldBeside;
        /// <summary>A passive: it needs one of its <see cref="Weapons"/> in each hand, not in either (SkillRequirements).</summary>
        public bool NeedsPair;
        /// <summary>A passive: the chance to parry a blow, in permille (Parry); 0 for none.</summary>
        public int ParryChancePermille;
        /// <summary>A passive: the chance to strike back after a parry, in permille (Counter); 0 for none.</summary>
        public int CounterChancePermille;
        /// <summary>A passive: the skill it upgrades while it is known and its requirements are met (SkillUpgrades); none for no upgrade.</summary>
        public ContentId UpgradedSkillId;
        /// <summary>An upgrade: hits added to each use of the upgraded skill.</summary>
        public int ExtraHits;
        /// <summary>An upgrade: tiles added to the upgraded skill's <see cref="AreaRadius"/>.</summary>
        public float ExtraAreaRadius;
        /// <summary>An upgrade: the effect each hit of the upgraded skill applies too, by the upgrade's own chance; none for no effect.</summary>
        public ContentId ExtraEffectId;
        /// <summary>An Ally skill's: never used on one who knows it, its user too; see SkillDefinition.SkipsItsKnowers.</summary>
        public bool SkipsItsKnowers;
        /// <summary>How many must be below their heal thresholds for autobattle to use it, at least 1; see SkillDefinition.LeastInNeed.</summary>
        public int LeastInNeed;
        /// <summary>For whoever comes near: autobattle never walks up for it and wakes nobody calm with it alone (LoopedSkills).</summary>
        public bool StrikesWhoComesNear;
        /// <summary>Tiles each hit knocks its target back, before the target's resistance, on every level; 0: none (PushRequest).</summary>
        public float PushDistance;
        /// <summary>Tiles a second its user runs at the target before the blow; 0: the blow starts at once (<see cref="IsCharge"/>).</summary>
        public float ChargeSpeed;
        /// <summary>An enemy's: used on the farthest character it covers, not on the enemy's target (EnemyDecisionSystem).</summary>
        public bool PicksFarthest;
        /// <summary>An enemy's: whom each use calls (<see cref="Summons"/>); none for no one.</summary>
        public ContentId SummonedEnemyId;
        public int SummonCount;
        /// <summary>Where the called ones appear, in tiles from the caller's center to a cell's (SummonSystem).</summary>
        public float SummonMinDistance;
        public float SummonMaxDistance;
        /// <summary>Falling percents of its user's maximum health; the enemy uses the skill once for each it falls to (SummonState).</summary>
        public BlobArray<int> HealthTriggers;
        /// <summary>Any of these held in either hand; None: no weapon needed (SkillRequirements).</summary>
        public WeaponType Weapons;
        /// <summary>A passive's: the body armor is one of these; None: any (SkillRequirements).</summary>
        public ArmorType Armors;
        /// <summary>
        /// Every level-dependent value, level 1 included (index 0 = level 1); at least one. Every level has level 1's shape:
        /// it damages, heals or applies the effect on every level or on none, and a passive's modifiers name the same stats.
        /// </summary>
        public BlobArray<SkillLevelBlob> Levels;

        /// <summary>The highest level: the length of its level list.</summary>
        public int MaxLevel => Levels.Length;

        /// <summary>Its hit flies to the target as a projectile (Pit.Sim.Combat.Projectile) instead of landing at the impact.</summary>
        public bool IsShot => ProjectileSpeed > 0f;

        /// <summary>A basic attack that strikes instead of flying: with a weapon in each hand it is two blows, and slower.</summary>
        public bool IsBasicBlow => IsBasicAttack && !IsShot;

        /// <summary>Its use runs the user at the target (Pit.Sim.Combat.Charge), and the blow starts on arrival.</summary>
        public bool IsCharge => ChargeSpeed > 0f;

        /// <summary>Its use calls enemies (SummonRequest) and does nothing else.</summary>
        public bool Summons => SummonCount > 0;

        /// <summary><see cref="AreaRadius"/> with what a use's upgrades add (SkillBonus.AreaRadius, Swing.ExtraAreaRadius).</summary>
        public float AreaRadiusWith(float extraAreaRadius)
        {
            return AreaRadius + extraAreaRadius;
        }

        /// <summary>
        /// Tiles around its target within which a hit that lands at the impact hits every enemy, with what the use's upgrades add
        /// (Swing.ExtraAreaRadius); 0 for no area, and for a shot, whose area is asked for when it arrives (ProjectileFlightSystem).
        /// </summary>
        public float RadiusAtImpact(float extraAreaRadius)
        {
            return IsShot ? 0f : AreaRadiusWith(extraAreaRadius);
        }

        /// <summary>
        /// Used on one enemy it goes on without it (Swing.FollowsTarget): a skill's shot leaves and an area falls although the target
        /// died, left or walked out of range since the start. Not a basic attack, nor a blow at that enemy alone.
        /// </summary>
        public bool OutlivesTarget(float extraAreaRadius)
        {
            return Target == SkillTarget.Enemy && !IsBasicAttack && (IsShot || AreaRadiusWith(extraAreaRadius) > 0f);
        }

        /// <summary>An attack: its hit lands on enemies of the user, on one it names, on every one around it or in front of it.</summary>
        public bool IsUsedOnEnemies => Target == SkillTarget.Enemy || IsAreaFromUser;

        /// <summary>Its hit is an area that starts at the user, around it or a cone in front of it; it lands on whoever is there.</summary>
        public bool IsAreaFromUser => Target == SkillTarget.EnemiesAround || Target == SkillTarget.EnemiesInCone;

        /// <summary>Its hit pushes every enemy around the user, so autobattle uses it on whoever is there (LoopedSkills).</summary>
        public bool PushesAround => Target == SkillTarget.EnemiesAround && PushDistance > 0f;

        /// <summary>
        /// Used by hand it goes to a place the player points at (SkillAim): a cone, or an area of its own around a point. An area
        /// an upgrade adds doesn't count: such a skill is still used on one enemy.
        /// </summary>
        public bool IsAimed => Target == SkillTarget.EnemiesInCone || (Target == SkillTarget.Enemy && AreaRadius > 0f);

        /// <summary>
        /// Used by hand it takes the enemy the player points at (SkillAim): it is used on one enemy and isn't aimed. One that
        /// strikes all around goes at once.
        /// </summary>
        public bool TakesNamedEnemy => Target == SkillTarget.Enemy && !IsAimed;

        /// <summary>Used by hand it takes the living member of the user's group the player points at, the user too: it is used on one ally.</summary>
        public bool TakesNamedAlly => Target == SkillTarget.Ally;

        /// <summary>
        /// Used by hand on one living unit, which the player names (SkillAim); without one it is refused. A dead member to raise
        /// (SkillTarget.FallenAlly) is no unit.
        /// </summary>
        public bool TakesNamedUnit => TakesNamedEnemy || TakesNamedAlly;

        /// <summary>Restores HP on every level: see <see cref="SkillLevelBlob.Heals"/>.</summary>
        public bool Heals => Levels[0].Heals;

        /// <summary>Deals damage on every level: a physical percent, a magic percent, or both.</summary>
        public bool Damages => Levels[0].Damages;

        /// <summary>Restores mana on every level: see <see cref="SkillLevelBlob.RestoresMana"/>.</summary>
        public bool RestoresMana => Levels[0].RestoresMana;

        /// <summary>Raises a fallen member on every level (SkillTarget.FallenAlly).</summary>
        public bool Revives => Levels[0].Revives;

        /// <summary>
        /// Gives stat modifiers (a passive's, on every level, naming the same stats) or a chance to parry while known: learning or
        /// raising it rebuilds the character's permanent stats (LearnSkillSystem, RaiseSkillLevelSystem).
        /// </summary>
        public bool ChangesStats => Levels[0].PassiveModifiers.Length > 0 || ParryChancePermille > 0;

        ContentId IContentEntry.Id => Id;

        /// <summary>
        /// The values of a level, clamped to 1…<see cref="MaxLevel"/>, by reference (never copy a blob struct). A struct
        /// member can't return a ref to its own blob array (CS8170), so it takes the element's address as BlobArray's own
        /// indexer does.
        /// </summary>
        public unsafe ref SkillLevelBlob AtLevel(int level)
        {
            AssertHasLevels();
            int index = ClampLevel(level) - 1;
            return ref UnsafeUtility.ArrayElementAsRef<SkillLevelBlob>(Levels.GetUnsafePtr(), index);
        }

        /// <summary>The level cut into 1…<see cref="MaxLevel"/>, the one place of that range.</summary>
        public int ClampLevel(int level)
        {
            return math.clamp(level, 1, Levels.Length);
        }

        /// <summary>The bake gives every skill a level; with the checks BlobArray's indexer runs under, an empty list throws.</summary>
        [System.Diagnostics.Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), System.Diagnostics.Conditional("UNITY_DOTS_DEBUG")]
        private void AssertHasLevels()
        {
            if (Levels.Length == 0)
            {
                throw new System.IndexOutOfRangeException("A skill without levels: the content bake gives every skill level 1.");
            }
        }
    }

    /// <summary>A skill's values on one level.</summary>
    public struct SkillLevelBlob
    {
        /// <summary>Edge distance in tiles, before a shot's ShotRange (CombatRules.ReachOf).</summary>
        public float Range;
        public int CooldownTicks;
        /// <summary>Mana a use costs, taken at its swing's start (SkillExecutionSystem); 0: free.</summary>
        public int ManaCost;
        /// <summary>A toggle's: hundredths of a point of mana taken every second while it is awake (ToggleUpkeepSystem); 0: free.</summary>
        public int ManaDrain;
        /// <summary>The physical percent: of the user's Attack, divided by the target's Defense (CombatRules.CalculateDamage).</summary>
        public int DamagePercent;
        /// <summary>The magic percent: of the user's MagicAttack, divided by the target's MagicDefense.</summary>
        public int MagicDamagePercent;
        public int HealPercent;
        /// <summary>In hundredths of a point (StatRules.Point); the asset has whole ones.</summary>
        public int HealAmount;
        /// <summary>Percent of the user's MagicAttack added to the heal (CombatRules.CalculateHeal).</summary>
        public int HealMagicPercent;
        /// <summary>Percent of each target's max mana restored at the impact (CombatRules.CalculateManaRestore).</summary>
        public int ManaPercent;
        /// <summary>Whole points of mana each target gets back with it (the same).</summary>
        public int ManaAmount;
        /// <summary>Percent of its max health and mana a fallen member gets up with (ReviveSystem); 0 for a skill that raises nobody.</summary>
        public int RevivePercent;
        /// <summary>The strength of the skill's effect: a percent of its effect's modifiers and damage or healing over time; 100 on level 1.</summary>
        public int EffectPowerPercent;
        /// <summary>A passive's; tagged with SourceSkillId = the skill's id.</summary>
        public BlobArray<StatModifier> PassiveModifiers;
        /// <summary>What raising the skill to this level needs; empty on level 1 (learning's needs are on the class).</summary>
        public SkillNeedsBlob Needs;

        /// <summary>Restores HP: a percent of the target's max HP, a flat amount, a percent of the user's magic attack, or several of them.</summary>
        public bool Heals => HealPercent > 0 || HealAmount > 0 || HealMagicPercent > 0;

        /// <summary>Deals damage: a physical percent, a magic percent, or both.</summary>
        public bool Damages => DamagePercent > 0 || MagicDamagePercent > 0;

        /// <summary>Restores mana: a percent of the target's max mana, a flat amount, or both.</summary>
        public bool RestoresMana => ManaPercent > 0 || ManaAmount > 0;

        /// <summary>Raises a fallen member with a percent of its max health and mana.</summary>
        public bool Revives => RevivePercent > 0;

        /// <summary>Whether this much mana (whole points) pays a use: the one comparison of the cost, for the simulation and the interface.</summary>
        public bool IsAffordable(int mana)
        {
            return mana >= ManaCost;
        }
    }

    /// <summary>What learning a skill or raising it to a level needs.</summary>
    public struct SkillNeedsBlob
    {
        /// <summary>The character's level.</summary>
        public int Level;
        public int GoldCost;
        /// <summary>None when no book is needed.</summary>
        public ContentId BookItemId;
    }

    public struct EffectBlob : IContentEntry
    {
        public ContentId Id;
        public bool IsDebuff;
        /// <summary>As in the asset, for showing it; 0: endless. What a new application gets is <see cref="FullTicks"/>.</summary>
        public int DurationTicks;
        public BlobArray<StatModifier> Modifiers;
        /// <summary>
        /// Damage over time, or healing (<see cref="HitsHeal"/>): percent of its source's physical attack each hit counts at the
        /// asset's own strength; 0: none of it. What a hit takes or gives on a unit is ActiveEffect.HitDamage.
        /// </summary>
        public int HitAttackPercent;
        /// <summary>The same of its source's magic attack.</summary>
        public int HitMagicAttackPercent;
        /// <summary>Ticks between two hits (EffectRules.IsHitTick); read only with <see cref="HasHits"/>.</summary>
        public int HitIntervalTicks;
        /// <summary>Its hits give health instead of taking it; only a buff's with hits, without modifiers or a group.</summary>
        public bool HitsHeal;
        /// <summary>The exclusive group (the id of its name); none for an effect exclusive only with itself.</summary>
        public ContentId GroupId;
        /// <summary>Who has it attacks only its source while it holds (TauntRule).</summary>
        public bool IsTaunt;
        /// <summary>Who has it can do nothing (Stunned).</summary>
        public bool IsStun;
        /// <summary>
        /// The skill whose shots leave its holder by themselves (EffectLaunchSystem): its HitCount of them, its HitIntervalTicks
        /// apart, each back its CooldownTicks after it left. None: the effect launches nothing.
        /// </summary>
        public ContentId LaunchedSkillId;

        /// <summary>Whether it damages or heals over time.</summary>
        public bool HasHits => HitAttackPercent > 0 || HitMagicAttackPercent > 0;

        /// <summary>The time a new application has (ActiveEffect.RemainingTicks): its duration, or ActiveEffect.Endless.</summary>
        public int FullTicks => DurationTicks == 0 ? ActiveEffect.Endless : DurationTicks;

        ContentId IContentEntry.Id => Id;
    }

    public struct EnemyBlob : IContentEntry
    {
        public ContentId Id;
        public FixedString64Bytes Key;
        public StatBlock Stats;
        public float BodyRadius;
        public ContentId BasicAttackSkillId;
        public BlobArray<ContentId> SkillIds;
        /// <summary>One of its skills is a charge (SkillBlob.IsCharge): it gets the state of one (Charge).</summary>
        public bool CanCharge;
        /// <summary>The one of its skills that calls others (SkillBlob.Summons): it gets the count of its uses (SummonState). None: it calls nobody.</summary>
        public ContentId SummonSkillId;
        public int XpReward;
        public int GoldMin;
        public int GoldMax;
        public ContentId LootTableId;
        public float AggroRange;
        /// <summary>How far from its home a target's center may be for the enemy to go for it (EnemyDecisionSystem); at least AggroRange.</summary>
        public float LeashRange;
        public Temperament Temperament;
        /// <summary>Those of one clan help each other (CallForHelpSystem); none: it neither calls nor helps.</summary>
        public ContentId ClanId;
        /// <summary>How near an attacked one of its clan has to be for it to come (edge distance); above 0 only with a clan.</summary>
        public float AssistRange;
        /// <summary>No stun lands on it (ApplyEffectSystem) and nothing pushes it (ApplyPushSystem); other debuffs land.</summary>
        public bool IsControlImmune;
        /// <summary>It gets the Dummy tag; the bake makes it IsControlImmune too.</summary>
        public bool IsDummy;

        /// <summary>It calls others when its health falls far enough.</summary>
        public bool CanSummon => !SummonSkillId.IsNone;

        ContentId IContentEntry.Id => Id;
    }

    public struct ItemBlob : IContentEntry
    {
        public ContentId Id;
        public FixedString64Bytes Key;
        public ItemKind Kind;
        public int MaxStack;
        public EquipmentType Equipment;
        /// <summary>One type on a weapon or a shield (it decides <see cref="Equipment"/>), None on anything else.</summary>
        public WeaponType Weapon;
        /// <summary>
        /// The basic attack of whoever holds it in the main hand, in place of its class's (WeaponAttack): a bow's shot, a
        /// spear's blow; none on anything else.
        /// </summary>
        public ContentId BasicAttackSkillId;
        /// <summary>Percent, 100 = as the holder's own; above 0 on every weapon (its base of both attacks is in <see cref="Modifiers"/>), 0 on a shield and anything else.</summary>
        public int AttackSpeed;
        /// <summary>One type on a helmet or an armor, one or None (for any armor) on gloves and boots; None on anything else.</summary>
        public ArmorType Armor;
        public int Rank;
        /// <summary>Tagged with <see cref="StatModifier.SourceItemId"/> = <see cref="Id"/>.</summary>
        public BlobArray<StatModifier> Modifiers;
        public int MaxEnhancementLevel;
        /// <summary>Per enhancement level; tagged like <see cref="Modifiers"/>.</summary>
        public BlobArray<StatModifier> EnhancementModifiers;
        public ScrollCategory ScrollCategory;
        public ScrollType ScrollType;
        public int Price;
        public bool IsSellable;
        public ContentId UseSkillId;
        public ConsumableTrigger UseTrigger;
        /// <summary>The level a use of the item counts at (Swing.Level), so its effect's priority among exclusive buffs; 1 by default.</summary>
        public int EffectPriority;
        /// <summary>The recipe an item of kind Recipe teaches; none on anything else.</summary>
        public ContentId TaughtRecipeId;
        public ItemRarity Rarity;
        /// <summary>The armor sets the item is in, by their armors' types (robe, light, heavy); empty outside a set. Of those with a worn piece in common one gives its bonuses (SetPieces).</summary>
        public BlobArray<ContentId> SetIds;

        ContentId IContentEntry.Id => Id;
    }

    /// <summary>The key of an item that is gone, and the item that took it over.</summary>
    public struct FormerItemBlob : IContentEntry
    {
        public ContentId Id;
        public ContentId ItemId;

        ContentId IContentEntry.Id => Id;
    }

    /// <summary>
    /// An armor set (Plan 06 M2): its armor pieces in content order, one a slot at most, and its steps in ascending piece
    /// counts. Every step whose <see cref="SetStepBlob.Pieces"/> is at most the number of its worn pieces adds its
    /// modifiers, unless the set leaves its bonuses to another (SetPieces).
    /// </summary>
    public struct SetBlob : IContentEntry
    {
        public ContentId Id;
        /// <summary>The definition key, for display and debugging; no rule reads it.</summary>
        public FixedString64Bytes Key;
        public BlobArray<ContentId> ItemIds;
        /// <summary>Its body armor's type, different in every set that shares an item with it; None for a set without one.</summary>
        public ArmorType Armor;
        public BlobArray<SetStepBlob> Steps;

        ContentId IContentEntry.Id => Id;
    }

    public struct SetStepBlob
    {
        /// <summary>The worn pieces from which the step is reached: 1 to as many as the set has.</summary>
        public int Pieces;
        /// <summary>Tagged with <see cref="StatModifier.SourceSetId"/> = the set's id.</summary>
        public BlobArray<StatModifier> Modifiers;
    }

    public struct ShopBlob : IContentEntry
    {
        public ContentId Id;
        public BlobArray<ContentId> ItemIds;

        ContentId IContentEntry.Id => Id;

        public bool Sells(ContentId itemId)
        {
            for (int i = 0; i < ItemIds.Length; i++)
            {
                if (ItemIds[i] == itemId)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public struct RecipeBlob : IContentEntry
    {
        /// <summary>A recipe's ingredients at most (the forge window lays out this many boxes); the content build refuses more.</summary>
        public const int MaxIngredients = 6;

        public ContentId Id;
        public BlobArray<RecipeIngredientBlob> Ingredients;
        public ContentId ResultItemId;
        public int ResultCount;
        /// <summary>Every player knows it; whether a recipe is known is asked of KnownRecipeLookup, never of this alone.</summary>
        public bool IsKnownFromStart;
        /// <summary>A save from before recipes were learned knows it.</summary>
        public bool IsKnownToOldSaves;

        ContentId IContentEntry.Id => Id;
    }

    public struct RecipeIngredientBlob
    {
        public ContentId ItemId;
        public int Count;
    }

    public struct QuestBlob : IContentEntry
    {
        public ContentId Id;
        public BlobArray<QuestObjectiveBlob> Objectives;
        /// <summary>None when the quest needs no other quest first.</summary>
        public ContentId RequiredQuestId;
        /// <summary>The level the player's highest character must have before it can be taken (QuestTakeRule); 0 for none.</summary>
        public int RequiredLevel;
        /// <summary>The NPC it is taken from and claimed at (QuestGivers); none for a quest of the board.</summary>
        public ContentId GiverId;
        public bool IsRepeatable;
        public int RewardGold;
        public int RewardActiveCharacterSlots;
        public int RewardFreeHires;
        public BlobArray<QuestRewardBlob> RewardItems;
        /// <summary>A step of the training: it can't be abandoned, and windows and the quest plate follow it.</summary>
        public bool IsTraining;
        /// <summary>A step no NPC gives: taken by itself with the claim of the quest before it.</summary>
        public bool FollowsByItself => IsTraining && GiverId.IsNone;
        /// <summary>From before the demo: no longer given (QuestTakeRule), and kept for the saves that have it.</summary>
        public bool IsRetired;
        /// <summary>Opened at the claim, the hub among them if named.</summary>
        public BlobArray<ContentId> OpensLocations;

        ContentId IContentEntry.Id => Id;
    }

    public struct QuestObjectiveBlob
    {
        public QuestObjectiveKind Kind;
        public ContentId EnemyId;
        /// <summary>A Kill's: none for any location. A Visit's.</summary>
        public ContentId LocationId;
        /// <summary>TalkTo only.</summary>
        public ContentId NpcId;
        public ContentId ItemId;
        public int Count;
    }

    public struct QuestRewardBlob
    {
        public ContentId ItemId;
        public int Count;
    }

    public struct LootEntryBlob
    {
        public ContentId ItemId;
        public int ChancePermille;
        public int Min;
        public int Max;
    }

    /// <summary>One chance for the whole list, then one piece of one of its items, each as likely as the others.</summary>
    public struct LootRollBlob
    {
        public int ChancePerMillion;
        /// <summary>Never empty.</summary>
        public BlobArray<ContentId> ItemIds;
    }

    public struct LootTableBlob : IContentEntry
    {
        public ContentId Id;
        public BlobArray<LootEntryBlob> Entries;
        /// <summary>Rolled after the entries.</summary>
        public BlobArray<LootRollBlob> Rolls;

        ContentId IContentEntry.Id => Id;
    }

    /// <summary>A spawn zone: <see cref="Count"/> enemies of one type, each at the center of a random cell of the zone.</summary>
    public struct SpawnZoneBlob
    {
        /// <summary>Walkable cells, sorted by y, then x, without repeats: the list the spawn roll picks from.</summary>
        public BlobArray<int2> Cells;
        public ContentId EnemyId;
        public int Count;
        /// <summary>0 in a boss location: its enemies never come again within a run.</summary>
        public int RespawnTicks;
    }

    public struct LocationBlob : IContentEntry
    {
        public ContentId Id;
        public FixedString64Bytes Key;
        public int2 Size;
        /// <summary>Index = y * Size.x + x.</summary>
        public BlobArray<bool> Walkable;
        /// <summary>Cells blocked by something low, deep water or a fence (index as Walkable): not walkable, and a shot flies over them.</summary>
        public BlobArray<bool> IsLow;
        /// <summary>Connected region of each cell (index as Walkable); -1 for blocked cells. Equal labels = reachable.</summary>
        public BlobArray<int> Regions;
        /// <summary>In content order; the location's spawn slots follow it (LocationFactory).</summary>
        public BlobArray<SpawnZoneBlob> SpawnZones;
        public float2 EntryPosition;
        public bool IsHub;
        /// <summary>The boss key an entry takes; none for a location that isn't a boss's.</summary>
        public ContentId KeyItemId;
        /// <summary>In content order; each stands in the middle of its cell, which is not walkable and low.</summary>
        public BlobArray<NpcBlob> Npcs;
        /// <summary>In content order; none in the hub.</summary>
        public BlobArray<PassageBlob> Passages;

        /// <summary>A group gets in for a key and has it for itself until its run ends (BossRun).</summary>
        public readonly bool IsBossLocation => !KeyItemId.IsNone;

        ContentId IContentEntry.Id => Id;
    }

    public struct NpcBlob
    {
        public ContentId Id;
        public int2 Cell;
        /// <summary>Which way it looks, on the ground; not zero.</summary>
        public float2 Faces;
    }

    public struct PassageBlob
    {
        /// <summary>Local to the location, on walkable ground of the entry's region.</summary>
        public float2 Position;
        public PassageArea Area;
        /// <summary>Another location of the content, the hub too.</summary>
        public ContentId Target;
        public bool IsFoundByWalking;
    }
}
