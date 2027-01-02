using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Unity.Collections;
using UnityEngine;

namespace Pit.Presentation
{
    /// <summary>
    /// Finds the content asset behind a ContentId (its key is the asset's name), for looks, maps and the interface's
    /// names, descriptions, icons, colors (a skill's role, an item's rarity, a debuff's frame), a skill's category and an
    /// a set's name (for the item card; which items a set holds is the content blob's) only: rules read the content blob. Built once from the game's one catalog;
    /// each kind has its own lookup; the hub's villagers and shop are listed, and the quests and recipes in the catalog's order. The one appearance asset's hairstyles (both bodies'), beards and skin tones are found by the ContentId
    /// of their keys, with their display names, and its name lists are kept usable for the character editor.
    /// </summary>
    public sealed class ContentAssetIndex
    {
        private readonly Dictionary<ContentId, ClassAsset> _classes = new Dictionary<ContentId, ClassAsset>();
        private readonly Dictionary<ContentId, EnemyAsset> _enemies = new Dictionary<ContentId, EnemyAsset>();
        private readonly Dictionary<ContentId, ItemAsset> _items = new Dictionary<ContentId, ItemAsset>();
        private readonly Dictionary<ContentId, SkillAsset> _skills = new Dictionary<ContentId, SkillAsset>();
        private readonly Dictionary<ContentId, EffectAsset> _effects = new Dictionary<ContentId, EffectAsset>();
        // The skills' cones (by way) once looked through, null for what isn't shown: a clip may have hundreds of frames.
        private readonly Dictionary<ContentId, AreaClip?[]> _coneClips = new Dictionary<ContentId, AreaClip?[]>();
        // Whether the other clips can be shown, once looked through, by their asset's id and their field's name.
        private readonly Dictionary<(ContentId Id, string Clip), bool> _shownClips = new Dictionary<(ContentId Id, string Clip), bool>();
        private readonly Dictionary<ContentId, NpcAsset> _npcs = new Dictionary<ContentId, NpcAsset>();
        private readonly Dictionary<ContentId, LocationAsset> _locations = new Dictionary<ContentId, LocationAsset>();
        // The boss locations by their key's id.
        private readonly Dictionary<ContentId, ContentId> _openedByKey = new Dictionary<ContentId, ContentId>();
        private readonly Dictionary<ContentId, QuestAsset> _quests = new Dictionary<ContentId, QuestAsset>();
        private readonly Dictionary<ContentId, RecipeAsset> _recipes = new Dictionary<ContentId, RecipeAsset>();
        private readonly Dictionary<ContentId, SetAsset> _sets = new Dictionary<ContentId, SetAsset>();
        private readonly List<ContentId> _itemIds = new List<ContentId>();
        private readonly List<ContentId> _enemyIds = new List<ContentId>();
        // The windows' rows follow the catalog; the content blob sorts quests and recipes by their ids' hashes.
        private readonly List<ContentId> _questIds = new List<ContentId>();
        private readonly List<ContentId> _recipeIds = new List<ContentId>();
        private readonly List<ContentId> _classIds = new List<ContentId>();
        private readonly Dictionary<ContentId, AppearanceOption> _hairstyles = new Dictionary<ContentId, AppearanceOption>();
        private readonly Dictionary<ContentId, AppearanceOption> _beards = new Dictionary<ContentId, AppearanceOption>();
        private readonly Dictionary<ContentId, SkinTone> _skinTones = new Dictionary<ContentId, SkinTone>();
        private readonly List<VillagerAsset> _hubVillagers = new List<VillagerAsset>();
        private readonly List<string> _maleNames = new List<string>();
        private readonly List<string> _femaleNames = new List<string>();
        // What is shown for each nameless item, skill, effect, location, class, quest and enemy, once warned about; kept because reading an asset's name allocates.
        private readonly Dictionary<ContentId, string> _itemFallbackNames = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _skillFallbackNames = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _effectFallbackNames = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _locationFallbackNames = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _classFallbackNames = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _questFallbackNames = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _enemyFallbackNames = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _npcFallbackNames = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _setFallbackNames = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _hairstyleFallbackNames = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _beardFallbackNames = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _skinToneFallbackNames = new Dictionary<ContentId, string>();

