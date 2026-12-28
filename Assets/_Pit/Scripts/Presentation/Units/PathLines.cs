using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Draws the path each shown character walks, in the watched location only: the selected character's
    /// (<see cref="PathDisplay.Selected"/>), every living character's (<see cref="PathDisplay.All"/>, the selected one in
    /// <see cref="PresentationConfig.PathSelectedColor"/>) or none. A path is the drawn feet, then the unit's waypoints, drawn
    /// as dashes with their shadows, counted from the goal backwards so they stand still while the unit walks, and a ring at
    /// the goal unless the goal is a partial leg's end or a chased unit. A character whose <see cref="MoveIntent"/> is disabled
    /// walks nowhere and gets neither: one held from its way (<see cref="PathState.IsHeld"/>: a swing, a stun, a push, a charge) keeps
    /// its path also when its order ended, or leads elsewhere by now, which shows no line either. One pooled mesh per drawn
    /// character, laid whole only when the waypoint count, the goal, the path search, the highlight or the ring changed; when
    /// only the feet moved a pixel, only the segment from the feet is laid again and uploaded. Its arrays only grow.
    /// Reads the world only: <see cref="UnitViews.Visible"/> (no query of its own) and each drawn character's waypoints,
    /// path state and move intent.
    /// </summary>
    public sealed class PathLines : IDisposable
    {
        private const string LineName = "Path";
        private const string RingName = "Ring";
        // The index buffer is fixed and valid by construction; the bounds are set from the path's points.
        private const MeshUpdateFlags UploadFlags = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds
            | MeshUpdateFlags.DontResetBoneBounds;

        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly UnitViews _units;
        private readonly Selection _selection;
        private readonly GameSettings _settings;
        private readonly IsoProjection _projection;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly ViewDestroyer _destroyer;
        private readonly EntityQuery _rulesQuery;
        private readonly ViewPool<PathLine> _pool;
        private readonly Dictionary<Entity, PathLine> _lines = new Dictionary<Entity, PathLine>();
        private readonly HashSet<Entity> _present = new HashSet<Entity>();
        private readonly List<Entity> _gone = new List<Entity>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.PathLines.Sync");
        // The pixels per unit of the art grid the dashes and the ring snap to.
        private readonly float _pixelsPerUnit;
        // The ring's half width and half height without its shadow row: the line stops outside this ellipse.
        private readonly Vector2 _ringRadii;
        private readonly Color32 _color;
        private readonly Color32 _selectedColor;
        private readonly Color32 _shadowColor;
        // Positions in stream 0, colors in stream 1, so a partial upload copies the arrays as they are.
        private readonly VertexAttributeDescriptor[] _layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 1),
        };
        // The path's points in the view root's space, feet first: reused, grows only.
        private Vector2[] _points = new Vector2[16];

        public PathLines(World world, WatchedLocation watched, UnitViews units, Selection selection, GameSettings settings, IsoProjection projection, PresentationScene scene, PresentationConfig config, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _units = units;
            _selection = selection;
            _settings = settings;
            _projection = projection;
            _scene = scene;
            _config = config;
            _destroyer = destroyer;
            // Owned by the world and disposed with it.
            _rulesQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<MovementRules>());
            _pool = new ViewPool<PathLine>(Create, destroyer);
            var ring = config.PathGoalSprite;
            _pixelsPerUnit = config.ArtPixelsPerUnit;
            var size = ring.bounds.size;
            _ringRadii = new Vector2(size.x / 2f, (size.y - config.PathShadowOffset) / 2f);
            _color = config.PathColor;
            _selectedColor = config.PathSelectedColor;
            _shadowColor = config.PathShadowColor;
        }

        /// <summary>The lines drawn now.</summary>
        public int Count => _lines.Count;

        /// <summary>How many times a line's mesh was built, whole or only its segment from the feet, for tests.</summary>
        public int Rebuilds { get; private set; }

        /// <summary>How many of <see cref="Rebuilds"/> laid the whole line, for tests.</summary>
        public int FullRebuilds { get; private set; }

        /// <summary>The line drawn for a character this frame, if it has one.</summary>
        public bool TryGet(Entity character, [MaybeNullWhen(false)] out PathLine line)
        {
            return _lines.TryGetValue(character, out line);
        }

        /// <summary>Call after <see cref="UnitViews.Sync"/> and <see cref="Selection.Sync"/> of the same frame.</summary>
        public void Sync()
        {
            using var marker = _syncMarker.Auto();
            SyncLines();
        }

        /// <summary>Destroys every line, drawn or pooled, and their meshes; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _lines.Clear();
            _pool.Dispose();
            foreach (var mesh in _meshes)
            {
                _destroyer.Destroy(mesh);
            }

            _meshes.Clear();
        }

        private void SyncLines()
        {
            if (!_watched.IsLocation || _settings.Paths == PathDisplay.Off || _watched.Changed)
            {
                // A line keeps positions local to the location it was drawn in.
                ReleaseAll();
                if (!_watched.IsLocation || _settings.Paths == PathDisplay.Off)
                {
                    return;
                }
            }

            _present.Clear();
            _rulesQuery.TryGetSingleton<MovementRules>(out var rules);
            float reach = rules.WaypointReachDistance;
            bool isAll = _settings.Paths == PathDisplay.All;
            var selected = _selection.Selected;
            var visible = _units.Visible;
            for (int i = 0; i < visible.Count; i++)
            {
                var unit = visible[i];
                if (!unit.IsCharacter || (!isAll && unit.Entity != selected) || !_entityManager.HasBuffer<PathWaypoint>(unit.Entity))
                {
                    continue;
                }

                var waypoints = _entityManager.GetBuffer<PathWaypoint>(unit.Entity, isReadOnly: true);
                if (waypoints.Length == 0
                    || (waypoints.Length == 1 && math.distance(unit.LocalPosition, waypoints[0].Position - _watched.Origin) <= reach))
                {
                    continue;
                }

                // The path of a held unit (PathState.IsHeld) outlives its order; every walking one has its intent enabled.
                if (!_entityManager.IsComponentEnabled<MoveIntent>(unit.Entity) || LeadsElsewhere(unit.Entity, rules.RetargetDistance))
                {
                    continue;
                }

                Draw(unit, waypoints, isAll && unit.Entity == selected, HasRing(unit.Entity));
            }

            ReleaseGone();
        }

        /// <summary>
        /// A held unit was sent somewhere else meanwhile: it searches the way there (MovementRules.RetargetDistance) once it is free,
        /// and what it still has is the old one.
        /// </summary>
        private bool LeadsElsewhere(Entity character, float retargetDistance)
        {
            if (!_entityManager.HasComponent<PathState>(character))
            {
                return false;
            }

            var path = _entityManager.GetComponentData<PathState>(character);
            return path.IsHeld && math.distance(_entityManager.GetComponentData<MoveIntent>(character).TargetPosition, path.PlannedTarget) > retargetDistance;
        }

        /// <summary>
        /// The goal is the walk's own end: not a partial leg's end (the target lies farther) and not a chased unit, whose
        /// moving position the last waypoint follows (a move with a stop distance is toward a unit).
        /// </summary>
        private bool HasRing(Entity character)
        {
            if (_entityManager.HasComponent<PathState>(character) && _entityManager.GetComponentData<PathState>(character).IsPartial)
            {
                return false;
            }

            return _entityManager.GetComponentData<MoveIntent>(character).StopDistance <= 0f;
        }

        private void Draw(in VisibleUnit unit, DynamicBuffer<PathWaypoint> waypoints, bool isHighlighted, bool hasRing)
        {
            _present.Add(unit.Entity);
            if (!_lines.TryGetValue(unit.Entity, out var line))
            {
                line = _pool.Get();
                line.Forget();
                _lines.Add(unit.Entity, line);
            }

            var feet = new int2((int)math.round(unit.Feet.x * _pixelsPerUnit), (int)math.round(unit.Feet.y * _pixelsPerUnit));
            var goal = waypoints[waypoints.Length - 1].Position;
            uint searchTick = _entityManager.HasComponent<PathState>(unit.Entity) ? _entityManager.GetComponentData<PathState>(unit.Entity).SearchTick : 0u;
            bool isSamePath = line.IsBuilt && line.WaypointCount == waypoints.Length && line.Goal.Equals(goal)
                && line.SearchTick == searchTick && line.HasRing == hasRing && line.IsHighlighted == isHighlighted;
            if (isSamePath && line.Feet.Equals(feet))
            {
                return;
            }

            bool isRingShown = line.IsBuilt && line.HasRing;
            bool isRingPlaced = isRingShown && line.Goal.Equals(goal);
            bool isRingTinted = isRingShown && line.IsHighlighted == isHighlighted;
            line.IsBuilt = true;
            line.Feet = feet;
            line.WaypointCount = waypoints.Length;
            line.Goal = goal;
            line.SearchTick = searchTick;
            line.HasRing = hasRing;
            line.IsHighlighted = isHighlighted;
            Rebuilds++;
            int pointCount = ReadPoints(unit.Feet, waypoints);
            Build(line, pointCount, isHighlighted ? _selectedColor : _color, hasRing, isTailOnly: isSamePath);
            var ring = line.Ring;
            if (isRingShown != hasRing)
            {
                ring.enabled = hasRing;
            }

            if (hasRing && !isRingPlaced)
            {
                ring.transform.localPosition = Snap(_points[pointCount - 1]);
            }

            if (hasRing && !isRingTinted)
            {
                ring.color = isHighlighted ? _config.PathSelectedColor : _config.PathColor;
            }
        }

        /// <summary>Fills <see cref="_points"/> with the feet and the waypoints in the view root's space; returns their count.</summary>
        private int ReadPoints(Vector2 feet, DynamicBuffer<PathWaypoint> waypoints)
        {
            int count = waypoints.Length + 1;
            if (_points.Length < count)
            {
                _points = new Vector2[Math.Max(count, _points.Length * 2)];
            }

            _points[0] = feet;
            for (int i = 0; i < waypoints.Length; i++)
            {
                _points[i + 1] = _projection.ToView(waypoints[i].Position - _watched.Origin);
            }

            return count;
        }

        /// <summary>
        /// Lays the dashes from the goal back toward the feet: dash k covers [k·period, k·period + dash] of the way from the
        /// goal, cut where the path turns (a piece per segment), kept outside the ring and short of the feet's clearance.
        /// Each piece is its shadow quad, then its own. With <paramref name="isTailOnly"/> (only the feet moved) the quads of
        /// the waypoints' own segments stay as the last full build laid them and only the segment from the feet is laid
        /// again, when that build reached it and the feet's clearance still ends inside it.
        /// </summary>
        private void Build(PathLine line, int pointCount, Color32 color, bool hasRing, bool isTailOnly)
        {
            float total = 0f;
            for (int i = 1; i < pointCount; i++)
            {
                total += Vector2.Distance(_points[i - 1], _points[i]);
            }

            float period = _config.PathDashLength + _config.PathGapLength;
            float start = hasRing ? RingClearance(pointCount) : 0f;
            float end = total - _config.PathFeetClear;
            line.Reserve(period > 0f ? 2 * ((int)(total / period) + pointCount + 1) : 1);
            int quads = 0;
            float fromGoal = 0f;
            int segment = pointCount - 1;
            if (isTailOnly && line.TailQuad >= 0 && end >= line.TailFrom)
            {
                quads = line.TailQuad;
                fromGoal = line.TailFrom;
                segment = 1;
            }
            else
            {
                FullRebuilds++;
                line.TailQuad = -1;
            }

            int firstChanged = quads;
            for (int i = segment; period > 0f && i > 0 && fromGoal < end; i--)
            {
                if (i == 1)
                {
                    line.TailQuad = quads;
                    line.TailFrom = fromGoal;
                }

                var near = _points[i];
                var far = _points[i - 1];
                float length = Vector2.Distance(near, far);
                float segmentEnd = math.min(fromGoal + length, end);
                float from = math.max(fromGoal, start);
                for (int dash = (int)(from / period); dash * period < segmentEnd; dash++)
                {
                    float pieceStart = math.max(dash * period, from);
                    float pieceEnd = math.min(dash * period + _config.PathDashLength, segmentEnd);
                    if (pieceEnd <= pieceStart)
                    {
                        continue;
                    }

                    var a = Snap(Vector2.Lerp(near, far, (pieceStart - fromGoal) / length));
                    var b = Snap(Vector2.Lerp(near, far, (pieceEnd - fromGoal) / length));
                    if (a == b)
                    {
                        continue;
                    }

                    quads = AddPiece(line, quads, a, b, color);
                }

                fromGoal += length;
            }

            line.VertexCount = quads * 4;
            Upload(line, firstChanged, quads, pointCount);
        }

        /// <summary>
        /// Sends the quads from <paramref name="firstChanged"/> on to the mesh and draws the first <paramref name="quads"/>.
        /// The buffers are sized to the line's capacity (and the fixed index buffer filled) only when it grew; the bounds are
        /// the path's points, widened by the line and its shadow.
        /// </summary>
        private void Upload(PathLine line, int firstChanged, int quads, int pointCount)
        {
            var mesh = line.Mesh;
            if (line.MeshCapacity != line.Capacity)
            {
                line.MeshCapacity = line.Capacity;
                mesh.SetVertexBufferParams(line.Capacity * 4, _layout);
                mesh.SetIndexBufferParams(line.Capacity * 6, IndexFormat.UInt32);
                mesh.SetIndexBufferData(line.Indices, 0, 0, line.Capacity * 6, UploadFlags);
                firstChanged = 0;
            }

            int first = firstChanged * 4;
            int count = line.VertexCount - first;
            if (count > 0)
            {
                mesh.SetVertexBufferData(line.Vertices, first, first, count, 0, UploadFlags);
                mesh.SetVertexBufferData(line.Colors, first, first, count, 1, UploadFlags);
            }

            mesh.SetSubMesh(0, new SubMeshDescriptor(0, quads * 6), UploadFlags);
            var min = _points[0];
            var max = _points[0];
            for (int i = 1; i < pointCount; i++)
            {
                min = Vector2.Min(min, _points[i]);
                max = Vector2.Max(max, _points[i]);
            }

            float margin = _config.PathThickness + _config.PathShadowOffset;
            var bounds = new Bounds();
            bounds.SetMinMax(new Vector3(min.x - margin, min.y - margin, 0f), new Vector3(max.x + margin, max.y + margin, 0f));
            mesh.bounds = bounds;
        }

        /// <summary>
        /// How far from the goal the line starts with the ring shown: the ring's edge along the last segment, plus the
        /// clearance. The ring is an ellipse of <see cref="_ringRadii"/>.
        /// </summary>
        private float RingClearance(int pointCount)
        {
            var direction = _points[pointCount - 2] - _points[pointCount - 1];
            if (direction == Vector2.zero)
            {
                return _config.PathGoalClear;
            }

            direction.Normalize();
            float x = direction.x / _ringRadii.x;
            float y = direction.y / _ringRadii.y;
            return 1f / math.sqrt(x * x + y * y) + _config.PathGoalClear;
        }

        /// <summary>
        /// Adds the piece from <paramref name="a"/> to <paramref name="b"/>: its shadow, then itself, each a quad as thick as
        /// <see cref="PresentationConfig.PathThickness"/> across the screen axis nearer its normal (a pixel-art line's
        /// thickness). Returns the quad count after it.
        /// </summary>
        private int AddPiece(PathLine line, int quads, Vector2 a, Vector2 b, Color32 color)
        {
            var delta = b - a;
            float half = _config.PathThickness / 2f;
            var across = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y) ? new Vector2(0f, half) : new Vector2(half, 0f);
            var shadow = new Vector2(0f, -_config.PathShadowOffset);
            quads = AddQuad(line, quads, a + shadow, b + shadow, across, _shadowColor);
            return AddQuad(line, quads, a, b, across, color);
        }

        private int AddQuad(PathLine line, int quad, Vector2 a, Vector2 b, Vector2 across, Color32 color)
        {
            var vertices = line.Vertices;
            var colors = line.Colors;
            int vertex = quad * 4;
            vertices[vertex] = a - across;
            vertices[vertex + 1] = b - across;
            vertices[vertex + 2] = b + across;
            vertices[vertex + 3] = a + across;
            for (int i = 0; i < 4; i++)
            {
                colors[vertex + i] = color;
            }

            return quad + 1;
        }

        /// <summary>The nearest corner of the art grid.</summary>
        private Vector2 Snap(Vector2 point)
        {
            return new Vector2(Mathf.Round(point.x * _pixelsPerUnit) / _pixelsPerUnit, Mathf.Round(point.y * _pixelsPerUnit) / _pixelsPerUnit);
        }

        /// <summary>A line on the ground layer at the view root's origin, with its ring as a child; both at PathOrder.</summary>
        private PathLine Create()
        {
            var root = new GameObject(LineName);
            root.transform.SetParent(_scene.ViewRoot, false);
            var mesh = new Mesh { name = LineName };
            mesh.MarkDynamic();
            mesh.subMeshCount = 1;
            _meshes.Add(mesh);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _config.MarkLineMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingLayerName = _config.GroundLayer;
            renderer.sortingOrder = _config.PathOrder;
            var ring = new GameObject(RingName).AddComponent<SpriteRenderer>();
            ring.transform.SetParent(root.transform, false);
            ring.sprite = _config.PathGoalSprite;
            ring.sharedMaterial = _config.MarkMaterial;
            ring.sortingLayerName = _config.GroundLayer;
            ring.sortingOrder = _config.PathOrder;
            ring.enabled = false;
            return new PathLine(root, mesh, renderer, ring);
        }

        private void ReleaseAll()
        {
            foreach (var line in _lines.Values)
            {
                _pool.Release(line);
            }

            _lines.Clear();
        }

        private void ReleaseGone()
        {
            _gone.Clear();
            foreach (var entity in _lines.Keys)
            {
                if (!_present.Contains(entity))
                {
                    _gone.Add(entity);
                }
            }

            foreach (var entity in _gone)
            {
                _pool.Release(_lines[entity]);
                _lines.Remove(entity);
            }
        }
    }
}
