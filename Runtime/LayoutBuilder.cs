using System;
using System.Collections.Generic;
using UnityEngine;

namespace Masonry
{
    /// <summary>
    /// Builds a layout from a <see cref="PieceSet"/> under this transform. Every machine that calls
    /// <see cref="Build"/> with the same set and seed gets the same pieces in the same places, so a multiplayer game
    /// only needs to share the seed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LayoutBuilder : MonoBehaviour
    {
        [SerializeField] PieceSet pieceSet;

        readonly List<Piece> built = new();

        public PieceSet PieceSet
        {
            get => pieceSet;
            set => pieceSet = value;
        }

        /// <summary>The last layout built for this builder's own set (the first level), or null.</summary>
        public Layout Layout { get; private set; }

        /// <summary>Every level of the last build: this builder's set first, then the levels its pieces link to.</summary>
        public IReadOnlyList<LevelLayout> Levels => levels;

        /// <summary>Pieces from the last build, every level, in order. <see cref="Piece.Level"/> says which level.</summary>
        public IReadOnlyList<Piece> Pieces => built;

        /// <summary>Raised after a build, once every piece is placed and every socket knows if it was joined.</summary>
        public event Action<LayoutBuilder> Built;

        /// <summary>Raised after the pieces of a build are removed.</summary>
        public event Action<LayoutBuilder> Cleared;

        readonly List<LevelLayout> levels = new();
        readonly List<List<Piece>> levelPieces = new();
        readonly List<GameObject> borders = new();
        bool builtAsPreview;

        /// <summary>Name of the object each level's generated borders are drawn under.</summary>
        public const string BordersName = "Borders";

        /// <summary>Flags of the last build (see <see cref="Masonry.Flags"/>).</summary>
        public IReadOnlyCollection<string> Flags { get; private set; } = Array.Empty<string>();

        /// <summary>Removes any previous build and builds the layout for this seed, with every linked level.</summary>
        public Layout Build(int seed) => Build(seed, null, preview: false);

        /// <summary>
        /// Like <see cref="Build(int)"/>, with flags that Piece Set entries can require in their condition, such as
        /// which exit this floor uses. Every machine must pass the same flags to get the same layout.
        /// </summary>
        public Layout Build(int seed, IEnumerable<string> flags) => Build(seed, new BuildOptions(flags), preview: false);

        /// <summary>Like <see cref="Build(int)"/>, with flags, link depth and the first level's overrides.</summary>
        public Layout Build(int seed, BuildOptions options) => Build(seed, options, preview: false);

        /// <summary>
        /// Like <see cref="Build(int, BuildOptions)"/>, but looks at the plan first (every level's layout, nothing placed
        /// yet): when <paramref name="accept"/> turns it down, whatever stood before is cleared, nothing is built and this
        /// returns false. Far cheaper than building a layout only to throw it away.
        /// </summary>
        public bool TryBuild(int seed, BuildOptions options, Func<IReadOnlyList<LevelLayout>, bool> accept) =>
            Build(seed, options, preview: false, accept) != null;

        /// <summary>Like <see cref="Build(int)"/>, but the pieces are never saved with the scene. Used by the editor.</summary>
        public Layout BuildPreview(int seed, IEnumerable<string> flags = null) => Build(seed, new BuildOptions(flags), preview: true);

        /// <summary>Preview with full build options.</summary>
        public Layout BuildPreview(int seed, BuildOptions options) => Build(seed, options, preview: true);

        Layout Build(int seed, BuildOptions options, bool preview, Func<IReadOnlyList<LevelLayout>, bool> accept = null)
        {
            options ??= new BuildOptions();
            Clear();
            if (pieceSet == null)
            {
                Debug.LogError($"[Masonry] {name} has no Piece Set.", this);
                return null;
            }

            builtAsPreview = preview;
            Flags = Masonry.Flags.With(options.flags, null);
            levels.AddRange(LevelPlan.Generate(pieceSet, seed, options));
            if (accept != null && !accept(levels))
            {
                levels.Clear();
                return null;
            }
            for (int l = 0; l < levels.Count; l++)
            {
                var level = levels[l];
                var layout = level.Layout;
                if (!layout.Valid)
                    Debug.LogWarning($"[Masonry] {name}: {level.Set.name} (seed {layout.Seed}) could not meet its rules in {level.Set.Settings.attempts} tries; built the closest layout.", this);

                var pieces = new List<Piece>();
                foreach (var placement in layout.Placements)
                {
                    var prefab = level.Entries[placement.piece].piece;
                    var instance = Instantiate(prefab, transform);
                    instance.transform.SetLocalPositionAndRotation(placement.position, placement.Rotation);
                    instance.name = l == 0 ? $"{prefab.name} ({pieces.Count})" : $"{level.Set.name} / {prefab.name} ({pieces.Count})";
                    instance.PlacementIndex = pieces.Count;
                    instance.Source = prefab;
                    instance.Depth = placement.depth;
                    instance.Level = l;
                    if (preview)
                        SetHideFlags(instance.transform, HideFlags.DontSave);
                    pieces.Add(instance);
                }

                foreach (var piece in pieces)
                    foreach (var socket in piece.Sockets)
                        socket.SetJoined(null);
                foreach (var c in layout.Connections)
                {
                    var a = pieces[c.a.placement].Sockets[c.a.socket];
                    var b = pieces[c.b.placement].Sockets[c.b.socket];
                    a.SetJoined(b);
                    b.SetJoined(a);
                }
                foreach (int join in layout.PartJoins)
                {
                    var c = layout.Connections[join];
                    pieces[c.a.placement].Sockets[c.a.socket].JoinsParts = true;
                    pieces[c.b.placement].Sockets[c.b.socket].JoinsParts = true;
                }

                BoundaryResolver.Resolve(pieces, level.Set);
                if (level.Set.GeneratedBorders)
                    foreach (var piece in pieces)
                        foreach (var b in piece.Boundaries)
                            if (!b.HandArt)
                                b.HideAll();
                built.AddRange(pieces);
                levelPieces.Add(pieces);
            }

            DrawBorders(null);
            Layout = levels[0].Layout;
            Built?.Invoke(this);
            return Layout;
        }

        /// <summary>
        /// Puts <paramref name="prefab"/> where the built piece <paramref name="placed"/> stands, in its place in
        /// <see cref="Pieces"/>, joined to the same neighbours, and removes the old one. The two must have the same shape
        /// (<see cref="Piece.SameShape"/>), so the layout doesn't change: only what is in it. For dressing a part of a
        /// layout differently (a wing of a floor in its own style). Returns the new piece, or null when it doesn't fit.
        /// With <paramref name="refresh"/>, boundaries are resolved again and generated borders redrawn; replacing many,
        /// pass false and call <see cref="RefreshBoundaries"/> once at the end.
        /// </summary>
        public Piece ReplacePiece(Piece placed, Piece prefab, bool refresh = true) => ReplacePiece(placed, prefab, 0, refresh);

        /// <summary>
        /// Like <see cref="ReplacePiece(Piece, Piece, bool)"/>, with the new piece turned by <paramref name="quarterTurns"/>
        /// about Y first (<see cref="Piece.ShapeTurn"/> finds the turn).
        /// </summary>
        public Piece ReplacePiece(Piece placed, Piece prefab, int quarterTurns, bool refresh = true)
        {
            int index = built.IndexOf(placed);
            if (index < 0 || prefab == null || !Piece.SameShape(placed, prefab, quarterTurns))
                return null;
            int level = placed.Level;
            var list = level >= 0 && level < levelPieces.Count ? levelPieces[level] : null;
            int inLevel = list != null ? list.IndexOf(placed) : -1;
            if (inLevel < 0)
                return null;

            var instance = Instantiate(prefab, transform);
            instance.transform.SetLocalPositionAndRotation(placed.transform.localPosition,
                placed.transform.localRotation * Quaternion.Euler(0f, 90f * quarterTurns, 0f));
            var oldName = placed.name;
            int cut = oldName.LastIndexOf(" (", StringComparison.Ordinal);
            instance.name = $"{prefab.name}{(cut >= 0 ? oldName.Substring(cut) : "")}";
            instance.PlacementIndex = placed.PlacementIndex;
            instance.Depth = placed.Depth;
            instance.Level = level;
            instance.Source = prefab;
            if (builtAsPreview)
                SetHideFlags(instance.transform, HideFlags.DontSave);

            // The same joins, socket for socket (matched by place, not order).
            var newSockets = instance.Sockets;
            var used = new bool[newSockets.Length];
            foreach (var old in placed.Sockets)
            {
                Socket match = null;
                for (int j = 0; j < newSockets.Length && match == null; j++)
                    if (!used[j] && newSockets[j].Type == old.Type && (newSockets[j].transform.position - old.transform.position).sqrMagnitude < 0.05f * 0.05f)
                    {
                        match = newSockets[j];
                        used[j] = true;
                    }
                if (match == null)
                    continue;
                var other = old.JoinedTo;
                bool joinsParts = old.JoinsParts;
                match.SetJoined(other);
                match.JoinsParts = joinsParts;
                if (other != null)
                {
                    bool otherJoins = other.JoinsParts;
                    other.SetJoined(match);
                    other.JoinsParts = otherJoins;
                }
            }
            for (int j = 0; j < newSockets.Length; j++)
                if (!used[j])
                    newSockets[j].SetJoined(null);

            built[index] = instance;
            list[inLevel] = instance;
            placed.gameObject.SetActive(false);
            if (Application.isPlaying)
                Destroy(placed.gameObject);
            else
                DestroyImmediate(placed.gameObject);

            if (refresh)
                RefreshBoundaries();
            return instance;
        }

        /// <summary>Resolves every level's boundaries again and redraws the generated borders (after replacing pieces).</summary>
        public void RefreshBoundaries()
        {
            for (int l = 0; l < levels.Count && l < levelPieces.Count; l++)
            {
                var set = levels[l].Set;
                BoundaryResolver.Resolve(levelPieces[l], set);
                if (set.GeneratedBorders)
                    foreach (var piece in levelPieces[l])
                        foreach (var b in piece.Boundaries)
                            if (!b.HandArt)
                                b.HideAll();
            }
            DrawBorders(null);
        }

        /// <summary>
        /// Draws the generated borders again with a game's changes (a fence between areas locked apart, doors in some
        /// gaps, sealed paths). Levels whose Piece Set has generated borders off are left alone.
        /// </summary>
        public void RebuildBorders(BorderOverrides overrides) => DrawBorders(overrides);

        void DrawBorders(BorderOverrides overrides)
        {
            ClearBorders();
            for (int l = 0; l < levels.Count && l < levelPieces.Count; l++)
            {
                var set = levels[l].Set;
                if (set == null || !set.GeneratedBorders)
                    continue;
                var go = BorderBuilder.Build(transform, levelPieces[l], set, overrides, l == 0 ? BordersName : $"{BordersName} ({set.name})");
                if (go == null)
                    continue;
                if (builtAsPreview)
                    SetHideFlags(go.transform, HideFlags.DontSave);
                borders.Add(go);
            }
        }

        void ClearBorders()
        {
            foreach (var go in borders)
                Destroy(go);
            borders.Clear();
            // Leftovers (a reload, or a build before these were tracked).
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child.name.StartsWith(BordersName) && !child.TryGetComponent<Piece>(out _))
                    Destroy(child.gameObject);
            }
        }

        static void Destroy(GameObject go)
        {
            if (go == null)
                return;
            go.SetActive(false);
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(go);
            else
                DestroyImmediate(go);
        }

        /// <summary>Removes every piece under this transform, including previews.</summary>
        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (!child.TryGetComponent<Piece>(out _))
                    continue;
                // Deactivate first so OnDisable runs now, not at the end of the frame (e.g. spawn point registries).
                child.gameObject.SetActive(false);
                if (Application.isPlaying)
                    Destroy(child.gameObject);
                else
                    DestroyImmediate(child.gameObject);
            }

            ClearBorders();
            bool had = built.Count > 0 || Layout != null;
            built.Clear();
            levels.Clear();
            levelPieces.Clear();
            Layout = null;
            if (had)
                Cleared?.Invoke(this);
        }

        static void SetHideFlags(Transform t, HideFlags flags)
        {
            t.gameObject.hideFlags = flags;
            for (int i = 0; i < t.childCount; i++)
                SetHideFlags(t.GetChild(i), flags);
        }
    }
}