        /// <summary>
        /// Throws on an empty catalog entry, on two assets of one kind with the same id, on a second appearance asset and
        /// on two options of one kind with the same id.
        /// </summary>
        public ContentAssetIndex(ContentCatalog catalog)
        {
            for (int i = 0; i < catalog.Assets.Count; i++)
            {
                var asset = catalog.Assets[i];
                // Unity's null check: it also catches a reference to a deleted asset.
                if (asset == null)
                {
                    throw new ArgumentException($"Content catalog entry {i} is empty.", nameof(catalog));
                }

                switch (asset)
                {
                    case ClassAsset characterClass:
                        Add(_classes, characterClass, "class");
                        _classIds.Add(new ContentId(characterClass.name));
                        break;
                    case EnemyAsset enemy:
                        Add(_enemies, enemy, "enemy");
                        _enemyIds.Add(new ContentId(enemy.name));
                        break;
                    case ItemAsset item:
                        Add(_items, item, "item");
                        _itemIds.Add(new ContentId(item.name));
                        break;
                    case SkillAsset skill:
                        Add(_skills, skill, "skill");
                        break;
                    case EffectAsset effect:
                        Add(_effects, effect, "effect");
                        break;
                    case LocationAsset location:
                        Add(_locations, location, "location");
                        AddNpcs(location);
                        AddVillagers(location);
                        AddShop(location);
                        AddKey(location);
                        break;
                    case QuestAsset quest:
                        Add(_quests, quest, "quest");
                        _questIds.Add(new ContentId(quest.name));
                        break;
                    case RecipeAsset recipe:
                        Add(_recipes, recipe, "recipe");
                        _recipeIds.Add(new ContentId(recipe.name));
                        break;
                    case SetAsset set:
                        Add(_sets, set, "set");
                        break;
                    case AppearanceAsset appearance:
                        AddAppearance(appearance);
                        break;
                }
            }
        }

        /// <summary>The catalog's appearance asset; null for content without one (its characters draw their class look).</summary>
        public AppearanceAsset? Appearance { get; private set; }

        /// <summary>
        /// The villagers who walk in the hub's village (its location asset's <see cref="LocationAsset.Villagers"/>, empty
        /// entries left out with a warning); empty for content without a hub.
        /// </summary>
        public IReadOnlyList<VillagerAsset> HubVillagers => _hubVillagers;

        /// <summary>
        /// The shop the hub's shop building opens (its location asset's <see cref="LocationAsset.Shop"/>); null for content
        /// without a hub or a hub without one.
        /// </summary>
        public ShopAsset? HubShop { get; private set; }

        public bool TryGetClass(ContentId id, [MaybeNullWhen(false)] out ClassAsset asset) => _classes.TryGetValue(id, out asset);

        public bool TryGetEnemy(ContentId id, [MaybeNullWhen(false)] out EnemyAsset asset) => _enemies.TryGetValue(id, out asset);

        /// <summary>Every enemy's id in the catalog's order, the dummies' too.</summary>
        public IReadOnlyList<ContentId> EnemyIds => _enemyIds;

        /// <summary>An NPC of any of the catalog's locations.</summary>
        public bool TryGetNpc(ContentId id, [MaybeNullWhen(false)] out NpcAsset asset) => _npcs.TryGetValue(id, out asset);

        public bool TryGetItem(ContentId id, [MaybeNullWhen(false)] out ItemAsset asset) => _items.TryGetValue(id, out asset);

        /// <summary>Every item's id in the catalog's order.</summary>
        public IReadOnlyList<ContentId> ItemIds => _itemIds;

        public bool TryGetRecipe(ContentId id, [MaybeNullWhen(false)] out RecipeAsset asset) => _recipes.TryGetValue(id, out asset);

