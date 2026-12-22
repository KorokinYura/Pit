using System;
using System.Collections.Generic;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.PixelFont;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;

namespace Pit.Presentation.Loot
{
    /// <summary>
    /// While the field shows its details (<see cref="FieldDetails"/>), names the ground items on screen: a pooled label over
    /// each, the item's name (and "x3" for a stack) in its rarity's color on a dark plate. At most
    /// <see cref="PresentationConfig.LootLabelMax"/> are shown, those nearest to the middle of the screen. Labels that would
    /// cover each other stack upward: they are placed from the lowest item up, each at its item or on top of what is in its
    /// way, so the stack depends on the items and the zoom, not on where the camera stands. As the damage numbers', their
    /// font pixels are whole screen pixels at every zoom (<see cref="ScreenPixels"/>). The labels are laid out again only
    /// when the loot, a count, the camera or the switch changed; a text is written only for another item or count, a place
    /// only when it differs. A stack partly picked up changes its count in place, so the counts are compared every frame the
    /// labels are shown.
    /// Reads the world only through read-only queries.
    /// </summary>
    public sealed class LootLabels : IDisposable
    {
        // The watched index before the first read.
        private const int NotRead = int.MinValue;

        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly FieldDetails _details;
        private readonly IsoProjection _projection;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly ContentAssetIndex _assets;
        private readonly IItemNameColors _colors;
        private readonly EntityQuery _query;
        private readonly LootLabelFactory _factory;
        private readonly EntityViewSet<LootLabelView> _views;
        // The watched location's ground items, in the query's order.
        private readonly List<LabelledItem> _items = new List<LabelledItem>();
        // The items to name, nearest to the middle of the screen first, then sorted from the lowest up.
        private readonly List<NearItem> _nearest = new List<NearItem>();
        // Kept: a method group given to Sort would allocate a delegate each time.
        private readonly Comparison<NearItem> _fromLowest;
        private readonly List<LootLabelView> _placed = new List<LootLabelView>();
        private int _readIndex = NotRead;
        private int _readVersion;
        // What the labels were last laid out for.
        private bool _isShown;
        private Vector3 _middle;
        private float _zoom;
        private Vector2Int _screenSize;

        public LootLabels(World world, WatchedLocation watched, FieldDetails details, IsoProjection projection, PresentationScene scene, PresentationConfig config, ContentAssetIndex assets, IItemNameColors colors, LootLabelFactory factory, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _details = details;
            _projection = projection;
            _scene = scene;
            _config = config;
            _assets = assets;
            _colors = colors;
            _factory = factory;
            _fromLowest = CompareFromLowest;
            // Owned by the world and disposed with it.
            _query = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<GroundItem>(),
                ComponentType.ReadOnly<LocalTransform>(),
                ComponentType.ReadOnly<LocationId>());
            _views = new EntityViewSet<LootLabelView>(_query, factory.Create, destroyer);
        }

        /// <summary>The names on screen now.</summary>
        public int Count => _views.Count;

        /// <summary>How many syncs laid the names out; one with nothing changed doesn't (for tests).</summary>
        public int Layouts { get; private set; }

        /// <summary>How many times a name was moved, for tests; production code never reads it.</summary>
        public int PositionWrites { get; private set; }

        /// <summary>Call after <see cref="WatchedLocation.Refresh"/> and <see cref="FieldDetails.Sync"/> of the same frame.</summary>
        public void Sync()
        {
            if (!_details.IsShown || !_watched.IsLocation)
            {
                Hide();
                return;
            }

            // Both, so each notes what this frame looks like.
            bool isLootChanged = ReadLoot();
            bool isCameraMoved = ReadCamera();
            if (_isShown && !isLootChanged && !isCameraMoved)
            {
                return;
            }

            _isShown = true;
            LayOut();
        }

