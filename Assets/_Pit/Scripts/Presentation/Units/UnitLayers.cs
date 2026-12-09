using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The gear a character view draws over its body: each main equipment slot's item on its own layer (main hand, off
    /// hand, helmet, armor, gloves, boots, cloak), with its look's worn clips; a one-handed weapon in the off hand with its
    /// look's off-hand clips; a cloak also on the second cloak layer with its look's over clips (no other item's over
    /// clips are drawn). An item without a look (no frames in those clips) is not drawn; one whose clips don't match the
    /// body's frame counts is not drawn either and logged once. Each item is checked once per layer and body look and remembered.
    /// Also sorts a view's layers by <see cref="PresentationConfig.LayerOrder"/>, one order whichever way the unit faces
    /// (units are drawn from the front only). The layers play the body's clip and frame (<see cref="UnitAnimator"/>).
    /// </summary>
    public sealed class UnitLayers
    {
        private readonly ContentAssetIndex _assets;
        private readonly PresentationConfig _config;
        private readonly WornGear _hidden = new WornGear(null, Color.white);
        private readonly Dictionary<(ContentId Item, UnitLayer Layer, BodyLook Body), WornGear> _gear = new Dictionary<(ContentId, UnitLayer, BodyLook), WornGear>();
        // What Apply shows on each layer, filled per call.
        private readonly WornGear[] _shown;

        public UnitLayers(ContentAssetIndex assets, PresentationConfig config)
        {
            _assets = assets;
            _config = config;
            int count = Enum.GetValues(typeof(UnitLayer)).Length;
            _shown = new WornGear[count];
            CheckOrder(config.LayerOrder, count);
        }

        /// <summary>How many times equipment was applied to a view: the sync re-reads it only when it can have changed.</summary>
        public int AppliedCount { get; private set; }

        /// <summary>How many layer sortings were written: only the ones that change (a pooled view taken again writes none).</summary>
        public int SortingWrites { get; private set; }

        /// <summary>
        /// Shows each main slot's item on its layer and hides the layers of empty slots and of items that can't be drawn.
        /// Call after the view's body look is applied.
        /// </summary>
        public void Apply(UnitView view, DynamicBuffer<EquipmentSlot> equipment)
        {
            AppliedCount++;
            Array.Fill(_shown, _hidden);
            var body = view.Look!;
            for (int i = 0; i < equipment.Length; i++)
            {
                var slot = equipment[i];
                if (!slot.IsEmpty && TryGetLayer(slot.Kind, out var layer))
                {
                    _shown[(int)layer] = Resolve(slot.ItemId, layer, body);
                    if (layer == UnitLayer.Cloak)
                    {
                        _shown[(int)UnitLayer.CloakOver] = Resolve(slot.ItemId, UnitLayer.CloakOver, body);
                    }
                }
            }

            for (int layer = 0; layer < _shown.Length; layer++)
            {
                if (layer != (int)UnitLayer.Body)
                {
                    Show(view, layer, _shown[layer]);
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
        /// Hides the off-hand layer (a shield or an off-hand weapon would stand upright over a fallen body). Goes through
        /// the same cache as <see cref="Apply"/>, so the fade skips the layer and a pooled view shows its off hand again.
        /// </summary>
        public void HideOffHand(UnitView view)
        {
            Show(view, (int)UnitLayer.OffHand, _hidden);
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

        /// <summary>Fades the shown gear layers to <paramref name="share"/> of their tints' alpha (a fading corpse).</summary>
        public void Fade(UnitView view, float share)
        {
            for (int layer = 0; layer < view.Renderers.Length; layer++)
            {
                if (view.LayerClips[layer] != null)
                {
                    var color = view.LayerTints[layer];
                    color.a *= share;
                    view.Renderers[layer].color = color;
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
            renderer.color = gear.Tint;
            renderer.enabled = isShown;
            if (!isShown)
            {
                renderer.sprite = null;
            }

            view.Frame = -1;
        }

        /// <summary>The clips and tint an item is drawn with on a layer over a body, checked once per item, layer and body look.</summary>
        private WornGear Resolve(ContentId itemId, UnitLayer layer, BodyLook body)
        {
            var key = (itemId, layer, body);
            if (_gear.TryGetValue(key, out var gear))
            {
                return gear;
            }

            gear = Check(itemId, layer, body);
            _gear.Add(key, gear);
            return gear;
        }

        private WornGear Check(ContentId itemId, UnitLayer layer, BodyLook body)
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

            var (clips, kind) = ClipsFor(look, layer, item.Equipment);
            if (clips == null || clips.IsEmpty)
            {
                return _hidden;
            }

            var misfits = clips.Misfits(body);
            if (misfits.Count > 0)
            {
                Debug.LogWarning($"Item '{item.name}' has {kind} clips ({string.Join(", ", misfits)}) that don't match the body's frame counts (or are incomplete); it is not drawn.");
                return _hidden;
            }

            return new WornGear(clips, look.Tint);
        }

        /// <summary>
        /// The clips of a look a layer draws, and their field's name: a one-handed weapon's off-hand clips in the off hand (a
        /// shield is worn there as in its own slot), a cloak's over clips on the second cloak layer, else the worn clips.
        /// </summary>
        private (GearClips? Clips, string Kind) ClipsFor(GearLook look, UnitLayer layer, EquipmentType type)
        {
            if (layer == UnitLayer.OffHand && type == EquipmentType.OneHandedWeapon)
            {
                return (look.OffHand, nameof(GearLook.OffHand));
            }

            return layer == UnitLayer.CloakOver ? (look.Over, nameof(GearLook.Over)) : (look.Worn, nameof(GearLook.Worn));
        }

        private bool TryGetLayer(EquipmentSlotKind kind, out UnitLayer layer)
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

        /// <summary>The clips and tint a gear layer shows; no clips: hidden.</summary>
        private readonly struct WornGear
        {
            public readonly GearClips? Clips;
            public readonly Color Tint;

            public WornGear(GearClips? clips, Color tint)
            {
                Clips = clips;
                Tint = tint;
            }
        }
    }
}