        public bool TryGetQuest(ContentId id, [MaybeNullWhen(false)] out QuestAsset asset) => _quests.TryGetValue(id, out asset);

        /// <summary>Every quest's id in the catalog's order, the quests window's rows' order.</summary>
        public IReadOnlyList<ContentId> QuestIds => _questIds;

        /// <summary>Every recipe's id in the catalog's order, the forge's rows' order.</summary>
        public IReadOnlyList<ContentId> RecipeIds => _recipeIds;

        /// <summary>The classes' ids in the catalog's order (the tavern lists them so).</summary>
        public IReadOnlyList<ContentId> ClassIds => _classIds;

        public bool TryGetSkill(ContentId id, [MaybeNullWhen(false)] out SkillAsset asset) => _skills.TryGetValue(id, out asset);

        public bool TryGetLocation(ContentId id, [MaybeNullWhen(false)] out LocationAsset asset) => _locations.TryGetValue(id, out asset);

        public bool TryGetHairstyle(ContentId id, [MaybeNullWhen(false)] out AppearanceOption option) => _hairstyles.TryGetValue(id, out option);

        public bool TryGetBeard(ContentId id, [MaybeNullWhen(false)] out AppearanceOption option) => _beards.TryGetValue(id, out option);

        public bool TryGetSkinTone(ContentId id, [MaybeNullWhen(false)] out SkinTone tone) => _skinTones.TryGetValue(id, out tone);

        /// <summary>The item's icon; null (the caller draws the empty slot) for an item without one or an unknown id.</summary>
        public Sprite? ItemIcon(ContentId id) => TryGetItem(id, out var item) ? Assigned(item.Icon) : null;

        /// <summary>The skill's icon; null (the caller draws the empty slot) for a skill without one or an unknown id.</summary>
        public Sprite? SkillIcon(ContentId id) => TryGetSkill(id, out var skill) ? Assigned(skill.Icon) : null;

        /// <summary>What the skill's projectile looks like; null for a skill without one (it doesn't shoot) or an unknown id.</summary>
        public SpriteClip? ProjectileClip(ContentId id) => TryGetSkill(id, out var skill) && skill.ProjectileClip.IsComplete ? skill.ProjectileClip : null;

        /// <summary>What an upgrade makes its upgraded skill be called; empty for one that leaves the name, a skill that is no upgrade or an unknown id.</summary>
        public string UpgradedName(ContentId upgrade) => TryGetSkill(upgrade, out var skill) && !string.IsNullOrWhiteSpace(skill.UpgradedName) ? skill.UpgradedName : string.Empty;

        /// <summary>The class's icon; null (the caller draws none) for a class without one or an unknown id.</summary>
        public Sprite? ClassIcon(ContentId id) => TryGetClass(id, out var characterClass) ? Assigned(characterClass.Icon) : null;

        /// <summary>How the class plays, line by line; none for a class without lines or an unknown id.</summary>
        public IReadOnlyList<string> ClassLines(ContentId id) => TryGetClass(id, out var characterClass) ? characterClass.Lines : Array.Empty<string>();

        /// <summary>The effect's icon; null (the caller draws its frame alone) for an effect without one or an unknown id.</summary>
        public Sprite? EffectIcon(ContentId id) => _effects.TryGetValue(id, out var effect) ? Assigned(effect.Icon) : null;

        /// <summary>The sign over the head of a unit that holds the effect; null for an effect without one or an unknown id.</summary>
        public Sprite? EffectMark(ContentId id) => _effects.TryGetValue(id, out var effect) ? Assigned(effect.Mark) : null;

        /// <summary>
        /// The clip a hit of the effect's damage over time plays; null for an effect without one, an unknown id and, with one
        /// warning per effect, a clip that is only half filled in.
        /// </summary>
        public SpriteClip? TickClip(ContentId id) => _effects.TryGetValue(id, out var effect) ? Filled(id, effect, nameof(EffectAsset.TickClip), effect.TickClip, "its ticks show the number alone") : null;

