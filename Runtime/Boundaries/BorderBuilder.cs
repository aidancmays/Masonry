using System;
using System.Collections.Generic;
using UnityEngine;

namespace Masonry
{
    /// <summary>
    /// Changes a game makes to a level's generated borders after it is built: a different style where two pieces meet
    /// (a fence between two areas of open ground that are locked apart, say), and what each socket leaves in the
    /// border (a door, or no gap at all).
    /// </summary>
    public sealed class BorderOverrides
    {
        /// <summary>
        /// Final style between two pieces (b null = the edge of the layout), given the Piece Set's rule. Null = keep the
        /// rule's style.
        /// </summary>
        public Func<Piece, Piece, BoundaryStyle, BoundaryStyle> style;

        /// <summary>What a socket leaves in the border. Null result = the default (joined: a gap, else none).</summary>
        public Func<Socket, OpeningKind?> opening;

        /// <summary>
        /// More gaps where no socket is (world positions on a grid edge): a way punched through a wall between two
        /// pieces. Each opens the edge it sits on like a socket would.
        /// </summary>
        public List<(Vector3 position, OpeningKind kind)> extraOpenings;
    }

    /// <summary>
    /// Draws a level's generated borders: every bordered grid edge gets its style's segments with gaps where paths
    /// cross, and every grid corner the right post (end, straight, corner, tee or cross) from the highest priority style
    /// meeting there, or the Piece Set's join post for two particular styles. <see cref="LayoutBuilder"/> runs it
    /// after each build when <see cref="PieceSet.GeneratedBorders"/> is on.
    /// </summary>
    public static class BorderBuilder
    {
        /// <summary>
        /// Builds the borders of one level's pieces under <paramref name="parent"/> (in its local space) and returns the
        /// new object, or null when the set has no grid.
        /// </summary>
        public static GameObject Build(Transform parent, IReadOnlyList<Piece> pieces, PieceSet set, BorderOverrides overrides, string name)
        {
            if (set == null || set.GridSize <= 0f || pieces == null || pieces.Count == 0)
                return null;
            float grid = set.GridSize;

            // Styles in use, by index.
            var styles = new List<BoundaryStyle>();
            int StyleIndex(BoundaryStyle s)
            {
                if (s == null)
                    return -1;
                int i = styles.IndexOf(s);
                if (i < 0)
                {
                    styles.Add(s);
                    i = styles.Count - 1;
                }
                return i;
            }

            var cells = new List<BorderCell>();
            for (int p = 0; p < pieces.Count; p++)
                if (pieces[p] != null)
                    Cells(parent, pieces[p], p, grid, cells);

            var sockets = new List<BorderSocket>();
            for (int p = 0; p < pieces.Count; p++)
            {
                if (pieces[p] == null)
                    continue;
                foreach (var socket in pieces[p].Sockets)
                {
                    var kind = overrides?.opening?.Invoke(socket) ?? (socket.IsJoined ? OpeningKind.Open : OpeningKind.Closed);
                    sockets.Add(new BorderSocket(p, parent.InverseTransformPoint(socket.transform.position), kind));
                }
            }

            if (overrides?.extraOpenings != null)
                foreach (var (position, kind) in overrides.extraOpenings)
                    sockets.Add(new BorderSocket(-1, parent.InverseTransformPoint(position), kind));

            var hands = new List<Vector3>();
            foreach (var piece in pieces)
                if (piece != null)
                    foreach (var b in piece.Boundaries)
                        if (b.HandArt)
                            hands.Add(parent.InverseTransformPoint(b.transform.position));

            var plan = BorderPlan.Compute(cells, sockets, grid,
                (a, b) =>
                {
                    var pa = pieces[a];
                    var pb = b >= 0 ? pieces[b] : null;
                    var style = set.BoundaryFor(pa.ModuleType, pb != null ? pb.ModuleType : null, outside: pb == null);
                    if (overrides?.style != null)
                        style = overrides.style(pa, pb, style);
                    return StyleIndex(style);
                },
                s => styles[s].Priority,
                hands.Count == 0 ? null : mid =>
                {
                    foreach (var h in hands)
                    {
                        var d = h - mid;
                        d.y = 0f;
                        if (d.sqrMagnitude < 0.25f && Mathf.Abs(h.y - mid.y) < 1.5f)
                            return true;
                    }
                    return false;
                });

            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            // Posts first: they say how far segments stop short of each corner.
            var trim = new Dictionary<Vector3Int, float>();
            foreach (var post in plan.Posts)
            {
                if (post.style < 0)
                    continue;
                var style = styles[post.style];
                GameObject prefab = null;
                int first = -1, second = -1, distinct = 0;
                foreach (int s in post.styles)
                {
                    if (s < 0 || s == first || s == second)
                        continue;
                    if (first < 0) first = s;
                    else second = s;
                    distinct++;
                }
                if (distinct == 2)
                    prefab = set.JoinPost(styles[first], styles[second]);
                if (prefab == null)
                    prefab = style.PostFor(post.shape);
                if (prefab == null)
                    continue;
                Place(prefab, root, post.position, Quaternion.Euler(0f, post.yaw, 0f), 1f);
                trim[Key(post.position)] = style.PostWidth / 2f;
            }

            foreach (var edge in plan.Edges)
            {
                if (!edge.Drawn)
                    continue;
                var style = styles[edge.style];
                float length = edge.Length;
                var dir = edge.Direction;
                var rotation = Facing(edge, pieces, dir);

                float start = trim.TryGetValue(Key(edge.a), out float ta) ? ta : 0f;
                float end = length - (trim.TryGetValue(Key(edge.b), out float tb) ? tb : 0f);

                float cursor = start;
                foreach (var (at, kind) in edge.openings)
                {
                    if (kind == OpeningKind.Closed)
                        continue;
                    float half = style.OpeningWidth / 2f;
                    float gapStart = Mathf.Clamp(at - half, start, end);
                    float gapEnd = Mathf.Clamp(at + half, start, end);
                    Fill(style, root, edge.a, dir, rotation, cursor, gapStart);
                    cursor = Mathf.Max(cursor, gapEnd);
                    // A door frame takes the place of the gate posts (they would stand in the door's swing).
                    bool framed = kind == OpeningKind.Door && style.DoorFrame != null;
                    if (style.OpeningPost != null && !framed)
                    {
                        Place(style.OpeningPost, root, edge.a + dir * gapStart, rotation, 1f);
                        Place(style.OpeningPost, root, edge.a + dir * gapEnd, rotation, 1f);
                    }
                    if (kind == OpeningKind.Door && style.DoorFrame != null)
                        Place(style.DoorFrame, root, edge.a + dir * at, rotation, 1f);
                }
                Fill(style, root, edge.a, dir, rotation, cursor, end);
            }
            return root.gameObject;
        }

