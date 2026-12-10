using System;
using System.Collections.Generic;
using UnityEngine;

namespace Masonry
{
    /// <summary>What a socket on a bordered edge leaves in the border.</summary>
    public enum OpeningKind
    {
        /// <summary>A gap for the path (the socket is joined).</summary>
        Open,
        /// <summary>A gap with the style's door frame in it (a locked door goes there).</summary>
        Door,
        /// <summary>No gap: the border runs straight across (an unjoined or sealed socket).</summary>
        Closed,
    }

    /// <summary>Which way the bordered edges at a grid corner run.</summary>
    public enum PostShape
    {
        /// <summary>One edge ends here; it runs along the post's +X.</summary>
        End,
        /// <summary>Two edges in a line, along the post's X axis.</summary>
        Straight,
        /// <summary>Two edges at a right angle, along the post's +X and +Z.</summary>
        Corner,
        /// <summary>Three edges: along the post's X axis, and the stem along +Z.</summary>
        Tee,
        /// <summary>Four edges.</summary>
        Cross,
    }

    /// <summary>One grid cell a piece covers.</summary>
    public readonly struct BorderCell
    {
        public readonly int piece;
        /// <summary>Centre of the cell at the piece's floor height.</summary>
        public readonly Vector3 center;

        public BorderCell(int piece, Vector3 center)
        {
            this.piece = piece;
            this.center = center;
        }
    }

    /// <summary>A socket that may open a gap in the border of the edge it sits on.</summary>
    public readonly struct BorderSocket
    {
        public readonly int piece;
        public readonly Vector3 position;
        public readonly OpeningKind kind;

        public BorderSocket(int piece, Vector3 position, OpeningKind kind)
        {
            this.piece = piece;
            this.position = position;
            this.kind = kind;
        }
    }

    /// <summary>
    /// Works out every border of a built level on its grid: which cell edges get which style, where paths leave gaps,
    /// and which post stands at each grid corner. Pure (no scene objects), so it can be tested and run anywhere;
    /// <see cref="BorderBuilder"/> turns a plan into art.
    /// </summary>
    /// <remarks>
    /// Each piece covers whole cells. An edge between two cells of the same piece is inside it and never bordered, so
    /// a big compound piece stays open. Other edges ask <c>styleFor(pieceA, pieceB)</c> (pieceB -1 = outside the level)
    /// for a style index (-1 = none). At each grid corner the bordered edges meeting there pick a post shape, and the
    /// style with the highest priority supplies it.
    /// </remarks>
    public sealed class BorderPlan
    {
        public sealed class Edge
        {
            /// <summary>Ends of the edge; <see cref="a"/> to <see cref="b"/> runs along +X or +Z.</summary>
            public Vector3 a, b;
            public int pieceA = -1, pieceB = -1;
            /// <summary>Centres of the cells on each side (B = A when nothing is on the other side).</summary>
            public Vector3 cellA, cellB;
            /// <summary>Style index, or -1 for none (and for edges inside a piece).</summary>
            public int style = -1;
            public bool inside;
            /// <summary>Skip drawing (an edge a piece dresses by hand).</summary>
            public bool hand;
            /// <summary>Gaps along the edge: distance from <see cref="a"/>, and what goes there.</summary>
            public readonly List<(float at, OpeningKind kind)> openings = new();

            public bool Drawn => style >= 0 && !inside && !hand;
            public float Length => Vector3.Distance(a, b);
            public Vector3 Direction => (b - a).normalized;
        }

        public sealed class Post
        {
            public Vector3 position;
            public PostShape shape;
            /// <summary>Degrees about Y (local +X points along the first edge, see <see cref="PostShape"/>).</summary>
            public float yaw;
            /// <summary>The style supplying the post.</summary>
            public int style;
            /// <summary>Every style meeting here, one per edge (east, north, west, south; -1 = no edge).</summary>
            public readonly int[] styles = { -1, -1, -1, -1 };
        }

        public List<Edge> Edges { get; } = new();
        public List<Post> Posts { get; } = new();
        public float Grid { get; private set; }

        const float Quantum = 0.05f;