        /// <summary>
        /// The light on a unit the effect has just landed on; null for an effect without one, an unknown id and, with one warning
        /// per effect, a clip that is only half filled in.
        /// </summary>
        public AreaClip? LandingClip(ContentId id) => _effects.TryGetValue(id, out var effect) ? Filled(id, effect, nameof(EffectAsset.LandingClip), effect.LandingClip, "it lands without a light") : null;

        /// <summary>
        /// The sign that loops over the head of a unit with the effect; null for an effect without one, an unknown id and, with
        /// one warning per effect, a clip that is only half filled in.
        /// </summary>
        public SpriteClip? EffectMarkClip(ContentId id) => _effects.TryGetValue(id, out var effect) ? Filled(id, effect, nameof(EffectAsset.MarkClip), effect.MarkClip, "no sign shows over a head") : null;

        /// <summary>
        /// The effect's shots as they wait over its holder; null for an effect without them, an unknown id and, with one warning per
        /// effect, when a clip of theirs is only half filled in.
        /// </summary>
        public WaitingShot[]? WaitingShots(ContentId id)
        {
            if (!_effects.TryGetValue(id, out var effect))
            {
                return null;
            }

            const string Field = nameof(EffectAsset.WaitingShots);
            var shots = effect.WaitingShots;
            if (!_shownClips.TryGetValue((id, Field), out bool isShown))
            {
                isShown = LookThrough(id, effect, Field, shots.Length == 0, Array.TrueForAll(shots, shot => shot.Clip.IsComplete), "a missing frame or no frame rate", "no shot waits over a head");
            }

            return isShown ? shots : null;
        }

        /// <summary>
        /// Where a shot of the effect waited over its holder's head, in the view's space from the holder's feet; null as for
        /// <see cref="WaitingShots"/>, and for a skill that the effect doesn't launch.
        /// </summary>
        public Vector2? RestingPlace(ContentId effectId, int place, ContentId launchedSkill)
        {
            return WaitingShots(effectId) is { } shots && place < shots.Length
                && _skills.TryGetValue(launchedSkill, out var skill) && _effects[effectId].LaunchedSkill == skill ? shots[place].Offset : null;
        }

        /// <summary>
        /// The frames of the skill's spell as it grows in front of its caster; null for a skill without them, an unknown id and,
        /// with one warning per skill, a clip that lacks a frame.
        /// </summary>
        public Sprite[]? CastClip(ContentId id) => _skills.TryGetValue(id, out var skill) ? Filled(id, skill, nameof(SkillAsset.CastClip), skill.CastClip, "nothing grows while it is cast") : null;

        /// <summary>The frames of the mark on the ground where the skill's area will fall; null as for <see cref="CastClip"/>.</summary>
        public Sprite[]? CastCircle(ContentId id) => _skills.TryGetValue(id, out var skill) ? Filled(id, skill, nameof(SkillAsset.CastCircle), skill.CastCircle, "nothing marks where it will fall") : null;

        /// <summary>What falls on the skill's area at the end of its cast; null as for <see cref="HitClip"/>.</summary>
        public SpriteClip? FallClip(ContentId id) => _skills.TryGetValue(id, out var skill) ? Filled(id, skill, nameof(SkillAsset.FallClip), skill.FallClip, "nothing falls before its area lands") : null;

        /// <summary>
        /// The clip the skill's blow or projectile plays on the body it hits; null for a skill without one, an unknown id and, with one
        /// warning per skill, a clip that is only half filled in.
        /// </summary>
        public SpriteClip? HitClip(ContentId id) => _skills.TryGetValue(id, out var skill) ? Filled(id, skill, nameof(SkillAsset.HitClip), skill.HitClip, "its hits look like any other") : null;

        /// <summary>What a hit of the skill does to the ground under whom it strikes; null as for <see cref="AreaClip"/>.</summary>
        public AreaClip? StruckClip(ContentId id) => _skills.TryGetValue(id, out var skill) ? Filled(id, skill, nameof(SkillAsset.StruckClip), skill.StruckClip, "the ground under whom it strikes stays whole") : null;