        /// <summary>
        /// Adds the grid cells a piece covers (its bounds' footprint in whole cells, in <paramref name="parent"/>'s
        /// space) to <paramref name="cells"/>, tagged with <paramref name="index"/>. With <see cref="BorderPlan.Compute"/>
        /// this tells a game which pieces touch, and whether a border stands between them.
        /// </summary>
        public static void Cells(Transform parent, Piece piece, int index, float grid, List<BorderCell> cells)
        {
            var b = piece.Bounds;
            var t = piece.transform;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                var local = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, 0f, i < 2 ? b.min.z : b.max.z);
                var p = parent.InverseTransformPoint(t.TransformPoint(local));
                minX = Mathf.Min(minX, p.x);
                maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z);
                maxZ = Mathf.Max(maxZ, p.z);
            }
            int nx = Mathf.Max(1, Mathf.RoundToInt((maxX - minX) / grid));
            int nz = Mathf.Max(1, Mathf.RoundToInt((maxZ - minZ) / grid));
            // Centre the cells on the footprint, so bounds a little off the grid still land on it.
            float cx = (minX + maxX) / 2f - nx * grid / 2f;
            float cz = (minZ + maxZ) / 2f - nz * grid / 2f;
            float y = parent.InverseTransformPoint(t.position).y;
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz; z++)
                    cells.Add(new BorderCell(index, new Vector3(cx + (x + 0.5f) * grid, y, cz + (z + 0.5f) * grid)));
        }

        // Local +X along the edge, +Z out of the side that owns the border (the higher priority module, else side A).
        static Quaternion Facing(BorderPlan.Edge edge, IReadOnlyList<Piece> pieces, Vector3 dir)
        {
            var inside = edge.cellA;
            if (edge.pieceB >= 0)
            {
                int pa = Priority(pieces[edge.pieceA]);
                int pb = Priority(pieces[edge.pieceB]);
                if (pb > pa)
                    inside = edge.cellB;
            }
            var mid = (edge.a + edge.b) / 2f;
            var outward = mid - inside;
            outward.y = 0f;
            if (outward.sqrMagnitude < 1e-6f)
                outward = Vector3.Cross(Vector3.up, dir);
            return Quaternion.LookRotation(outward.normalized, Vector3.up);
        }

        static int Priority(Piece piece) => piece != null && piece.ModuleType != null ? piece.ModuleType.Priority : 0;

        static void Fill(BoundaryStyle style, Transform root, Vector3 origin, Vector3 dir, Quaternion rotation, float from, float to)
        {
            float length = to - from;
            if (style.Segment == null || length < 0.05f)
                return;
            int n = Mathf.Max(1, Mathf.RoundToInt(length / style.SegmentLength));
            float each = length / n;
            float stretch = style.StretchSegments ? each / style.SegmentLength : 1f;
            for (int k = 0; k < n; k++)
                Place(style.Segment, root, origin + dir * (from + (k + 0.5f) * each), rotation, stretch);
        }

        static void Place(GameObject prefab, Transform root, Vector3 localPosition, Quaternion localRotation, float stretchX)
        {
            var go = UnityEngine.Object.Instantiate(prefab, root);
            go.transform.SetLocalPositionAndRotation(localPosition, localRotation);
            if (!Mathf.Approximately(stretchX, 1f))
            {
                var s = go.transform.localScale;
                s.x *= stretchX;
                go.transform.localScale = s;
            }
        }

        static Vector3Int Key(Vector3 v) => new(Mathf.RoundToInt(v.x * 20f), Mathf.RoundToInt(v.y * 2f), Mathf.RoundToInt(v.z * 20f));
    }
}
