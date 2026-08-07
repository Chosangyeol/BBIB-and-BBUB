using UnityEngine;

/// <summary>
/// Player1–Player2 rope simulated with Verlet integration.
/// Distance constraints + circle collision make the rope wrap/unwrap around the peg.
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class RopeSystem : MonoBehaviour
{
    [SerializeField] Transform player1;
    [SerializeField] Transform player2;
    [SerializeField] Transform peg;
    [SerializeField] float pegRadius = 1.2f;

    [Header("Verlet")]
    [SerializeField] int segmentCount = 48;
    [SerializeField] int solverIterations = 12;
    [SerializeField] float damping = 0.98f;
    [SerializeField] float particleRadius = 0.04f;
    [SerializeField] float initialExtraTurns = 1f;

    [Header("Clear")]
    [SerializeField] float clearWindingRadians = 0.45f;
    [SerializeField] float clearContactPadding = 0.08f;
    [SerializeField] float straightDeviation = 0.4f;
    [SerializeField] float tautRatio = 0.85f;

    LineRenderer line;
    Vector2[] pos;
    Vector2[] prev;
    float restLength;
    float totalRestLength;
    bool cleared;
    bool initialized;

    public bool IsCleared => cleared;
    public bool IsWrapped => Mathf.Abs(WrapAngle) > clearWindingRadians || HasPegContact();
    public float WrapAngle => MeasureWinding();
    public float PegRadius => pegRadius;
    public Vector2 PegCenter => peg != null ? (Vector2)peg.position : Vector2.zero;
    public float TotalRestLength => totalRestLength;

    public void Configure(Transform p1, Transform p2, Transform pegTransform, float radius, float extraTurns = 1f)
    {
        player1 = p1;
        player2 = p2;
        peg = pegTransform;
        pegRadius = radius;
        initialExtraTurns = extraTurns;
        BuildRope();
    }

    void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.textureMode = LineTextureMode.Stretch;
        line.numCapVertices = 4;
        line.numCornerVertices = 4;
    }

    void Start()
    {
        if (!initialized && player1 != null && player2 != null && peg != null)
            BuildRope();
    }

    void FixedUpdate()
    {
        if (!initialized || cleared)
            return;

        Simulate(Time.fixedDeltaTime);
        CheckClear();
    }

    void LateUpdate()
    {
        if (!initialized)
            return;
        DrawRope();
    }

    void BuildRope()
    {
        Vector2[] path = BuildWrappedPath(initialExtraTurns);
        float pathLength = 0f;
        for (int i = 1; i < path.Length; i++)
            pathLength += Vector2.Distance(path[i - 1], path[i]);

        segmentCount = Mathf.Max(16, segmentCount);
        restLength = pathLength / segmentCount;
        totalRestLength = pathLength;

        int n = segmentCount + 1;
        pos = new Vector2[n];
        prev = new Vector2[n];

        // Resample the wrapped path into equal rest-length segments.
        pos[0] = path[0];
        float traveled = 0f;
        int pathIndex = 0;
        for (int i = 1; i < n; i++)
        {
            float target = restLength * i;
            while (pathIndex < path.Length - 2 &&
                   traveled + Vector2.Distance(path[pathIndex], path[pathIndex + 1]) < target)
            {
                traveled += Vector2.Distance(path[pathIndex], path[pathIndex + 1]);
                pathIndex++;
            }

            Vector2 a = path[pathIndex];
            Vector2 b = path[Mathf.Min(pathIndex + 1, path.Length - 1)];
            float seg = Vector2.Distance(a, b);
            float t = seg > 1e-6f ? Mathf.Clamp01((target - traveled) / seg) : 0f;
            pos[i] = Vector2.Lerp(a, b, t);
        }

        pos[n - 1] = path[path.Length - 1];
        for (int i = 0; i < n; i++)
            prev[i] = pos[i];

        cleared = false;
        initialized = true;
    }

    Vector2[] BuildWrappedPath(float extraTurns)
    {
        Vector2 c = PegCenter;
        Vector2 p1 = player1.position;
        Vector2 p2 = player2.position;
        float r = pegRadius + particleRadius;

        GetTangentAngles(p1, c, r, out float t1Plus, out _);
        GetTangentAngles(p2, c, r, out float t2Plus, out _);

        float entry = t1Plus;
        float shortSpan = Mathf.Repeat(t2Plus - entry, Mathf.PI * 2f);
        if (shortSpan < 0.001f)
            shortSpan = Mathf.PI * 2f;
        float exit = entry + shortSpan + Mathf.PI * 2f * Mathf.Max(0f, extraTurns);

        int arcCount = Mathf.Max(24, Mathf.CeilToInt(Mathf.Abs(exit - entry) / (Mathf.PI * 2f) * 48f));
        var path = new Vector2[arcCount + 3];
        path[0] = p1;
        path[1] = PointOnCircle(c, r, entry);
        for (int i = 1; i < arcCount; i++)
        {
            float t = i / (float)arcCount;
            path[i + 1] = PointOnCircle(c, r, Mathf.Lerp(entry, exit, t));
        }
        path[arcCount + 1] = PointOnCircle(c, r, exit);
        path[arcCount + 2] = p2;
        return path;
    }

    void Simulate(float dt)
    {
        PinEnds();

        // Verlet integration (no gravity — top-down puzzle).
        for (int i = 1; i < pos.Length - 1; i++)
        {
            Vector2 velocity = (pos[i] - prev[i]) * damping;
            prev[i] = pos[i];
            pos[i] += velocity;
        }

        for (int iter = 0; iter < solverIterations; iter++)
        {
            SatisfyDistanceConstraints();
            CollideWithCircle();
            PinEnds();
        }
    }

    void PinEnds()
    {
        Vector2 p1 = player1.position;
        Vector2 p2 = player2.position;
        pos[0] = p1;
        prev[0] = p1;
        pos[pos.Length - 1] = p2;
        prev[pos.Length - 1] = p2;
    }

    void SatisfyDistanceConstraints()
    {
        for (int i = 0; i < pos.Length - 1; i++)
        {
            Vector2 delta = pos[i + 1] - pos[i];
            float dist = delta.magnitude;
            if (dist < 1e-6f)
                continue;

            float diff = (dist - restLength) / dist;
            Vector2 correction = delta * 0.5f * diff;

            if (i == 0)
            {
                // First particle pinned — move only the free neighbor.
                pos[i + 1] -= delta * diff;
            }
            else if (i == pos.Length - 2)
            {
                pos[i] += delta * diff;
            }
            else
            {
                pos[i] += correction;
                pos[i + 1] -= correction;
            }
        }
    }

    void CollideWithCircle()
    {
        Vector2 c = PegCenter;
        float minDist = pegRadius + particleRadius;

        for (int i = 1; i < pos.Length - 1; i++)
        {
            Vector2 to = pos[i] - c;
            float d = to.magnitude;
            if (d < minDist && d > 1e-6f)
            {
                pos[i] = c + to / d * minDist;
                // Kill inward velocity so the rope rests on the surface.
                Vector2 outward = to / d;
                Vector2 vel = pos[i] - prev[i];
                float inward = Vector2.Dot(vel, outward);
                if (inward < 0f)
                    prev[i] = pos[i] - (vel - outward * inward);
            }
            else if (d <= 1e-6f)
            {
                pos[i] = c + Vector2.right * minDist;
            }
        }
    }

    void CheckClear()
    {
        if (cleared)
            return;

        Vector2 p1 = pos[0];
        Vector2 p2 = pos[pos.Length - 1];
        Vector2 c = PegCenter;

        float chord = Vector2.Distance(p1, p2);
        // Must pull the rope nearly taut so it forms a straight line.
        if (chord < totalRestLength * tautRatio)
            return;

        if (SegmentIntersectsCircle(p1, p2, c, pegRadius + clearContactPadding))
            return;

        if (Mathf.Abs(MeasureWinding()) > clearWindingRadians)
            return;

        if (HasPegContact())
            return;

        if (MaxDeviationFromStraight() > straightDeviation)
            return;

        cleared = true;
    }

    bool HasPegContact()
    {
        Vector2 c = PegCenter;
        float contact = pegRadius + particleRadius + clearContactPadding;
        float contactSq = contact * contact;
        for (int i = 1; i < pos.Length - 1; i++)
        {
            if ((pos[i] - c).sqrMagnitude <= contactSq)
                return true;
        }
        return false;
    }

    float MeasureWinding()
    {
        if (pos == null || pos.Length < 2)
            return 0f;

        Vector2 c = PegCenter;
        float winding = 0f;
        Vector2 prevDir = pos[0] - c;
        if (prevDir.sqrMagnitude < 1e-8f)
            prevDir = Vector2.right;

        for (int i = 1; i < pos.Length; i++)
        {
            Vector2 dir = pos[i] - c;
            if (dir.sqrMagnitude < 1e-8f)
                continue;
            winding += Mathf.DeltaAngle(
                Mathf.Atan2(prevDir.y, prevDir.x) * Mathf.Rad2Deg,
                Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            prevDir = dir;
        }
        return winding;
    }

    float MaxDeviationFromStraight()
    {
        Vector2 a = pos[0];
        Vector2 b = pos[pos.Length - 1];
        Vector2 ab = b - a;
        float abLenSq = ab.sqrMagnitude;
        if (abLenSq < 1e-6f)
            return 0f;

        float maxDev = 0f;
        for (int i = 1; i < pos.Length - 1; i++)
        {
            float t = Mathf.Clamp01(Vector2.Dot(pos[i] - a, ab) / abLenSq);
            float dev = Vector2.Distance(pos[i], a + ab * t);
            if (dev > maxDev)
                maxDev = dev;
        }
        return maxDev;
    }

    void DrawRope()
    {
        if (pos == null)
            return;

        line.positionCount = pos.Length;
        for (int i = 0; i < pos.Length; i++)
            line.SetPosition(i, pos[i]);
    }

    /// <summary>
    /// Limits player motion so ends stay outside the peg and within rope reach.
    /// </summary>
    public Vector2 ClampPlayerMove(PlayerController mover, Vector2 from, Vector2 to)
    {
        Vector2 c = PegCenter;
        float minDist = pegRadius + 0.35f;
        Vector2 away = to - c;
        if (away.magnitude < minDist)
            to = c + away.normalized * minDist;

        if (!initialized || totalRestLength <= 0f)
            return to;

        Vector2 other = mover.Id == PlayerId.Player1 ? (Vector2)player2.position : (Vector2)player1.position;
        float maxReach = totalRestLength * 0.98f;
        Vector2 delta = to - other;
        if (delta.magnitude > maxReach)
            to = other + delta.normalized * maxReach;

        return to;
    }

    static void GetTangentAngles(Vector2 p, Vector2 c, float r, out float plus, out float minus)
    {
        Vector2 d = p - c;
        float dist = d.magnitude;
        if (dist <= r + 0.0001f)
        {
            float a = Mathf.Atan2(d.y, d.x);
            plus = a;
            minus = a;
            return;
        }

        float baseAngle = Mathf.Atan2(d.y, d.x);
        float alpha = Mathf.Acos(Mathf.Clamp(r / dist, -1f, 1f));
        plus = baseAngle + alpha;
        minus = baseAngle - alpha;
    }

    static Vector2 PointOnCircle(Vector2 c, float r, float angle)
    {
        return c + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
    }

    static bool SegmentIntersectsCircle(Vector2 a, Vector2 b, Vector2 c, float r)
    {
        Vector2 ab = b - a;
        float abLenSq = ab.sqrMagnitude;
        if (abLenSq < 1e-8f)
            return (a - c).sqrMagnitude <= r * r;

        float t = Mathf.Clamp01(Vector2.Dot(c - a, ab) / abLenSq);
        Vector2 closest = a + ab * t;
        return (closest - c).sqrMagnitude <= r * r;
    }
}
