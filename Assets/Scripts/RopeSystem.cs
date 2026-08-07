using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Serialization;
using System.Collections.ObjectModel;

public enum RopeLimitResponse
{
    RestrictMovingPlayer,
    NotifyOnly
}

public readonly struct RopeLimitContext
{
    public readonly PlayerController Mover;
    public readonly Vector2 From;
    public readonly Vector2 RequestedPosition;
    public readonly Transform OtherPlayer;
    public readonly float MaximumLength;

    public RopeLimitContext(PlayerController mover, Vector2 from, Vector2 requestedPosition,
        Transform otherPlayer, float maximumLength)
    {
        Mover = mover;
        From = from;
        RequestedPosition = requestedPosition;
        OtherPlayer = otherPlayer;
        MaximumLength = maximumLength;
    }
}

/// <summary>
/// Player1–Player2 rope simulated with Verlet integration.
/// Distance constraints + circle collision make the rope wrap/unwrap around the peg.
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class RopeSystem : MonoBehaviour
{
    [SerializeField] Transform player1;
    [SerializeField] Transform player2;
    [FormerlySerializedAs("peg")]
    [SerializeField, HideInInspector] Transform legacyPeg;
    [SerializeField] List<Transform> pegs = new List<Transform>();
    [SerializeField] float pegRadius = 1.2f;

    [Header("Verlet")]
    [SerializeField] int segmentCount = 100;
    [SerializeField] int solverIterations = 12;
    [SerializeField] float damping = 0.98f;
    [SerializeField] float particleRadius = 0.04f;
    [SerializeField] float initialExtraTurns = 1f;

    [Header("Peg Collision")]
    [Tooltip("선분-기둥 관통 보정 강도입니다. 1이면 한 번에 계산된 관통 깊이만큼 보정합니다.")]
    [SerializeField, Range(0.1f, 1.5f)] float segmentCollisionStrength = 1f;

    [Header("Length Limit")]
    [Tooltip("두 플레이어 사이의 최대 거리입니다. 0이면 초기 로프 길이를 사용합니다.")]
    [SerializeField, Min(0f)] float maximumLength = 12f;
    [SerializeField] RopeLimitResponse limitResponse = RopeLimitResponse.RestrictMovingPlayer;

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
    bool broken;

    public event System.Action<RopeLimitContext> LengthLimitReached;
    public event System.Action RopeBroken;

    public bool IsCleared => cleared;
    public bool IsBroken => broken;
    public bool IsWrapped => Mathf.Abs(WrapAngle) > clearWindingRadians || HasPegContact();
    public float WrapAngle => MeasureMaxWinding();
    public float PegRadius => pegRadius;
    public Vector2 PegCenter => pegs.Count > 0 && pegs[0] != null ? (Vector2)pegs[0].position : Vector2.zero;
    public float TotalRestLength => totalRestLength;
    public float MaximumLength => maximumLength > 0f ? maximumLength : totalRestLength;
    public float CurrentPathLength => MeasurePathLength();
    public ReadOnlyCollection<Transform> Pegs => pegs.AsReadOnly();

    public void Configure(Transform p1, Transform p2, Transform pegTransform, float radius, float extraTurns = 1f)
    {
        Configure(p1, p2, new[] { pegTransform }, radius, extraTurns);
    }

    public void Configure(Transform p1, Transform p2, IEnumerable<Transform> pegTransforms, float radius, float extraTurns = 1f)
    {
        player1 = p1;
        player2 = p2;
        pegs.Clear();
        if (pegTransforms != null)
        {
            foreach (Transform pegTransform in pegTransforms)
            {
                if (pegTransform != null && !pegs.Contains(pegTransform))
                    pegs.Add(pegTransform);
            }
        }
        pegRadius = radius;
        legacyPeg = pegs.Count > 0 ? pegs[0] : null;
        initialExtraTurns = extraTurns;
        BuildRope();
    }

    /// <summary>Updates collision targets without rebuilding the simulated rope.</summary>
    public void SetPegs(IEnumerable<Transform> pegTransforms)
    {
        pegs.Clear();
        if (pegTransforms != null)
        {
            foreach (Transform pegTransform in pegTransforms)
            {
                if (pegTransform != null && !pegs.Contains(pegTransform))
                    pegs.Add(pegTransform);
            }
        }
        legacyPeg = pegs.Count > 0 ? pegs[0] : null;
    }

    public void SetPegRadius(float radius)
    {
        pegRadius = Mathf.Max(0.01f, radius);
    }

    public void SetPlayers(Transform p1, Transform p2)
    {
        player1 = p1;
        player2 = p2;
    }

    public void SetMaximumLength(float length)
    {
        maximumLength = Mathf.Max(0f, length);
    }

    public void BreakRope()
    {
        if (broken)
            return;
        broken = true;
        line.enabled = false;
        RopeBroken?.Invoke();
    }

    void Awake()
    {
        if (legacyPeg != null && !pegs.Contains(legacyPeg))
            pegs.Insert(0, legacyPeg);

        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.textureMode = LineTextureMode.Stretch;
        line.numCapVertices = 4;
        line.numCornerVertices = 4;
    }

    void Start()
    {
        RemoveMissingPegs();
        if (!initialized && player1 != null && player2 != null && pegs.Count > 0)
            BuildRope();
    }

    void FixedUpdate()
    {
        if (!initialized || cleared || broken)
            return;

        Simulate(Time.fixedDeltaTime);
        CheckClear();
    }

    void LateUpdate()
    {
        if (!initialized || broken)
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
            CollideWithPegs();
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

    void CollideWithPegs()
    {
        float minDist = pegRadius + particleRadius;
        for (int pegIndex = 0; pegIndex < pegs.Count; pegIndex++)
        {
            if (pegs[pegIndex] == null)
                continue;

            Vector2 c = pegs[pegIndex].position;
            for (int i = 1; i < pos.Length - 1; i++)
            {
                Vector2 to = pos[i] - c;
                float d = to.magnitude;
                if (d < minDist && d > 1e-6f)
                {
                    pos[i] = c + to / d * minDist;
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

            ResolveSegmentIntersections(c, minDist);
        }
    }

    void ResolveSegmentIntersections(Vector2 center, float radius)
    {
        float radiusSq = radius * radius;
        for (int i = 0; i < pos.Length - 1; i++)
        {
            Vector2 a = pos[i];
            Vector2 b = pos[i + 1];
            Vector2 ab = b - a;
            float abLengthSq = ab.sqrMagnitude;
            if (abLengthSq < 1e-8f)
                continue;

            float t = Mathf.Clamp01(Vector2.Dot(center - a, ab) / abLengthSq);
            Vector2 closest = a + ab * t;
            Vector2 fromCenter = closest - center;
            float distanceSq = fromCenter.sqrMagnitude;
            if (distanceSq >= radiusSq)
                continue;

            float distance = Mathf.Sqrt(distanceSq);
            Vector2 pushDirection = distance > 1e-5f
                ? fromCenter / distance
                : ChooseSegmentPushDirection(i, center, ab);
            Vector2 correction = pushDirection * ((radius - distance) * segmentCollisionStrength);

            bool pinA = i == 0;
            bool pinB = i + 1 == pos.Length - 1;
            if (!pinA && !pinB)
            {
                ApplyCollisionCorrection(i, correction);
                ApplyCollisionCorrection(i + 1, correction);
            }
            else if (!pinA)
            {
                ApplyCollisionCorrection(i, correction);
            }
            else if (!pinB)
            {
                ApplyCollisionCorrection(i + 1, correction);
            }
        }
    }

    Vector2 ChooseSegmentPushDirection(int segmentIndex, Vector2 center, Vector2 segment)
    {
        Vector2 perpendicular = new Vector2(-segment.y, segment.x).normalized;
        Vector2 previousMidpoint = (prev[segmentIndex] + prev[segmentIndex + 1]) * 0.5f;
        Vector2 previousSide = previousMidpoint - center;
        if (previousSide.sqrMagnitude > 1e-8f && Vector2.Dot(perpendicular, previousSide) < 0f)
            perpendicular = -perpendicular;

        if (previousSide.sqrMagnitude <= 1e-8f)
        {
            int neighbor = segmentIndex > 0 ? segmentIndex - 1 : Mathf.Min(segmentIndex + 2, pos.Length - 1);
            Vector2 neighborSide = pos[neighbor] - center;
            if (Vector2.Dot(perpendicular, neighborSide) < 0f)
                perpendicular = -perpendicular;
        }
        return perpendicular.sqrMagnitude > 1e-8f ? perpendicular : Vector2.right;
    }

    void ApplyCollisionCorrection(int particleIndex, Vector2 correction)
    {
        pos[particleIndex] += correction;
        prev[particleIndex] += correction;
    }

    void CheckClear()
    {
        if (cleared)
            return;

        Vector2 p1 = pos[0];
        Vector2 p2 = pos[pos.Length - 1];

        float chord = Vector2.Distance(p1, p2);
        // Must pull the rope nearly taut so it forms a straight line.
        if (chord < totalRestLength * tautRatio)
            return;

        for (int i = 0; i < pegs.Count; i++)
        {
            if (pegs[i] == null)
                continue;
            Vector2 c = pegs[i].position;
            if (SegmentIntersectsCircle(p1, p2, c, pegRadius + clearContactPadding) ||
                Mathf.Abs(MeasureWinding(c)) > clearWindingRadians)
                return;
        }

        if (HasPegContact())
            return;

        if (MaxDeviationFromStraight() > straightDeviation)
            return;

        cleared = true;
    }

    bool HasPegContact()
    {
        float contact = pegRadius + particleRadius + clearContactPadding;
        float contactSq = contact * contact;
        for (int pegIndex = 0; pegIndex < pegs.Count; pegIndex++)
        {
            if (pegs[pegIndex] == null)
                continue;
            Vector2 c = pegs[pegIndex].position;
            for (int i = 1; i < pos.Length - 1; i++)
            {
                if ((pos[i] - c).sqrMagnitude <= contactSq)
                    return true;
            }
        }
        return false;
    }

    float MeasureMaxWinding()
    {
        float winding = 0f;
        for (int i = 0; i < pegs.Count; i++)
        {
            if (pegs[i] != null)
                winding = Mathf.Max(winding, Mathf.Abs(MeasureWinding(pegs[i].position)));
        }
        return winding;
    }

    float MeasureWinding(Vector2 c)
    {
        if (pos == null || pos.Length < 2)
            return 0f;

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
        float minDist = pegRadius + 0.35f;
        for (int i = 0; i < pegs.Count; i++)
        {
            if (pegs[i] == null)
                continue;
            Vector2 c = pegs[i].position;
            Vector2 away = to - c;
            if (away.sqrMagnitude < minDist * minDist)
            {
                Vector2 direction = away.sqrMagnitude > 1e-8f ? away.normalized : ((Vector2)from - c).normalized;
                if (direction.sqrMagnitude < 1e-8f)
                    direction = Vector2.right;
                to = c + direction * minDist;
            }
        }

        if (!initialized || totalRestLength <= 0f)
            return to;

        float maxReach = MaximumLength;
        float currentPathLength = MeasurePathLengthWithEndpoint(mover, from);
        float requestedPathLength = MeasurePathLengthWithEndpoint(mover, to);
        if (requestedPathLength > maxReach && requestedPathLength >= currentPathLength)
        {
            LengthLimitReached?.Invoke(new RopeLimitContext(mover, from, to,
                mover.Id == PlayerId.Player1 ? player2 : player1, maxReach));
            if (limitResponse == RopeLimitResponse.RestrictMovingPlayer)
                to = FindAllowedEndpoint(mover, from, to, maxReach, currentPathLength);
        }

        return to;
    }

    float MeasurePathLength()
    {
        if (pos == null || pos.Length < 2)
            return 0f;

        float length = 0f;
        for (int i = 0; i < pos.Length - 1; i++)
            length += Vector2.Distance(pos[i], pos[i + 1]);
        return length;
    }

    float MeasurePathLengthWithEndpoint(PlayerController mover, Vector2 endpoint)
    {
        if (pos == null || pos.Length < 2)
            return 0f;

        float length = 0f;
        int last = pos.Length - 1;
        for (int i = 0; i < last; i++)
        {
            Vector2 a = i == 0 && mover.Id == PlayerId.Player1 ? endpoint : pos[i];
            Vector2 b = i + 1 == last && mover.Id == PlayerId.Player2 ? endpoint : pos[i + 1];
            length += Vector2.Distance(a, b);
        }
        return length;
    }

    Vector2 FindAllowedEndpoint(PlayerController mover, Vector2 from, Vector2 requested,
        float maxLength, float currentPathLength)
    {
        if (currentPathLength > maxLength)
            return from;

        float low = 0f;
        float high = 1f;
        for (int i = 0; i < 12; i++)
        {
            float mid = (low + high) * 0.5f;
            Vector2 candidate = Vector2.Lerp(from, requested, mid);
            if (MeasurePathLengthWithEndpoint(mover, candidate) <= maxLength)
                low = mid;
            else
                high = mid;
        }
        return Vector2.Lerp(from, requested, low);
    }

    void RemoveMissingPegs()
    {
        pegs.RemoveAll(item => item == null);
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