        /// <summary>
        /// The clip a round area of the skill plays; null for a skill without one, an unknown id and, with one warning per
        /// skill, a clip that is only half filled in. Looked through at the first call only.
        /// </summary>
        public AreaClip? AreaClip(ContentId id) => _skills.TryGetValue(id, out var skill) ? Filled(id, skill, nameof(SkillAsset.AreaClip), skill.AreaClip, "its area shows only its hits") : null;

        /// <summary>How a character that uses the skill moves (<see cref="SkillAsset.Motion"/>); a strike for an unknown id.</summary>
        public SwingMotion Motion(ContentId id) => _skills.TryGetValue(id, out var skill) ? skill.Motion : SwingMotion.Strike;

        /// <summary>
        /// The clip a cone of the skill plays that points this way; null as for <see cref="AreaClip"/>, and for a skill with
        /// clips for some of the ways only.
        /// </summary>
        /// <param name="way">0 (straight up the screen) to <see cref="SkillAsset.DrawnConeWays"/> - 1 (straight down), over right.</param>
        public AreaClip? ConeClip(ContentId id, int way)
        {
            if (!_coneClips.TryGetValue(id, out var clips))
            {
                if (!_skills.TryGetValue(id, out var skill))
                {
                    return null;
                }

                clips = skill.ConeClips.Length == SkillAsset.DrawnConeWays ? Array.ConvertAll(skill.ConeClips, clip => clip.IsComplete ? clip : null) : Array.Empty<AreaClip?>();
                _coneClips.Add(id, clips);
                if (skill.ConeClips.Length > 0 && (clips.Length == 0 || Array.IndexOf(clips, null) >= 0))
                {
                    Debug.LogWarning($"Skill '{skill.name}' has incomplete ConeClips: not {SkillAsset.DrawnConeWays} of them, a missing frame, parts of different lengths or no frame rate; its area shows only its hits.");
                }
            }

            return clips.Length > 0 ? clips[way] : null;
        }

        /// <summary>Whether its icon gets a debuff's frame; false for an unknown id.</summary>
        public bool IsDebuff(ContentId id) => _effects.TryGetValue(id, out var effect) && effect.IsDebuff;

        /// <summary>Whether it is a stun, whose sign shows before every other; false for an unknown id.</summary>
        public bool IsStun(ContentId id) => _effects.TryGetValue(id, out var effect) && effect.IsStun;

        /// <summary>What the colors of whoever holds the effect are multiplied by (<see cref="EffectAsset.HolderTint"/>); white, none, for an unknown id.</summary>
        public Color HolderTint(ContentId id) => _effects.TryGetValue(id, out var effect) ? effect.HolderTint : Color.white;

        /// <summary>The item's display name; without one its key, for an unknown id the id, with one warning per item id.</summary>
        public string ItemName(ContentId id)
        {
            TryGetItem(id, out var item);
            return NameOf(id, item != null ? item.DisplayName : null, item, _itemFallbackNames, "item");
        }

        /// <summary>The skill's display name; without one its key, for an unknown id the id, with one warning per skill id.</summary>
        public string SkillName(ContentId id)
        {
            TryGetSkill(id, out var skill);
            return NameOf(id, skill != null ? skill.DisplayName : null, skill, _skillFallbackNames, "skill");
        }

        /// <summary>The boss location a key lets a group into; false for anything that is no location's key.</summary>
        public bool TryGetOpenedBy(ContentId key, out ContentId location) => _openedByKey.TryGetValue(key, out location);

        /// <summary>The location's display name; without one its key, for an unknown id the id, with one warning per location id.</summary>
        public string LocationName(ContentId id)
        {
            TryGetLocation(id, out var location);
            return NameOf(id, location != null ? location.DisplayName : null, location, _locationFallbackNames, "location");
        }

        /// <summary>The class's display name; without one its key, for an unknown id the id, with one warning per class id.</summary>
        public string ClassName(ContentId id)
        {
            TryGetClass(id, out var characterClass);
            return NameOf(id, characterClass != null ? characterClass.DisplayName : null, characterClass, _classFallbackNames, "class");
        }

