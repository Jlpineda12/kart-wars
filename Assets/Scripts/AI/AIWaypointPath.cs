using UnityEngine;

/// Closed racing line built from the child transforms (WP_ ... WP_ (39)).
/// Besides the raw waypoints it offers path math used by the AI, race
/// positions, respawn and grid placement: projection onto the line,
/// distance along the lap, points/tangents at a distance and curvature.
public class AIWaypointPath : MonoBehaviour
{
    public static AIWaypointPath Instance;

    [HideInInspector] public Transform[] waypoints;

    Vector3[] points;
    float[]   cumulative;   // distance from waypoint 0 to waypoint i

    public float TotalLength { get; private set; }
    public int   Count => points != null ? points.Length : 0;

    void Awake()
    {
        Instance = this;
        Build();
    }

    /// Returns the path in the scene, building it lazily if Awake has not run yet.
    public static AIWaypointPath Get()
    {
        if (Instance == null) Instance = FindAnyObjectByType<AIWaypointPath>();
        if (Instance != null && (Instance.points == null || Instance.points.Length == 0)) Instance.Build();
        return Instance;
    }

    public void Build()
    {
        int n = transform.childCount;
        waypoints  = new Transform[n];
        points     = new Vector3[n];
        cumulative = new float[n];
        for (int i = 0; i < n; i++)
        {
            waypoints[i] = transform.GetChild(i);
            points[i]    = waypoints[i].position;
        }

        float acc = 0f;
        for (int i = 0; i < n; i++)
        {
            cumulative[i] = acc;
            acc += Vector3.Distance(points[i], points[(i + 1) % n]);
        }
        TotalLength = Mathf.Max(acc, 0.01f);
    }

    public Transform GetWaypoint(int index)
    {
        return waypoints[Wrap(index)];
    }

    int Wrap(int i) => (i % points.Length + points.Length) % points.Length;

    public float WrapDistance(float d) => Mathf.Repeat(d, TotalLength);

    /// Projects a world position on the racing line.
    /// segmentHint: last known segment (pass -1 for a full search). Updated in place.
    /// Returns the distance along the lap [0, TotalLength).
    public float Project(Vector3 pos, ref int segmentHint, out Vector3 closest, out Vector3 tangent)
    {
        int n = points.Length;
        int start, count;
        if (segmentHint < 0 || segmentHint >= n) { start = 0; count = n; }
        else { start = segmentHint - 3; count = 10; }

        float bestSq = float.MaxValue;
        int   bestSeg = 0;
        float bestT = 0f;
        closest = points[0];

        for (int k = 0; k < count; k++)
        {
            int i = Wrap(start + k);
            Vector3 a = points[i];
            Vector3 b = points[(i + 1) % n];
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(pos - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
            Vector3 p = a + ab * t;
            float sq = (pos - p).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; bestSeg = i; bestT = t; closest = p; }
        }

        // The windowed search lost track (respawn, teleport): do a full search once
        if (count < n && bestSq > 40f * 40f)
        {
            int full = -1;
            return Project(pos, ref full, out closest, out tangent);
        }

        segmentHint = bestSeg;
        Vector3 seg = points[(bestSeg + 1) % n] - points[bestSeg];
        tangent = seg.sqrMagnitude > 0.0001f ? seg.normalized : Vector3.forward;
        float segLen = seg.magnitude;
        return WrapDistance(cumulative[bestSeg] + bestT * segLen);
    }

    public Vector3 GetPointAtDistance(float d)
    {
        d = WrapDistance(d);
        int i = SegmentAt(d);
        int n = points.Length;
        Vector3 a = points[i], b = points[(i + 1) % n];
        float segLen = Vector3.Distance(a, b);
        float t = segLen > 0.0001f ? (d - cumulative[i]) / segLen : 0f;
        return Vector3.Lerp(a, b, t);
    }

    /// Smoothed tangent (averaged over +-smooth metres so corners are not sharp)
    public Vector3 GetTangentAtDistance(float d, float smooth = 4f)
    {
        Vector3 t = GetPointAtDistance(d + smooth) - GetPointAtDistance(d - smooth);
        t.y = 0f;
        return t.sqrMagnitude > 0.0001f ? t.normalized : Vector3.forward;
    }

    /// Signed yaw change in degrees between two distances (positive = right turn).
    public float TurnAngle(float fromD, float toD)
    {
        Vector3 a = GetTangentAtDistance(fromD);
        Vector3 b = GetTangentAtDistance(toD);
        return Vector3.SignedAngle(a, b, Vector3.up);
    }

    /// Curvature in radians per metre at a distance (unsigned).
    public float CurvatureAt(float d, float h = 6f)
    {
        float ang = Mathf.Abs(TurnAngle(d - h, d + h)) * Mathf.Deg2Rad;
        return ang / (2f * h);
    }

    int SegmentAt(float d)
    {
        // Binary search over cumulative distances
        int lo = 0, hi = cumulative.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (cumulative[mid] <= d) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    void OnDrawGizmos()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform current = transform.GetChild(i);
            Transform next    = transform.GetChild((i + 1) % transform.childCount);

            Gizmos.color = (i == 0) ? Color.yellow : Color.green;
            Gizmos.DrawSphere(current.position, 0.6f);

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(current.position, next.position);
        }
    }
}
