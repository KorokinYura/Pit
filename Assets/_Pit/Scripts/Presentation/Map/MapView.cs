using System;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Draws the watched location's painted map, or in the hub view the hub's (the village): an instance of its
    /// <see cref="LocationAsset.Map"/> prefab under the scene's map root, so the map's cells are the scene grid's. Replaced
    /// only when the watched location changes (to or from the hub view included); a location without a map asset draws
    /// nothing, with a warning naming it (once per change). What lies past the map is drawn onto the same instance
    /// (<see cref="MapSurroundings"/>). After drawing, the drawn map's Walls props are read once into
    /// the shared <see cref="PropIndex"/> (in the view root's space), which the fade, the hover and the pointer read.
    /// The drawn instance's Zones tilemap renderer is disabled, so spawn zones are never drawn in play, and its blending ground
    /// tiles (those with a blend set, see maps.md) blend into the grass (<see cref="GroundBlend"/>, built once per drawn map, its runtime tiles destroyed with the map).
    /// Its Walls and Decor are drawn with the <see cref="Wind"/>'s material, so their plants sway; Decor's short tufts of grass are
    /// drawn together, in one mesh (<see cref="TuftMesh"/>), its tall grass and wheat in strips (<see cref="MeadowStrips"/>).
    /// Without the content singleton the watched location freezes and the map stays as drawn. While <see cref="SwitchFade"/> still
    /// shows the last place's picture, the last map goes at once and the new one waits (<see cref="IsAwaited"/>).
    /// </summary>
    public sealed class MapView : IDisposable
    {
        private readonly WatchedLocation _watched;
        private readonly PresentationScene _scene;
        private readonly ContentAssetIndex _assets;
        private readonly ViewDestroyer _destroyer;
        private readonly MapSurroundings _surroundings;
        private readonly GroundBlend _blend;
        private readonly TuftMesh _tufts;
        private readonly MeadowStrips _meadows;
        private readonly PropIndex _props;
        private readonly Wind _wind;
        private readonly EntityQuery _contentQuery;

        public MapView(World world, WatchedLocation watched, PresentationScene scene, ContentAssetIndex assets, ViewDestroyer destroyer, MapSurroundings surroundings, GroundBlend blend, TuftMesh tufts, MeadowStrips meadows, PropIndex props, Wind wind)
        {
            _watched = watched;
            _scene = scene;
            _assets = assets;
            _destroyer = destroyer;
            _surroundings = surroundings;
            _blend = blend;
            _tufts = tufts;
            _meadows = meadows;
            _props = props;
            _wind = wind;
            // Owned by the world and disposed with it.
            _contentQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        /// <summary>The drawn map; null when none is drawn.</summary>
        public LocationMap? Instance { get; private set; }

        /// <summary>The watched place's map is still to be drawn: none is there, though the place may have one.</summary>
        public bool IsAwaited { get; private set; }

        /// <param name="isHeld">Not to draw a new map in this frame (<see cref="SwitchFade.HoldsMap"/>); the first call without it draws it.</param>
        public void Sync(bool isHeld = false)
        {
            if (_watched.Changed)
            {
                Clear();
                IsAwaited = true;
            }

            if (!IsAwaited || isHeld)
            {
                return;
            }

            IsAwaited = false;
            if ((!_watched.IsLocation && !_watched.IsHub) || !_contentQuery.TryGetSingleton<ContentDatabase>(out var content))
            {
                return;
            }

            ref var location = ref content.Blob.Value.Locations[_watched.ContentIndex];
            if (_assets.TryGetLocation(location.Id, out var asset) && asset.Map != null)
            {
                Instance = Object.Instantiate(asset.Map, _scene.MapRoot, false);
                HideZones(Instance);
                Sway(Instance.Walls);
                Sway(Instance.Decor);
                // Before the surroundings: the tufts lie under the shade past the outline, which darkens them already, so they must not get Decor's tint too.
                _tufts.Draw(Instance);
                // Before the blend, so the ground past the map blends into the map's.
                _surroundings.Draw(Instance, asset);
                // After the surroundings, whose tint on Decor the clumps take over; before the blend, which blends the soil of what is sown.
                _meadows.Draw(Instance);
                _blend.Draw(Instance);
                var walls = Instance.Walls;
                _props.Build(walls, _scene.ViewRoot.worldToLocalMatrix * walls.transform.localToWorldMatrix);
            }
            else
            {
                Debug.LogWarning($"Location '{location.Key}' has no map to draw: no location asset with a Map in the content catalog.");
            }
        }

        /// <summary>Destroys the drawn map; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            Clear();
        }

        /// <summary>Zones are painted for the bake and shown while painting the prefab; play never draws them.</summary>
        private void HideZones(LocationMap map)
        {
            if (map.Zones != null && map.Zones.TryGetComponent<TilemapRenderer>(out var zones))
            {
                zones.enabled = false;
            }
        }

        /// <summary>The drawn copy only: the prefab keeps the material it is painted with. The plants past the map stand on it too.</summary>
        private void Sway(Tilemap tilemap)
        {
            if (tilemap.TryGetComponent<TilemapRenderer>(out var renderer))
            {
                renderer.sharedMaterial = _wind.PlantMaterial;
            }
        }

        private void Clear()
        {
            // Unity's null check: the map may have gone with its scene already.
            _destroyer.Destroy(Instance != null ? Instance.gameObject : null);
            Instance = null;
            _surroundings.Clear();
            _blend.Clear();
            _tufts.Clear();
            _meadows.Clear();
            _props.Clear();
        }
    }
}