        /// <summary>Destroys every label; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _views.Dispose();
        }

        private void Hide()
        {
            if (!_isShown)
            {
                return;
            }

            _isShown = false;
            _views.BeginFrame();
            _views.EndFrame();
        }

        /// <summary>Whether the watched location, the set of its ground items or a count changed since the last read.</summary>
        private bool ReadLoot()
        {
            int version = _entityManager.GetComponentOrderVersion<GroundItem>();
            if (_watched.Index == _readIndex && version == _readVersion)
            {
                return ReadCounts();
            }

            _views.SelectLocation(_watched.Index);
            _items.Clear();
            using var entities = _query.ToEntityArray(Allocator.Temp);
            using var items = _query.ToComponentDataArray<GroundItem>(Allocator.Temp);
            using var transforms = _query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                _items.Add(new LabelledItem(entities[i], items[i].ItemId, items[i].Count, _projection.ToView(transforms[i].Position.xy - _watched.Origin)));
            }

            _readIndex = _watched.Index;
            _readVersion = version;
            return true;
        }

        /// <summary>The same items as last read, so in the same order: only their counts can differ.</summary>
        private bool ReadCounts()
        {
            if (_items.Count == 0)
            {
                return false;
            }

            bool isChanged = false;
            using var items = _query.ToComponentDataArray<GroundItem>(Allocator.Temp);
            for (int i = 0; i < items.Length; i++)
            {
                var item = _items[i];
                if (item.Count != items[i].Count)
                {
                    _items[i] = new LabelledItem(item.Entity, item.ItemId, items[i].Count, item.Place);
                    isChanged = true;
                }
            }

            return isChanged;
        }

        private bool ReadCamera()
        {
            var camera = _scene.Camera;
            var middle = camera.transform.position - _scene.ViewRoot.position;
            var screenSize = new Vector2Int(camera.pixelWidth, camera.pixelHeight);
            if (middle == _middle && camera.orthographicSize == _zoom && screenSize == _screenSize)
            {
                return false;
            }

            _middle = middle;
            _zoom = camera.orthographicSize;
            _screenSize = screenSize;
            return true;
        }

        private void LayOut()
        {
            Layouts++;
            FindNearest();
            _nearest.Sort(_fromLowest);
            _placed.Clear();
            _views.BeginFrame();
            float tile = _scene.Grid.cellSize.x;
            var screen = new ScreenPixels(_scene.Camera, _scene.ViewRoot);
            var face = _config.NumberFont.faceInfo;
            // A font pixel's size in the view root's space: whole screen pixels.
            float fontPixel = screen.Length(screen.PerFontPixel(_config.LootLabelSize * tile, face.pointSize));
            float height = (_factory.PlateHeight + _config.LootLabelSpacing) * fontPixel;
            foreach (var near in _nearest)
            {
                var item = _items[near.Index];
                var view = _views.Get(item.Entity, out _);
                // Before the text is written, which builds its mesh.
                view.Text.Resize(fontPixel * face.pointSize);
                Write(view, item);
                view.Place = FindFreePlace(new Vector2(item.Place.x, item.Place.y + _config.LootLabelOffset * tile), view.Width, height, fontPixel);
                view.Top = view.Place.y + height;
                Move(view, screen.Settle(view.Place));
                _placed.Add(view);
            }

            _views.EndFrame();
        }

        /// <summary>Fills <see cref="_nearest"/>: the items on screen, at most the config's count, nearest to its middle first.</summary>
        private void FindNearest()
        {
            _nearest.Clear();
            float halfHeight = _zoom;
            float halfWidth = _zoom * _scene.Camera.aspect;
            int max = _config.LootLabelMax;
            for (int i = 0; i < _items.Count; i++)
            {
                var offset = _items[i].Place - _middle;
                if (Mathf.Abs(offset.x) > halfWidth || Mathf.Abs(offset.y) > halfHeight)
                {
                    continue;
                }

                float distance = offset.x * offset.x + offset.y * offset.y;
                if (_nearest.Count == max)
                {
                    if (max == 0 || distance >= _nearest[max - 1].Distance)
                    {
                        continue;
                    }

                    _nearest.RemoveAt(max - 1);
                }

                int at = _nearest.Count;
                while (at > 0 && _nearest[at - 1].Distance > distance)
                {
                    at--;
                }

                _nearest.Insert(at, new NearItem(i, distance));
            }
        }

        /// <summary>The place wanted, or on top of the labels in its way; a step up never comes back under one, so it ends.</summary>
        private Vector2 FindFreePlace(Vector2 place, float width, float height, float fontPixel)
        {
            bool isBlocked = true;
            while (isBlocked)
            {
                isBlocked = false;
                foreach (var other in _placed)
                {
                    float reach = ((width + other.Width) * 0.5f + _config.LootLabelSpacing) * fontPixel;
                    // The stored top, not the sum again: a sum compared at a higher precision than it was stored at could
                    // stay above the place taken from it, and the loop would never end.
                    if (Mathf.Abs(place.x - other.Place.x) < reach && place.y < other.Top && other.Place.y < place.y + height)
                    {
                        place.y = other.Top;
                        isBlocked = true;
                    }
                }
            }

            return place;
        }

        /// <summary>Only for another item or count: the text is a new string, laid out here once.</summary>
        private void Write(LootLabelView view, LabelledItem item)
        {
            if (view.ItemId == item.ItemId && view.Count == item.Count)
            {
                return;
            }

            view.ItemId = item.ItemId;
            view.Count = item.Count;
            string name = _assets.ItemName(item.ItemId);
            var color = _colors.NameColorOf(_assets.TryGetItem(item.ItemId, out var asset) ? asset.Rarity : ItemRarity.Common);
            _factory.Write(view, item.Count > 1 ? $"{name} x{item.Count}" : name, color);
        }

        private void Move(LootLabelView view, Vector3 position)
        {
            if (view.Position.Equals(position))
            {
                return;
            }

            view.Position = position;
            view.Root.transform.localPosition = position;
            PositionWrites++;
        }

        /// <summary>From the lowest item on screen up, then from the left; two in one place in an order that stays.</summary>
        private int CompareFromLowest(NearItem a, NearItem b)
        {
            var first = _items[a.Index];
            var second = _items[b.Index];
            int order = first.Place.y.CompareTo(second.Place.y);
            order = order != 0 ? order : first.Place.x.CompareTo(second.Place.x);
            return order != 0 ? order : first.Entity.CompareTo(second.Entity);
        }

        private readonly struct LabelledItem
        {
            public LabelledItem(Entity entity, ContentId itemId, int count, Vector3 place)
            {
                Entity = entity;
                ItemId = itemId;
                Count = count;
                Place = place;
            }

            public Entity Entity { get; }

            public ContentId ItemId { get; }

            public int Count { get; }

            /// <summary>Where it lies, in the view root's space.</summary>
            public Vector3 Place { get; }
        }

        private readonly struct NearItem
        {
            public NearItem(int index, float distance)
            {
                Index = index;
                Distance = distance;
            }

            /// <summary>Its index into the items read.</summary>
            public int Index { get; }

            /// <summary>Squared, from the middle of the screen.</summary>
            public float Distance { get; }
        }
    }
}
