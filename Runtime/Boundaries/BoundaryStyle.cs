using UnityEngine;

namespace Masonry
{
    /// <summary>
    /// A kind of boundary, such as Fence, Wall or Hedge. The Piece Set's boundary rules say which style goes between
    /// which module types. No style (an empty rule) means nothing is drawn.
    /// </summary>
    /// <remarks>
    /// With generated borders on (<see cref="PieceSet.GeneratedBorders"/>) the style is also the border kit: Masonry
    /// lays its segments along every bordered grid edge, leaves gaps where paths cross, and stands a post at each grid
    /// corner. Model a segment along local +X, centred on its origin; local +Z points out of the piece the border
    /// belongs to. Posts: see <see cref="PostShape"/> for which way their edges run. Without generated borders, each
    /// <see cref="Boundary"/> on a piece holds the art for the styles it supports.
    /// </remarks>
    [CreateAssetMenu(menuName = "Masonry/Boundary Style", fileName = "Boundary Style", order = 304)]
    public sealed class BoundaryStyle : ScriptableObject
    {
        [Tooltip("Colour of the edge gizmo and in the Workbench.")]
        [SerializeField] Color color = new(0.8f, 0.8f, 0.8f, 1f);

        [Header("Border kit (generated borders)")]
        [Tooltip("Where styles meet at a corner, the highest priority style supplies the post (a wall pillar beats a fence post).")]
        [SerializeField] int priority;
        [Tooltip("One length of fence or wall, along local +X, centred on its origin.")]
        [SerializeField] GameObject segment;
        [Tooltip("How long one segment is, in metres. A stretch of border is filled with whole segments, stretched or squeezed a little to fit.")]
        [SerializeField, Min(0.1f)] float segmentLength = 3f;
        [Tooltip("Stretch segments along X to fill each stretch exactly. Off = segments keep their length.")]
        [SerializeField] bool stretchSegments = true;
        [Tooltip("Gap left where a path crosses the border, in metres.")]
        [SerializeField, Min(0f)] float openingWidth = 3f;
        [Tooltip("Optional: stands at each side of a gap (gate posts), turned like a segment.")]
        [SerializeField] GameObject openingPost;
        [Tooltip("Optional: fills a gap that holds a door (a door frame or arch), centred on the gap.")]
        [SerializeField] GameObject doorFrame;
        [Tooltip("Width a post takes up, in metres: segments stop half of it short of the corner.")]
        [SerializeField, Min(0f)] float postWidth = 0.4f;
        [SerializeField] GameObject endPost;
        [Tooltip("Optional: two edges in a line. Empty = no post, the segments simply run on.")]
        [SerializeField] GameObject straightPost;
        [SerializeField] GameObject cornerPost;
        [SerializeField] GameObject teePost;
        [SerializeField] GameObject crossPost;

        public Color Color => color;
        public int Priority => priority;
        public GameObject Segment => segment;
        public float SegmentLength => segmentLength;
        public bool StretchSegments => stretchSegments;
        public float OpeningWidth => openingWidth;
        public GameObject OpeningPost => openingPost;
        public GameObject DoorFrame => doorFrame;
        public float PostWidth => postWidth;

        /// <summary>The post for a shape (null = none), falling back to simpler shapes the kit has.</summary>
        public GameObject PostFor(PostShape shape) => shape switch
        {
            PostShape.End => endPost != null ? endPost : cornerPost,
            PostShape.Straight => straightPost,
            PostShape.Corner => cornerPost != null ? cornerPost : endPost,
            PostShape.Tee => teePost != null ? teePost : cornerPost != null ? cornerPost : endPost,
            _ => crossPost != null ? crossPost : teePost != null ? teePost : cornerPost != null ? cornerPost : endPost,
        };

        /// <summary>True when the style has any generated-border art.</summary>
        public bool HasKit => segment != null || endPost != null || cornerPost != null;

        /// <summary>For tools: fills the kit.</summary>
        public void SetKit(int kitPriority, GameObject kitSegment, float length, float opening, float post,
            GameObject end, GameObject corner, GameObject tee, GameObject cross, GameObject straight = null,
            GameObject gatePost = null, GameObject frame = null)
        {
            priority = kitPriority;
            segment = kitSegment;
            segmentLength = Mathf.Max(0.1f, length);
            openingWidth = Mathf.Max(0f, opening);
            postWidth = Mathf.Max(0f, post);
            endPost = end;
            cornerPost = corner;
            teePost = tee;
            crossPost = cross;
            straightPost = straight;
            openingPost = gatePost;
            doorFrame = frame;
        }
    }
}