        /// <param name="grid">Cell size in metres.</param>
        /// <param name="styleFor">Style index between two pieces (second -1 = outside the level), or -1 for none.</param>
        /// <param name="priority">A style's priority (higher supplies the post where styles meet).</param>
        /// <param name="hand">Optional: true for an edge (by its midpoint) that a piece dresses by hand.</param>
        public static BorderPlan Compute(IReadOnlyList<BorderCell> cells, IReadOnlyList<BorderSocket> sockets, float grid,
            Func<int, int, int> styleFor, Func<int, int> priority, Func<Vector3, bool> hand = null)
        {
            if (grid <= 0f)
                throw new ArgumentOutOfRangeException(nameof(grid));
            var plan = new BorderPlan { Grid = grid };
            float h = grid / 2f;
            var byKey = new Dictionary<(int, int, int), Edge>();

            foreach (var cell in cells)
            {
                var c = cell.center;
                // East, north, west, south edges, each running along +Z or +X.
                Add(new Vector3(c.x + h, c.y, c.z - h), new Vector3(c.x + h, c.y, c.z + h), cell.piece, c);
                Add(new Vector3(c.x - h, c.y, c.z + h), new Vector3(c.x + h, c.y, c.z + h), cell.piece, c);
                Add(new Vector3(c.x - h, c.y, c.z - h), new Vector3(c.x - h, c.y, c.z + h), cell.piece, c);
                Add(new Vector3(c.x - h, c.y, c.z - h), new Vector3(c.x + h, c.y, c.z - h), cell.piece, c);
            }

            void Add(Vector3 a, Vector3 b, int piece, Vector3 c)
            {
                var key = Key((a + b) / 2f);
                if (!byKey.TryGetValue(key, out var edge))
                {
                    edge = new Edge { a = a, b = b, pieceA = piece, cellA = c, cellB = c };
                    byKey[key] = edge;
                    plan.Edges.Add(edge);
                }
                else if (edge.pieceA == piece)
                {
                    edge.inside = true;
                }
                else if (edge.pieceB < 0)
                {
                    edge.pieceB = piece;
                    edge.cellB = c;
                }
            }

            foreach (var edge in plan.Edges)
            {
                if (edge.inside)
                    continue;
                edge.style = styleFor(edge.pieceA, edge.pieceB);
                if (hand != null && hand((edge.a + edge.b) / 2f))
                    edge.hand = true;
            }

            // Sockets open gaps in the edge they sit on (both sides of a joined pair land on the same spot: kept once).
            if (sockets != null)
                foreach (var s in sockets)
                {
                    var edge = EdgeAt(plan, s.position);
                    if (edge == null || !edge.Drawn)
                        continue;
                    float at = Vector3.Dot(s.position - edge.a, edge.Direction);
                    int same = edge.openings.FindIndex(o => Mathf.Abs(o.at - at) < 0.5f);
                    if (same < 0)
                        edge.openings.Add((at, s.kind));
                    else if (Rank(s.kind) > Rank(edge.openings[same].kind))
                        edge.openings[same] = (at, s.kind);
                }
            foreach (var edge in plan.Edges)
                edge.openings.Sort((x, y) => x.at.CompareTo(y.at));

            // Posts at every grid corner touched by a drawn edge.
            var corners = new Dictionary<(int, int, int), Post>();
            foreach (var edge in plan.Edges)
            {
                if (!edge.Drawn)
                    continue;
                bool alongX = Mathf.Abs(edge.b.x - edge.a.x) > Mathf.Abs(edge.b.z - edge.a.z);
                // From a the edge runs east (along X) or north (along Z); from b it runs west or south.
                Mark(edge.a, alongX ? 0 : 1, edge.style);
                Mark(edge.b, alongX ? 2 : 3, edge.style);
            }

            void Mark(Vector3 at, int dir, int style)
            {
                var key = Key(at);
                if (!corners.TryGetValue(key, out var post))
                {
                    post = new Post { position = at };
                    corners[key] = post;
                    plan.Posts.Add(post);
                }
                post.styles[dir] = style;
            }

            foreach (var post in plan.Posts)
            {
                int best = -1, bestPriority = int.MinValue, count = 0, mask = 0;
                for (int d = 0; d < 4; d++)
                {
                    int s = post.styles[d];
                    if (s < 0)
                        continue;
                    count++;
                    mask |= 1 << d;
                    int p = priority(s);
                    if (p > bestPriority || (p == bestPriority && s < best))
                    {
                        best = s;
                        bestPriority = p;
                    }
                }
                post.style = best;
                (post.shape, post.yaw) = Shape(count, mask);
            }
            return plan;
        }

        static int Rank(OpeningKind kind) => kind switch
        {
            OpeningKind.Door => 2,
            OpeningKind.Open => 1,
            _ => 0,
        };

        // Directions: 0 east (+X), 1 north (+Z), 2 west, 3 south. A post's local +X points at direction x when its
        // yaw is (360 - 90x) % 360, and its local +Z then points at x + 1.
        /// <summary>Post shape and yaw for the edges meeting at a corner (bit d of mask = direction d: east, north, west, south).</summary>
        public static (PostShape, float) Shape(int count, int mask)
        {
            static float Yaw(int x) => (360 - 90 * (x & 3)) % 360;
            switch (count)
            {
                case 1:
                    for (int d = 0; d < 4; d++)
                        if ((mask & (1 << d)) != 0)
                            return (PostShape.End, Yaw(d));
                    break;
                case 2:
                    if (mask == 0b0101)
                        return (PostShape.Straight, Yaw(0));
                    if (mask == 0b1010)
                        return (PostShape.Straight, Yaw(1));
                    for (int d = 0; d < 4; d++)
                        if ((mask & (1 << d)) != 0 && (mask & (1 << ((d + 1) & 3))) != 0)
                            return (PostShape.Corner, Yaw(d));
                    break;
                case 3:
                    for (int m = 0; m < 4; m++)
                        if ((mask & (1 << m)) == 0)
                            return (PostShape.Tee, Yaw((m + 2 + 3) & 3)); // stem (opposite the missing one) on +Z
                    break;
            }
            return (PostShape.Cross, 0f);
        }

        static Edge EdgeAt(BorderPlan plan, Vector3 p)
        {
            // Sockets sit on an edge, anywhere along it.
            Edge best = null;
            float bestDistance = 0.5f;
            foreach (var edge in plan.Edges)
            {
                if (Mathf.Abs(edge.a.y - p.y) > 1.5f)
                    continue;
                var dir = edge.b - edge.a;
                float len = dir.magnitude;
                dir /= len;
                var rel = p - edge.a;
                float along = Vector3.Dot(rel, dir);
                if (along < -0.01f || along > len + 0.01f)
                    continue;
                var off = rel - dir * along;
                off.y = 0f;
                float d = off.magnitude;
                if (d < bestDistance)
                {
                    best = edge;
                    bestDistance = d;
                }
            }
            return best;
        }

        static (int, int, int) Key(Vector3 v) =>
            (Mathf.RoundToInt(v.x / Quantum), Mathf.RoundToInt(v.y / 0.5f), Mathf.RoundToInt(v.z / Quantum));
    }
}
