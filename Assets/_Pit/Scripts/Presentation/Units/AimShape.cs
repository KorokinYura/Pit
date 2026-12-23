using System;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Sim.Combat;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Draws where the skill the player aims would go (<see cref="AimedPlaceReader"/>), flat on the ground under the loot and
    /// the units: a thin ring as far as the skill reaches and the ground it would hit, a circle or a cone, filled, with an
    /// edge; in <see cref="PresentationConfig.AimBlockedColor"/> when a wall is in the way. Of a skill aimed at a unit only the
    /// ring, once it has been aimed for <see cref="PresentationConfig.AimRingDelay"/>. One mesh of a fixed number of vertices, laid again only when the place changed.
    /// </summary>
    public sealed class AimShape : IDisposable
    {
        private const string ShapeName = "AimShape";
        // The index buffer is fixed and valid by construction; the bounds are set from the vertices.
        private const MeshUpdateFlags UploadFlags = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds
            | MeshUpdateFlags.DontResetBoneBounds;

        private readonly Aiming _aiming;
        private readonly AimedPlaceReader _reader;
        private readonly IsoProjection _projection;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly ViewDestroyer _destroyer;
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.AimShape.Sync");
        // The points of a circle and of the shape's outline.
        private readonly int _segments;
        // The first vertex of the fill, its hub, and of the edge; the range's ring comes first.
        private readonly int _fillStart;
        private readonly int _edgeStart;
        private readonly Vector3[] _vertices;
        private readonly Color32[] _colors;
        private readonly VertexAttributeDescriptor[] _layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 1),
        };
        private GameObject? _root;
        private Mesh? _mesh;
        // The aiming at a unit that is timed (Aiming.Count), and the first frame that saw it; 0 for none.
        private int _timed;
        private float _timedSince;
        // What the mesh was last laid from; nothing before the first time.
        private AimedPlace? _laid;

        public AimShape(Aiming aiming, AimedPlaceReader reader, IsoProjection projection, PresentationScene scene, PresentationConfig config, ViewDestroyer destroyer)
        {
            _aiming = aiming;
            _reader = reader;
            _projection = projection;
            _scene = scene;
            _config = config;
            _destroyer = destroyer;
            _segments = config.AimSegments;
            _fillStart = 2 * _segments;
            _edgeStart = _fillStart + 1 + _segments;
            _vertices = new Vector3[_edgeStart + (2 * _segments)];
            _colors = new Color32[_vertices.Length];
        }

        public bool IsShown => _root != null && _root.activeSelf;

        /// <summary>The drawn mesh, in the view root's space; null before the first aiming.</summary>
        public Mesh? Mesh => _mesh;

        /// <summary>How many times the mesh was laid, for tests.</summary>
        public int Rebuilds { get; private set; }

        /// <summary>Call after <see cref="UnitViews.Sync"/> and <see cref="Aiming.Sync"/> of the same frame.</summary>
        /// <param name="unscaledNow">Real time: the ring waits as long at any game speed.</param>
        public void Sync(float unscaledNow)
        {
            using var marker = _syncMarker.Auto();
            if (IsTooSoon(unscaledNow) || !_reader.TryRead(out var place))
            {
                Show(false);
                return;
            }

            if (_mesh == null)
            {
                _mesh = Create();
            }

            if (_laid is not { } laid || !laid.Equals(place))
            {
                _laid = place;
                Lay(place, _mesh);
            }

            Show(true);
        }

        /// <summary>Whether a unit is aimed at and hasn't been for long enough to show the ring.</summary>
        private bool IsTooSoon(float unscaledNow)
        {
            if (!_aiming.IsOn || _aiming.Kind != AimKind.Unit)
            {
                return false;
            }

            if (_timed != _aiming.Count)
            {
                _timed = _aiming.Count;
                _timedSince = unscaledNow;
            }

            return unscaledNow - _timedSince < _config.AimRingDelay;
        }

        /// <summary>Destroys the shape and its mesh; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            if (_root != null)
            {
                _destroyer.Destroy(_root);
            }

            if (_mesh != null)
            {
                _destroyer.Destroy(_mesh);
            }
        }

        private void Show(bool isShown)
        {
            if (_root != null && _root.activeSelf != isShown)
            {
                _root.SetActive(isShown);
            }
        }

        private void Lay(in AimedPlace place, Mesh mesh)
        {
            Rebuilds++;
            var axes = _projection.Axes();
            LayRange(place, axes);
            if (place.IsCone)
            {
                LayCone(place, axes);
            }
            else
            {
                LayCircle(place, axes);
            }

            LayColors(place.IsBlocked);
            mesh.SetVertexBufferData(_vertices, 0, 0, _vertices.Length, 0, UploadFlags);
            mesh.SetVertexBufferData(_colors, 0, 0, _colors.Length, 1, UploadFlags);
            mesh.bounds = BoundsOfVertices();
        }

        /// <summary>The ring at the range, its width inward.</summary>
        private void LayRange(in AimedPlace place, in ViewAxes axes)
        {
            float inner = math.max(0f, place.Range - _config.AimRangeWidth);
            for (int i = 0; i < _segments; i++)
            {
                var way = WayOf(i * 2f * math.PI / _segments);
                _vertices[2 * i] = axes.PlaceOf(place.User + (way * place.Range));
                _vertices[(2 * i) + 1] = axes.PlaceOf(place.User + (way * inner));
            }
        }

        private void LayCircle(in AimedPlace place, in ViewAxes axes)
        {
            float inner = math.max(0f, place.Radius - _config.AimEdgeWidth);
            _vertices[_fillStart] = axes.PlaceOf(place.Center);
            for (int i = 0; i < _segments; i++)
            {
                var way = WayOf(i * 2f * math.PI / _segments);
                LayOutline(i, axes.PlaceOf(place.Center + (way * place.Radius)), axes.PlaceOf(place.Center + (way * inner)));
            }
        }

        /// <summary>
        /// The tip, then the arc from one side to the other. The edge's inner side is a smaller cone as far from every side as
        /// the edge is wide, at most the middle of the circle that fits in the cone, where nothing is left inside.
        /// </summary>
        private void LayCone(in AimedPlace place, in ViewAxes axes)
        {
            float sin = math.sin(place.HalfAngle);
            float width = math.min(_config.AimEdgeWidth, place.Radius * sin / (1f + sin));
            float innerRadius = place.Radius - width;
            float innerHalf = place.HalfAngle - math.asin(math.min(1f, width / innerRadius));
            float forward = math.atan2(place.Direction.y, place.Direction.x);
            var innerTip = axes.PlaceOf(place.Center + (place.Direction * (width / sin)));
            _vertices[_fillStart] = innerTip;
            LayOutline(0, axes.PlaceOf(place.Center), innerTip);
            for (int i = 1; i < _segments; i++)
            {
                // From -1 at one side to 1 at the other.
                float turn = (2f * (i - 1) / (_segments - 2)) - 1f;
                var outer = place.Center + (WayOf(forward + (turn * place.HalfAngle)) * place.Radius);
                var inner = place.Center + (WayOf(forward + (turn * innerHalf)) * innerRadius);
                LayOutline(i, axes.PlaceOf(outer), axes.PlaceOf(inner));
            }
        }

        /// <summary>A point of the shape's outline: the edge from it to <paramref name="inner"/>, and the fill inside that.</summary>
        private void LayOutline(int point, Vector3 outer, Vector3 inner)
        {
            _vertices[_fillStart + 1 + point] = inner;
            _vertices[_edgeStart + (2 * point)] = outer;
            _vertices[_edgeStart + (2 * point) + 1] = inner;
        }

        private float2 WayOf(float angle)
        {
            math.sincos(angle, out float sin, out float cos);
            return new float2(cos, sin);
        }

        /// <summary>A blocked shape keeps the fill's transparency.</summary>
        private void LayColors(bool isBlocked)
        {
            var fill = _config.AimFillColor;
            var edge = _config.AimEdgeColor;
            if (isBlocked)
            {
                edge = _config.AimBlockedColor;
                fill = new Color(edge.r, edge.g, edge.b, fill.a);
            }

            Array.Fill(_colors, (Color32)_config.AimRangeColor, 0, _fillStart);
            Array.Fill(_colors, (Color32)fill, _fillStart, _edgeStart - _fillStart);
            Array.Fill(_colors, (Color32)edge, _edgeStart, _colors.Length - _edgeStart);
        }

        private Bounds BoundsOfVertices()
        {
            var min = _vertices[0];
            var max = _vertices[0];
            for (int i = 1; i < _vertices.Length; i++)
            {
                min = Vector3.Min(min, _vertices[i]);
                max = Vector3.Max(max, _vertices[i]);
            }

            var bounds = default(Bounds);
            bounds.SetMinMax(min, max);
            return bounds;
        }

        /// <summary>The shape's object at the view root's origin on the ground layer, with a mesh of the fixed size.</summary>
        private Mesh Create()
        {
            _root = new GameObject(ShapeName);
            _root.transform.SetParent(_scene.ViewRoot, false);
            var mesh = new Mesh { name = ShapeName };
            mesh.MarkDynamic();
            mesh.subMeshCount = 1;
            var indices = Indices();
            mesh.SetVertexBufferParams(_vertices.Length, _layout);
            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length, UploadFlags);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length), UploadFlags);
            _root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = _root.AddComponent<MeshRenderer>();
            // The path lines' material: unlit, in the vertices' colors.
            renderer.sharedMaterial = _config.PathMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingLayerName = _config.GroundLayer;
            renderer.sortingOrder = _config.AimOrder;
            return mesh;
        }

        /// <summary>The range's ring, then the fill, then the edge over it.</summary>
        private int[] Indices()
        {
            var indices = new int[15 * _segments];
            int next = AddStrip(indices, 0, 0);
            for (int i = 0; i < _segments; i++)
            {
                indices[next++] = _fillStart;
                indices[next++] = _fillStart + 1 + ((i + 1) % _segments);
                indices[next++] = _fillStart + 1 + i;
            }

            AddStrip(indices, next, _edgeStart);
            return indices;
        }

        /// <summary>A closed strip of pairs of an outer and an inner vertex; returns the next free index.</summary>
        private int AddStrip(int[] indices, int next, int start)
        {
            for (int i = 0; i < _segments; i++)
            {
                int pair = start + (2 * i);
                int following = start + (2 * ((i + 1) % _segments));
                indices[next++] = pair;
                indices[next++] = pair + 1;
                indices[next++] = following;
                indices[next++] = following;
                indices[next++] = pair + 1;
                indices[next++] = following + 1;
            }

            return next;
        }
    }
}
