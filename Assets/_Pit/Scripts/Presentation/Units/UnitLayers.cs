using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The layers a character view draws over its body: each main equipment slot's item on its own layer (main hand, off
    /// hand, helmet, armor, gloves, boots, cloak), with its look's worn clips; a one-handed weapon in the off hand with its
    /// look's off-hand clips; a cloak also on the second cloak layer with its look's over clips (no other item's over
    /// clips are drawn); its appearance's hairstyle and beard on their layers, in their own colors, the hair hidden while
    /// the helmet layer shows an item. While <see cref="GameSettings.ShowHelmets"/> is off a character is chosen as if its
    /// helmet slot were empty; a villager keeps its headwear. An item or option without a look (no frames in those clips) is
    /// not drawn; one without clips for the set of weapons the body is drawn with, or whose clips don't match the body's frame
    /// counts, is not drawn either and logged once. Each item and option is checked once per layer and body and remembered. A
    /// villager's outfit is chosen the same way from its pieces' looks (by <see cref="GearLook"/>, beside the choice by item id), each piece on its slot's layer.
    /// Also sorts a view's layers by <see cref="PresentationConfig.LayerOrder"/>, one order whichever way the unit faces
    /// (units are drawn from the front only). The layers play the body's clip and frame (<see cref="UnitAnimator"/>).
    /// </summary>
    public sealed class UnitLayers
    {
        private readonly ContentAssetIndex _assets;
        private readonly PresentationConfig _config;
        private readonly GameSettings _settings;
        private readonly WornGear _hidden = new WornGear(null, Color.white);
        private readonly Dictionary<(ContentId Item, UnitLayer Layer, WeaponSet Set, BodyLook Body), WornGear> _gear = new Dictionary<(ContentId, UnitLayer, WeaponSet, BodyLook), WornGear>();
        // Villagers' outfit pieces, by their look's reference.
        private readonly Dictionary<(GearLook Look, UnitLayer Layer, BodyLook Body), WornGear> _pieces = new Dictionary<(GearLook, UnitLayer, BodyLook), WornGear>();
        // The last choice, by UnitLayer value.
        private readonly WornGear[] _shown;

        public UnitLayers(ContentAssetIndex assets, PresentationConfig config, GameSettings settings)
        {
            _assets = assets;
            _config = config;
            _settings = settings;
            int count = Enum.GetValues(typeof(UnitLayer)).Length;
            _shown = new WornGear[count];
            CheckOrder(config.LayerOrder, count);
        }

        /// <summary>
        /// Whether a character chosen now is drawn with its helmet. No event tells of a change: a drawer that keeps a choice
        /// compares this with the value it chose under, each frame.
        /// </summary>
        public bool ShowsHelmets => _settings.ShowHelmets;

        /// <summary>How many times equipment was applied to a view: the sync re-reads it only when it can have changed.</summary>
        public int AppliedCount { get; private set; }

        /// <summary>How many layer sortings were written: only the ones that change (a pooled view taken again writes none).</summary>
        public int SortingWrites { get; private set; }

        /// <summary>
        /// What each layer shows over a body, by <see cref="UnitLayer"/> value: each main slot's item on its layer, and the
        /// appearance's hairstyle (unless the helmet layer shows an item) and beard; nothing on the layers of empty slots,
        /// of no beard, of a helmet while <see cref="ShowsHelmets"/> is false and of what can't be drawn.
        /// <paramref name="appearance"/> is null for a character drawn without one (<see cref="UnitStyler"/> decides).
        /// Valid until the next choice.
        /// </summary>
        public ReadOnlySpan<WornGear> Choose(DrawnBody body, ReadOnlySpan<EquipmentSlot> equipment, Appearance? appearance)
        {
            Array.Fill(_shown, _hidden);
            bool showsHelmets = ShowsHelmets;
            for (int i = 0; i < equipment.Length; i++)
            {
                var slot = equipment[i];
                if (!slot.IsEmpty && TryGetLayer(slot.Kind, out var layer) && (showsHelmets || layer != UnitLayer.Helmet))
                {
                    _shown[(int)layer] = Resolve(slot.ItemId, layer, body);
                    if (layer == UnitLayer.Cloak)
                    {
                        _shown[(int)UnitLayer.CloakOver] = Resolve(slot.ItemId, UnitLayer.CloakOver, body);
                    }
                }
            }

            ChooseHair(body, appearance);
            return _shown;
        }

        /// <summary>
        /// The same for a villager: each outfit piece's look on its slot's layer (a cloak's over clips on the second cloak
        /// layer), then the appearance's hair and beard as for a character. It holds nothing, so all of it is of the set
        /// <see cref="WeaponSet.OneHanded"/>, and only stands and walks. Each piece's look is checked once per layer and
        /// body look and remembered (by reference: a look is a content asset's object). Valid until the next choice.
        /// </summary>
        public ReadOnlySpan<WornGear> Choose(BodyLook body, VillagerAsset villager, Appearance? appearance)
        {
            Array.Fill(_shown, _hidden);
            var outfit = villager.Outfit;
            for (int i = 0; i < outfit.Count; i++)
            {
                var piece = outfit[i];
                if (piece != null && TryGetLayer(piece.Slot, out var layer))
                {
                    _shown[(int)layer] = Resolve(piece.Look, layer, body, villager);
                    if (layer == UnitLayer.Cloak)
                    {
                        _shown[(int)UnitLayer.CloakOver] = Resolve(piece.Look, UnitLayer.CloakOver, body, villager);
                    }
                }
            }

            ChooseHair(new DrawnBody(body, WeaponSet.OneHanded), appearance);
            return _shown;
        }

        /// <summary>The trail a character drawn with a choice leaves: its main hand's, else its off hand's.</summary>
        public SwingTrail TrailOf(ReadOnlySpan<WornGear> gear)
        {
            var trail = gear[(int)UnitLayer.MainHand].Trail;
            return trail != SwingTrail.None ? trail : gear[(int)UnitLayer.OffHand].Trail;
        }

        /// <summary>Shows a choice on a view. Call after the view's body look is applied.</summary>
        public void Apply(UnitView view, ReadOnlySpan<WornGear> gear)
        {
            AppliedCount++;
            for (int layer = 0; layer < gear.Length; layer++)
            {
                if (layer != (int)UnitLayer.Body)
                {
                    Show(view, layer, gear[layer]);
                }
            }
        }

        /// <summary>Hides every gear layer and gives it its plain color back: an enemy's view, or a view going to the pool.</summary>
        public void Clear(UnitView view)
        {
            for (int layer = 0; layer < view.Renderers.Length; layer++)
            {
                if (layer != (int)UnitLayer.Body)
                {
                    Show(view, layer, _hidden);
                }
            }
        }

        /// <summary>
        /// Sorts the view's layers by the config's order, bottom first; writes only the changed ones. Called when a view
        /// is taken: a turn only mirrors, so the order never changes after that.
        /// </summary>
        public void Order(UnitView view)
        {
            var order = _config.LayerOrder;
            if (order == null)
            {
                return;
            }

            for (int i = 0; i < order.Length; i++)
            {
                // An unknown layer was reported when the config was checked.
                int layer = (int)order[i];
                if ((uint)layer >= (uint)view.Renderers.Length)
                {
                    continue;
                }

                var renderer = view.Renderers[layer];
                if (renderer.sortingOrder != i)
                {
                    renderer.sortingOrder = i;
                    SortingWrites++;
                }
            }
        }

        /// <summary>Writes a layer's gear only when it changed; a change makes the next frame be written in full.</summary>
        private void Show(UnitView view, int layer, in WornGear gear)
        {
            if (ReferenceEquals(view.LayerClips[layer], gear.Clips) && view.LayerTints[layer] == gear.Tint)
            {
                return;
            }

            var renderer = view.Renderers[layer];
            bool isShown = gear.Clips != null;
            view.LayerClips[layer] = gear.Clips;
            view.LayerTints[layer] = gear.Tint;
            renderer.color = gear.Tint * view.HolderTint;
            renderer.enabled = isShown;
            if (!isShown)
            {
                renderer.sprite = null;
            }

            view.Frame = -1;
        }

        /// <summary>
        /// The clips and tint an item (or, on the hair and beard layers, an appearance option) is drawn with on a layer over
        /// a body, checked once per id, layer and body look. No id (no beard): hidden.
        /// </summary>
        private WornGear Resolve(ContentId id, UnitLayer layer, DrawnBody body)
        {
            if (id.IsNone)
            {
                return _hidden;
            }

            var key = (id, layer, body.Set, body.Look);
            if (_gear.TryGetValue(key, out var gear))
            {
                return gear;
            }

            gear = layer == UnitLayer.Hair || layer == UnitLayer.Beard ? CheckOption(id, layer, body) : Check(id, layer, body);
            _gear.Add(key, gear);
            return gear;
        }

        /// <summary>A villager's outfit piece on a layer over a body: its worn clips (a cloak's over clips on the second cloak layer), checked once.</summary>
        private WornGear Resolve(GearLook look, UnitLayer layer, BodyLook body, VillagerAsset villager)
        {
            var key = (look, layer, body);
            if (_pieces.TryGetValue(key, out var gear))
            {
                return gear;
            }

            bool isOver = layer == UnitLayer.CloakOver;
            gear = Fit(isOver ? look.Over : look.Worn, new DrawnBody(body, WeaponSet.OneHanded), $"Villager '{villager.name}': its {layer} piece has {(isOver ? nameof(GearLook.Over) : nameof(GearLook.Worn))} clips", look.Tint, SwingTrail.None, (clips, drawn) => clips.VillagerMisfits(drawn));
            _pieces.Add(key, gear);
            return gear;
        }

        /// <summary>The appearance's hairstyle (unless the helmet layer shows something) and beard over a choice; none without an appearance.</summary>
        private void ChooseHair(DrawnBody body, Appearance? appearance)
        {
            if (appearance == null)
            {
                return;
            }

            var look = appearance.Value;
            // A helmet or a hood hides the hair; the beard stays (Yura, 2026-12-08).
            if (_shown[(int)UnitLayer.Helmet].Clips == null)
            {
                _shown[(int)UnitLayer.Hair] = Resolve(look.Hair, UnitLayer.Hair, body);
            }

            _shown[(int)UnitLayer.Beard] = Resolve(look.Beard, UnitLayer.Beard, body);
        }

        /// <summary>A hairstyle or beard in its own colors (white tint), when it has clips that fit the body.</summary>
        private WornGear CheckOption(ContentId id, UnitLayer layer, DrawnBody body)
        {
            bool isHair = layer == UnitLayer.Hair;
            string kind = isHair ? "hairstyle" : "beard";
            AppearanceOption? option;
            bool isFound = isHair ? _assets.TryGetHairstyle(id, out option) : _assets.TryGetBeard(id, out option);
            if (!isFound || option == null)
            {
                Debug.LogWarning($"No {kind} with content id {id.Value} in the appearance asset; it is not drawn.");
                return _hidden;
            }

            return Fit(option.Look, body, $"The {kind} '{option.Key}' has clips", Color.white, SwingTrail.None, (clips, drawn) => clips.Misfits(drawn));
        }

        private WornGear Check(ContentId itemId, UnitLayer layer, DrawnBody body)
        {
            if (!_assets.TryGetItem(itemId, out var item))
            {
                Debug.LogWarning($"No item asset with content id {itemId.Value} in the content catalog; its gear is not drawn.");
                return _hidden;
            }

            var look = item.Look;
            if (look == null)
            {
                return _hidden;
            }

            var (sets, kind) = SetsFor(look, layer, item.Equipment);
            return Fit(sets, body, $"Item '{item.name}' has {kind} clips", look.Tint, look.Trail, (clips, drawn) => clips.Misfits(drawn));
        }

        /// <summary>
        /// The clips of the body's set, drawn with a tint when they fit the body; a piece without any hides the layer, one without
        /// that set's or with clips that don't fit, those <paramref name="misfitsOf"/> names, hides it with a warning.
        /// </summary>
        private WornGear Fit(GearSets? sets, DrawnBody body, string owner, Color tint, SwingTrail trail, Func<GearClips, BodyLook, IReadOnlyList<string>> misfitsOf)
        {
            if (sets == null || sets.IsEmpty)
            {
                return _hidden;
            }

            var clips = sets.Of(body.Set);
            if (clips == null)
            {
                Debug.LogWarning($"{owner}, but none for {body.Set}; it is not drawn.");
                return _hidden;
            }

            var misfits = misfitsOf(clips, body.Look);
            if (misfits.Count > 0)
            {
                Debug.LogWarning($"{owner} ({string.Join(", ", misfits)}) that don't match the body's frame counts (or are incomplete); it is not drawn.");
                return _hidden;
            }

            return new WornGear(clips, tint, trail);
        }

        /// <summary>
        /// The clips of a look a layer draws, and their field's name: a one-handed weapon's off-hand clips in the off hand (a
        /// shield is worn there as in its own slot), a cloak's over clips on the second cloak layer, else the worn clips.
        /// </summary>
        private (GearSets? Sets, string Kind) SetsFor(GearLook look, UnitLayer layer, EquipmentType type)
        {
            if (layer == UnitLayer.OffHand && type == EquipmentType.OneHandedWeapon)
            {
                return (look.OffHand, nameof(GearLook.OffHand));
            }

            return layer == UnitLayer.CloakOver ? (look.Over, nameof(GearLook.Over)) : (look.Worn, nameof(GearLook.Worn));
        }

        internal bool TryGetLayer(EquipmentSlotKind kind, out UnitLayer layer)
        {
            switch (kind)
            {
                case EquipmentSlotKind.MainHand:
                    layer = UnitLayer.MainHand;
                    return true;
                case EquipmentSlotKind.OffHand:
                    layer = UnitLayer.OffHand;
                    return true;
                case EquipmentSlotKind.Helmet:
                    layer = UnitLayer.Helmet;
                    return true;
                case EquipmentSlotKind.Armor:
                    layer = UnitLayer.Armor;
                    return true;
                case EquipmentSlotKind.Gloves:
                    layer = UnitLayer.Gloves;
                    return true;
                case EquipmentSlotKind.Boots:
                    layer = UnitLayer.Boots;
                    return true;
                case EquipmentSlotKind.Cloak:
                    layer = UnitLayer.Cloak;
                    return true;
                default:
                    layer = default;
                    return false;
            }
        }

        /// <summary>
        /// The order must name every layer once (and nothing else), or some layer's sorting is left as it was: an error says so.
        /// </summary>
        private void CheckOrder(UnitLayer[]? order, int count)
        {
            var seen = new HashSet<UnitLayer>();
            bool isValid = order != null && order.Length == count;
            if (isValid)
            {
                foreach (var layer in order!)
                {
                    isValid &= Enum.IsDefined(typeof(UnitLayer), layer) && seen.Add(layer);
                }
            }

            if (!isValid)
            {
                Debug.LogError($"PresentationConfig.{nameof(PresentationConfig.LayerOrder)} must name every unit layer exactly once ({string.Join(", ", Enum.GetNames(typeof(UnitLayer)))}); units are drawn with their layers out of order.");
            }
        }
    }
}
