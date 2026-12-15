using System.Collections.Generic;
using UnityEngine;

namespace Masonry
{
    /// <summary>
    /// Root of a modular piece prefab. Holds the space the piece takes up (used so pieces never overlap) and finds
    /// its <see cref="Socket"/>s among its children. Pieces are only ever turned about Y, so model them upright.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Piece : MonoBehaviour
    {
        [Tooltip("Space the piece occupies, in the piece's local space. Other pieces may not overlap it.")]
        [SerializeField] Bounds bounds = new(new Vector3(0f, 2f, 0f), new Vector3(10f, 4f, 10f));
        [Tooltip("What kind of piece this is, for the Piece Set's tag rules (e.g. Objective, Puzzle).")]
        [SerializeField] List<PieceTag> tags = new();
        [Tooltip("What kind of space this is (Graveyard, Mausoleum...). The Piece Set's boundary rules use it to pick the fence or wall between neighbouring pieces.")]
        [SerializeField] ModuleType moduleType;

        Socket[] sockets;
        Boundary[] boundaries;

        public Bounds Bounds
        {
            get => bounds;
            set => bounds = value;
        }

        public List<PieceTag> Tags => tags;

        public ModuleType ModuleType
        {
            get => moduleType;
            set => moduleType = value;
        }

        /// <summary>Edges whose fence or wall depends on the neighbour.</summary>
        public Boundary[] Boundaries => boundaries ??= GetComponentsInChildren<Boundary>(true);

        /// <summary>Sockets in hierarchy order. That order is the socket index the generator uses.</summary>
        public Socket[] Sockets => sockets ??= GetComponentsInChildren<Socket>(true);

        /// <summary>Index of this piece in the builder's layout, or -1 when not built by one.</summary>
        public int PlacementIndex { get; internal set; } = -1;

        /// <summary>Steps from the start piece in the built layout (start is 0).</summary>
        public int Depth { get; internal set; }

        /// <summary>Which level of the builder's last build this piece belongs to (0 = the builder's own set).</summary>
        public int Level { get; internal set; }

        /// <summary>The prefab a built piece was made from (null when not built by a builder).</summary>
        public Piece Source { get; internal set; }

        /// <summary>
        /// True when <paramref name="b"/> can stand where <paramref name="a"/> stands without changing the layout: the
        /// same space, and a socket of the same type at the same place facing the same way for every socket of
        /// <paramref name="a"/>, and none more. Compared in each piece's own space, so prefabs and built pieces both work.
        /// </summary>
        public static bool SameShape(Piece a, Piece b) => SameShape(a, b, 0);

        /// <summary>
        /// The quarter turns about Y (0 to 3) that make <paramref name="b"/> the same shape as <paramref name="a"/>
        /// (<see cref="SameShape(Piece, Piece)"/> once turned), or -1 when no turn does. For one tile standing in for every
        /// tile of its shape however each was drawn (a T drawn facing north and one facing east).
        /// </summary>
        public static int ShapeTurn(Piece a, Piece b)
        {
            for (int turn = 0; turn < 4; turn++)
                if (SameShape(a, b, turn))
                    return turn;
            return -1;
        }

        /// <summary><paramref name="b"/> turned by <paramref name="quarterTurns"/> about Y is the same shape as <paramref name="a"/>.</summary>
        public static bool SameShape(Piece a, Piece b, int quarterTurns)
        {
            if (a == null || b == null)
                return false;
            // A prefab's cached sockets can be from before it was last saved.
            a.RefreshSockets();
            b.RefreshSockets();
            var turn = Quaternion.Euler(0f, 90f * quarterTurns, 0f);
            var bSize = b.Bounds.size;
            if ((quarterTurns & 1) == 1)
                bSize = new Vector3(bSize.z, bSize.y, bSize.x);
            if ((a.Bounds.center - turn * b.Bounds.center).sqrMagnitude > 0.01f * 0.01f || (a.Bounds.size - bSize).sqrMagnitude > 0.01f * 0.01f)
                return false;
            var sa = a.Sockets;
            var sb = b.Sockets;
            if (sa.Length != sb.Length)
                return false;
            var used = new bool[sb.Length];
            foreach (var s in sa)
            {
                var p = a.transform.InverseTransformPoint(s.transform.position);
                var f = a.transform.InverseTransformDirection(s.transform.forward);
                int match = -1;
                for (int j = 0; j < sb.Length && match < 0; j++)
                {
                    if (used[j] || sb[j].Type != s.Type)
                        continue;
                    var q = turn * b.transform.InverseTransformPoint(sb[j].transform.position);
                    var g = turn * b.transform.InverseTransformDirection(sb[j].transform.forward);
                    if ((p - q).sqrMagnitude < 0.05f * 0.05f && Vector3.Dot(f, g) > 0.99f)
                        match = j;
                }
                if (match < 0)
                    return false;
                used[match] = true;
            }
            return true;
        }

        /// <summary>Forgets cached sockets, after adding or removing sockets by script.</summary>
        public void RefreshSockets()
        {
            sockets = null;
            boundaries = null;
        }

        /// <summary>Sets the bounds to cover every renderer under the piece, in local space.</summary>
        public void FitBoundsToRenderers()
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            bool any = false;
            var result = new Bounds();
            var toLocal = transform.worldToLocalMatrix;
            foreach (var r in renderers)
            {
                var b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var local = toLocal.MultiplyPoint3x4(corner);
                    if (!any)
                    {
                        result = new Bounds(local, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        result.Encapsulate(local);
                    }
                }
            }
            if (any)
                bounds = result;
        }

        /// <summary>Builds the generator's description of this piece.</summary>
        public PieceDefinition ToDefinition(System.Func<SocketType, int> typeId, System.Func<PieceTag, int> tagId = null)
        {
            var found = GetComponentsInChildren<Socket>(true);
            var list = new List<SocketDefinition>(found.Length);
            var root = transform;
            foreach (var s in found)
            {
                var localPosition = root.InverseTransformPoint(s.transform.position);
                var localForward = root.InverseTransformDirection(s.transform.forward);
                float yaw = Mathf.Atan2(localForward.x, localForward.z) * Mathf.Rad2Deg;
                list.Add(new SocketDefinition(localPosition, yaw, typeId(s.Type)));
            }
            return new PieceDefinition
            {
                name = name,
                bounds = bounds,
                sockets = list.ToArray(),
                tags = TagIds(tagId),
            };
        }

        int[] TagIds(System.Func<PieceTag, int> tagId)
        {
            if (tagId == null)
                return System.Array.Empty<int>();
            var ids = new List<int>();
            foreach (var t in tags)
                if (t != null && !ids.Contains(tagId(t)))
                    ids.Add(tagId(t));
            return ids.ToArray();
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(bounds.center, bounds.size);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