        /// <summary>The quest's display name; without one its key, for an unknown id the id, with one warning per quest id.</summary>
        public string QuestName(ContentId id)
        {
            TryGetQuest(id, out var quest);
            return NameOf(id, quest != null ? quest.DisplayName : null, quest, _questFallbackNames, "quest");
        }

        /// <summary>The enemy's display name; without one its key, for an unknown id the id, with one warning per enemy id.</summary>
        public string EnemyName(ContentId id)
        {
            TryGetEnemy(id, out var enemy);
            return NameOf(id, enemy != null ? enemy.DisplayName : null, enemy, _enemyFallbackNames, "enemy");
        }

        /// <summary>The NPC's display name; without one its key, for an unknown id the id, with one warning per NPC id.</summary>
        public string NpcName(ContentId id)
        {
            TryGetNpc(id, out var npc);
            return NameOf(id, npc != null ? npc.DisplayName : null, npc, _npcFallbackNames, "NPC");
        }

        /// <summary>The set's display name; without one its key, for an unknown id the id, with one warning per set id.</summary>
        public string SetName(ContentId id)
        {
            _sets.TryGetValue(id, out var set);
            return NameOf(id, set != null ? set.DisplayName : null, set, _setFallbackNames, "set");
        }

        /// <summary>The effect's display name; without one its key, for an unknown id the id, with one warning per effect id.</summary>
        public string EffectName(ContentId id)
        {
            _effects.TryGetValue(id, out var effect);
            return NameOf(id, effect != null ? effect.DisplayName : null, effect, _effectFallbackNames, "effect");
        }

        /// <summary>The hairstyle's display name; without one its key, for an unknown id the id, with one warning per hairstyle.</summary>
        public string HairstyleName(ContentId id)
        {
            _hairstyles.TryGetValue(id, out var option);
            return OptionNameOf(id, option?.DisplayName, option?.Key, _hairstyleFallbackNames, "hairstyle");
        }

        /// <summary>The beard's display name; without one its key, for an unknown id the id, with one warning per beard.</summary>
        public string BeardName(ContentId id)
        {
            _beards.TryGetValue(id, out var option);
            return OptionNameOf(id, option?.DisplayName, option?.Key, _beardFallbackNames, "beard");
        }

        /// <summary>The skin tone's display name; without one its key, for an unknown id the id, with one warning per skin tone.</summary>
        public string SkinToneName(ContentId id)
        {
            _skinTones.TryGetValue(id, out var tone);
            return OptionNameOf(id, tone?.DisplayName, tone?.Key, _skinToneFallbackNames, "skin tone");
        }

        /// <summary>
        /// The appearance asset's male names a new character's name is drawn from, trimmed, in the asset's order; a blank one
        /// or one longer than a character's name holds (FixedString64Bytes) is left out. Empty without an appearance asset.
        /// </summary>
        public IReadOnlyList<string> MaleNames => _maleNames;

        /// <summary>The female names, as <see cref="MaleNames"/>.</summary>
        public IReadOnlyList<string> FemaleNames => _femaleNames;

        /// <summary>The item's one-line description; empty for an item without one or an unknown id.</summary>
        public string ItemDescription(ContentId id) => TryGetItem(id, out var item) ? item.Description : "";

        /// <summary>The skill's one-line description; empty for a skill without one or an unknown id.</summary>
        public string SkillDescription(ContentId id) => TryGetSkill(id, out var skill) ? skill.Description : "";

        /// <summary>The quest's description, as written; empty for a quest without one or an unknown id.</summary>
        public string QuestDescription(ContentId id) => TryGetQuest(id, out var quest) ? quest.Description : "";

        /// <summary>The effect's one-line description; empty for an effect without one or an unknown id.</summary>
        public string EffectDescription(ContentId id) => _effects.TryGetValue(id, out var effect) ? effect.Description : "";

        /// <summary>How the skills window groups the skill; None for a skill without one or an unknown id.</summary>
        public SkillCategory SkillCategoryOf(ContentId id) => TryGetSkill(id, out var skill) ? skill.Category : SkillCategory.None;

        /// <summary>A real null for a field left empty: the editor fills it with an object that only Unity's null check sees through.</summary>
        private Sprite? Assigned(Sprite? icon) => icon != null ? icon : null;

        /// <summary>The clip, or null for an empty one and, with one warning per asset, for one only half filled in.</summary>
        private SpriteClip? Filled(ContentId id, ScriptableObject asset, string field, SpriteClip clip, string shownInstead)
        {
            // Every blow asks, and few skills have one.
            if (clip.Frames.Length == 0)
            {
                return null;
            }

            if (!_shownClips.TryGetValue((id, field), out bool isShown))
            {
                isShown = LookThrough(id, asset, field, isEmpty: false, clip.IsComplete, "a missing frame or no frame rate", shownInstead);
            }

            return isShown ? clip : null;
        }

        /// <summary>As the other, for a clip in parts.</summary>
        private AreaClip? Filled(ContentId id, ScriptableObject asset, string field, AreaClip clip, string shownInstead)
        {
            if (clip.IsEmpty)
            {
                return null;
            }

            if (!_shownClips.TryGetValue((id, field), out bool isShown))
            {
                isShown = LookThrough(id, asset, field, isEmpty: false, clip.IsComplete, "a missing frame, parts of different lengths or no frame rate", shownInstead);
            }

            return isShown ? clip : null;
        }

        /// <summary>As the other, for frames whose rate the cast sets.</summary>
        private Sprite[]? Filled(ContentId id, ScriptableObject asset, string field, Sprite[] frames, string shownInstead)
        {
            if (!_shownClips.TryGetValue((id, field), out bool isShown))
            {
                isShown = LookThrough(id, asset, field, frames.Length == 0, Array.TrueForAll(frames, frame => frame != null), "a missing frame", shownInstead);
            }

            return isShown ? frames : null;
        }

        /// <summary>The answer kept for every later call, with a warning for a clip half filled in.</summary>
        private bool LookThrough(ContentId id, ScriptableObject asset, string field, bool isEmpty, bool isComplete, string lack, string shownInstead)
        {
            bool isShown = !isEmpty && isComplete;
            _shownClips.Add((id, field), isShown);
            if (!isEmpty && !isComplete)
            {
                Debug.LogWarning($"{(asset is EffectAsset ? "Effect" : "Skill")} '{asset.name}' has an incomplete {field}: {lack}; {shownInstead}.");
            }

            return isShown;
        }

        private string NameOf(ContentId id, string? displayName, ScriptableObject? asset, Dictionary<ContentId, string> fallbackNames, string kind)
        {
            if (displayName != null && !string.IsNullOrWhiteSpace(displayName))
            {
                return displayName;
            }

            if (!fallbackNames.TryGetValue(id, out var fallback))
            {
                fallback = asset != null ? asset.name : id.ToString();
                fallbackNames.Add(id, fallback);
                Debug.LogWarning($"No display name for {kind} '{fallback}' in the content catalog; the interface shows that instead.");
            }

            return fallback;
        }

        /// <summary>An appearance option's name: as <see cref="NameOf"/>, the key coming from the option, not an asset.</summary>
        private string OptionNameOf(ContentId id, string? displayName, string? key, Dictionary<ContentId, string> fallbackNames, string kind)
        {
            if (displayName != null && !string.IsNullOrWhiteSpace(displayName))
            {
                return displayName;
            }

            if (!fallbackNames.TryGetValue(id, out var fallback))
            {
                fallback = key ?? id.ToString();
                fallbackNames.Add(id, fallback);
                Debug.LogWarning($"No display name for {kind} '{fallback}' in the content catalog; the interface shows that instead.");
            }

            return fallback;
        }

        /// <summary>The usable names of both lists (<see cref="MaleNames"/>); one warning naming the asset for those left out.</summary>
        private void AddNames(AppearanceAsset appearance)
        {
            int skipped = AddUsable(_maleNames, appearance.MaleNames) + AddUsable(_femaleNames, appearance.FemaleNames);
            if (skipped > 0)
            {
                Debug.LogWarning($"Appearance '{appearance.name}': {skipped} name(s) blank or longer than {FixedString64Bytes.UTF8MaxLengthInBytes} bytes are left out of the character editor.");
            }
        }

        /// <summary>Adds the usable names, trimmed; returns how many were left out.</summary>
        private int AddUsable(List<string> usable, List<string> listed)
        {
            int skipped = 0;
            foreach (var name in listed)
            {
                string trimmed = name?.Trim() ?? "";
                if (trimmed.Length == 0 || Encoding.UTF8.GetByteCount(trimmed) > FixedString64Bytes.UTF8MaxLengthInBytes)
                {
                    skipped++;
                    continue;
                }

                usable.Add(trimmed);
            }

            return skipped;
        }

        /// <summary>One NPC may stand in several places; two of one key are a mistake, as in the catalog.</summary>
        private void AddNpcs(LocationAsset location)
        {
            foreach (var place in location.Npcs)
            {
                if (place.Npc != null && !(_npcs.TryGetValue(new ContentId(place.Npc.name), out var known) && known == place.Npc))
                {
                    Add(_npcs, place.Npc, "NPC");
                }
            }
        }

        /// <summary>The hub's villagers; another location's list is refused when the catalog is baked, so it is not read.</summary>
        private void AddVillagers(LocationAsset location)
        {
            if (!location.IsHub)
            {
                return;
            }

            for (int i = 0; i < location.Villagers.Count; i++)
            {
                var villager = location.Villagers[i];
                // Unity's null check: it also catches a reference to a deleted asset.
                if (villager == null)
                {
                    Debug.LogWarning($"Location '{location.name}' villager {i} is empty; it doesn't walk.");
                    continue;
                }

                _hubVillagers.Add(villager);
            }
        }

        private void AddShop(LocationAsset location)
        {
            // Unity's null check: it also catches a reference to a deleted asset.
            if (location.IsHub && location.Shop != null)
            {
                HubShop = location.Shop;
            }
        }

        private void AddKey(LocationAsset location)
        {
            // Unity's null check, as above; the content build refuses a key of two locations.
            if (location.KeyItem != null)
            {
                _openedByKey[new ContentId(location.KeyItem.name)] = new ContentId(location.name);
            }
        }

        private void AddAppearance(AppearanceAsset appearance)
        {
            if (Appearance != null)
            {
                throw new ArgumentException($"Content catalog: '{appearance.name}' is a second appearance asset; the catalog lists one ('{Appearance.name}').");
            }

            Appearance = appearance;
            // Both bodies' hairstyles in one lookup: a key is unique across the lists (decision 59).
            AddKeyed(_hairstyles, appearance.MaleHairstyles, option => option.Key, "hairstyle");
            AddKeyed(_hairstyles, appearance.FemaleHairstyles, option => option.Key, "hairstyle");
            AddKeyed(_beards, appearance.Beards, option => option.Key, "beard");
            AddKeyed(_skinTones, appearance.SkinTones, tone => tone.Key, "skin tone");
            AddNames(appearance);
        }

        /// <summary>Each entry by the id of its key; throws on two entries of one kind with the same id.</summary>
        private void AddKeyed<T>(Dictionary<ContentId, T> entries, List<T> listed, Func<T, string> keyOf, string kind)
        {
            foreach (var entry in listed)
            {
                string key = keyOf(entry);
                if (!entries.TryAdd(new ContentId(key), entry))
                {
                    throw new ArgumentException($"Content catalog: {kind} '{key}' has the id of another {kind}.");
                }
            }
        }

        private void Add<T>(Dictionary<ContentId, T> assets, T asset, string kind) where T : ScriptableObject
        {
            if (!assets.TryAdd(new ContentId(asset.name), asset))
            {
                throw new ArgumentException($"Content catalog: '{asset.name}' has the id of another {kind}.");
            }
        }
    }
}
