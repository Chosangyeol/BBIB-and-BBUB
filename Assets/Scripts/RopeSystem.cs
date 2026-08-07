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
/// P1–P2 베를렛 밧줄.
/// Peg 감기/충돌 판정은 Collider2D(OverlapPoint, ClosestPoint) + Linecast/Raycast로 수행한다.
/// Scene 뷰에서도 LineRenderer와 세그먼트 기즈모를 미리볼 수 있다.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(LineRenderer))]
public class RopeSystem : MonoBehaviour
{
    [SerializeField] Rigidbody2D player1;
    [SerializeField] Rigidbody2D player2;
    [FormerlySerializedAs("peg")]
    [SerializeField, HideInInspector] Transform legacyPeg;
    [SerializeField] List<Transform> pegs = new List<Transform>();
    [Tooltip("Collider2D가 없을 때만 쓰는 원형 폴백 반지름")]
    [SerializeField] float pegRadius = 1.2f;

    [Header("Verlet")]
    [SerializeField] int segmentCount = 100;
    [SerializeField] int solverIterations = 12;
    [SerializeField] float damping = 0.98f;
    [SerializeField] float particleRadius = 0.04f;
    [Tooltip("Peg의 Wrap Turns On Start가 모두 0일 때 첫 Peg에 적용할 기본 감김 횟수")]
    [SerializeField] float initialExtraTurns = 1f;
    [SerializeField] int wrapRaySamples = 48;

    [Header("Peg Collision")]
    [Tooltip("선분-기둥 관통 보정 강도입니다.")]
    [SerializeField, Range(0.1f, 1.5f)] float segmentCollisionStrength = 1f;
    [Tooltip("Peg 레이어. Everything이면 히트 후 Peg 목록으로 필터링한다.")]
    [SerializeField] LayerMask pegLayer = ~0;

    [Header("Length Limit")]
    [SerializeField, Min(0f)] float maximumLength = 12f;
    [SerializeField] RopeLimitResponse limitResponse = RopeLimitResponse.RestrictMovingPlayer;
    [SerializeField] float tensionStrength = 120f;
    [SerializeField] float tensionDamping = 8f;

    [Header("Tension Color")]
    [SerializeField] Color ropeColor = Color.white;
    [SerializeField] Color tautColor = Color.red;

    [Header("Clear")]
    [SerializeField] float clearWindingRadians = 0.45f;
    [SerializeField] float clearContactPadding = 0.08f;
    [SerializeField] float straightDeviation = 0.4f;
    [SerializeField] float tautRatio = 0.85f;

    [Header("Scene Preview")]
    [Tooltip("에디터 Scene 뷰에서 시작 경로를 LineRenderer로 미리 그립니다.")]
    [SerializeField] bool previewInSceneView = true;
    [Tooltip("세그먼트(파티클) 위치를 기즈모 구로 표시합니다.")]
    [SerializeField] bool showSegmentGizmos = true;
    [SerializeField] float segmentGizmoRadius = 0.07f;
    [SerializeField] Color segmentGizmoColor = new Color(1f, 0.82f, 0.25f, 0.95f);
    [SerializeField] Color segmentEndpointColor = new Color(0.35f, 0.85f, 1f, 1f);

    LineRenderer line;
    Vector2[] pos;
    Vector2[] prev;
    float restLength;
    float totalRestLength;
    bool cleared;
    bool initialized;
    bool broken;
    bool stageSetupMode;

    readonly RaycastHit2D[] hitBuffer = new RaycastHit2D[16];
    readonly List<Vector2> wrapRingBuffer = new List<Vector2>(64);

    Vector3 previewP1;
    Vector3 previewP2;
    int previewPegSignature;
    int previewSettingsSignature;

    public event System.Action<RopeLimitContext> LengthLimitReached;
    public event System.Action RopeBroken;

    public bool IsCleared => cleared;
    public bool IsBroken => broken;
    public bool IsStageSetupMode => stageSetupMode;
    public bool IsWrapped => Mathf.Abs(WrapAngle) > clearWindingRadians || HasPegContact();
    public float WrapAngle => MeasureMaxWinding();
    public float PegRadius => pegRadius;
    public Vector2 PegCenter => pegs.Count > 0 && pegs[0] != null ? (Vector2)pegs[0].position : Vector2.zero;
    public float TotalRestLength => totalRestLength;
    public float MaximumLength => maximumLength > 0f ? maximumLength : totalRestLength;
    public float CurrentPathLength => MeasurePathLength();
    public float Tension => Mathf.Max(0f, CurrentPathLength - MaximumLength);
    public ReadOnlyCollection<Transform> Pegs => pegs.AsReadOnly();

    public void Configure(Rigidbody2D p1, Rigidbody2D p2, Transform pegTransform, float radius, float extraTurns = 1f)
    {
        Configure(p1, p2, new[] { pegTransform }, radius, extraTurns);
    }

    public void Configure(Rigidbody2D p1, Rigidbody2D p2, IEnumerable<Transform> pegTransforms, float radius, float extraTurns = 1f)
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

    public void SetPegRadius(float radius) => pegRadius = Mathf.Max(0.01f, radius);
    public void SetPlayers(Rigidbody2D p1, Rigidbody2D p2) { player1 = p1; player2 = p2; }
    public void SetMaximumLength(float length) => maximumLength = Mathf.Max(0f, length);

    /// <summary>스테이지 세팅 연출 시작: 클리어 판정 중지, 길이 확장 허용.</summary>
    public void BeginStageSetup()
    {
        stageSetupMode = true;
        cleared = false;
        broken = false;
        if (line != null)
            line.enabled = true;
    }

    /// <summary>세팅 종료: 현재 경로 길이로 rest length를 고정해 팽팽한 플레이 상태로 전환.</summary>
    public void EndStageSetup()
    {
        stageSetupMode = false;
        if (pos != null && pos.Length > 1)
        {
            float pathLen = Mathf.Max(0.01f, MeasurePathLength());

            if (maximumLength > 0f)
            {
                totalRestLength = Mathf.Min(pathLen, maximumLength);
            }
            else
            {
                totalRestLength = pathLen;
            }

            restLength = totalRestLength / Mathf.Max(1, pos.Length - 1);

            for (int i = 0; i < pos.Length; i++)
                prev[i] = pos[i];
        }
    }

    public void ForceRebuildRope()
    {
        if (player1 == null || player2 == null)
            return;
        initialized = false;
        BuildRope();
    }

    public void BreakRope()
    {
        if (broken)
            return;
        broken = true;
        if (line != null)
            line.enabled = false;
        RopeBroken?.Invoke();
    }

    void OnEnable()
    {
        EnsureLineRenderer();
        if (!Application.isPlaying && previewInSceneView)
            RefreshScenePreview(force: true);
    }

    void OnValidate()
    {
        maximumLength = Mathf.Max(0f, maximumLength);

#if UNITY_EDITOR
        if (!Application.isPlaying && previewInSceneView)
        {
            UnityEditor.EditorApplication.delayCall -= RefreshScenePreviewFromEditor;
            UnityEditor.EditorApplication.delayCall += RefreshScenePreviewFromEditor;
        }
#endif
    }

#if UNITY_EDITOR
    void RefreshScenePreviewFromEditor()
    {
        if (this == null || Application.isPlaying)
            return;
        RefreshScenePreview(force: true);
    }
#endif

    void Awake()
    {
        if (legacyPeg != null && !pegs.Contains(legacyPeg))
            pegs.Insert(0, legacyPeg);

        EnsureLineRenderer();
    }

    void Start()
    {
        if (!Application.isPlaying)
            return;

        RemoveMissingPegs();
        EnsurePegComponents();
        if (!initialized && player1 != null && player2 != null && pegs.Count > 0)
            BuildRope();
    }

    void FixedUpdate()
    {
        if (!Application.isPlaying || !initialized || broken)
            return;

        if (cleared && !stageSetupMode)
            return;

        Simulate(Time.fixedDeltaTime);

        if (stageSetupMode)
            ExpandRestLengthIfNeeded();
        else
        {
            ApplyTension();
            CheckClear();
        }
    }

    void LateUpdate()
    {
        if (!Application.isPlaying)
            return;
        if (!initialized || broken)
            return;
        DrawRope();
    }

    void OnDrawGizmos()
    {
        if (!Application.isPlaying && previewInSceneView && IsPreviewDirty())
            RefreshScenePreview(force: false);

        if (!showSegmentGizmos || pos == null || pos.Length == 0)
            return;

        for (int i = 0; i < pos.Length; i++)
        {
            bool endpoint = i == 0 || i == pos.Length - 1;
            Gizmos.color = endpoint ? segmentEndpointColor : segmentGizmoColor;
            Gizmos.DrawSphere(pos[i], endpoint ? segmentGizmoRadius * 1.25f : segmentGizmoRadius);
        }

        Gizmos.color = segmentGizmoColor;
        for (int i = 0; i < pos.Length - 1; i++)
            Gizmos.DrawLine(pos[i], pos[i + 1]);
    }

    void EnsureLineRenderer()
    {
        if (line == null)
            line = GetComponent<LineRenderer>();
        if (line == null)
            return;

        line.useWorldSpace = true;
        line.textureMode = LineTextureMode.Stretch;
        line.numCapVertices = 4;
        line.numCornerVertices = 4;
        if (line.sharedMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
                line.sharedMaterial = new Material(shader);
        }
    }

    void RefreshScenePreview(bool force)
    {
        if (Application.isPlaying || !previewInSceneView)
            return;
        if (player1 == null || player2 == null)
            return;

        EnsureLineRenderer();
        RemoveMissingPegs();

        initialized = false;
        broken = false;
        cleared = false;
        BuildRope();
        DrawRope();
        CachePreviewSignature();
    }

    bool IsPreviewDirty()
    {
        if (player1 == null || player2 == null)
            return false;
        if ((Vector3)player1.position != previewP1 || (Vector3)player2.position != previewP2)
            return true;
        if (ComputePegSignature() != previewPegSignature)
            return true;
        if (ComputeSettingsSignature() != previewSettingsSignature)
            return true;
        return pos == null || pos.Length == 0;
    }

    void CachePreviewSignature()
    {
        previewP1 = player1 != null ? (Vector3)player1.position : Vector3.zero;
        previewP2 = player2 != null ? (Vector3)player2.position : Vector3.zero;
        previewPegSignature = ComputePegSignature();
        previewSettingsSignature = ComputeSettingsSignature();
    }

    int ComputePegSignature()
    {
        unchecked
        {
            int hash = 17;
            for (int i = 0; i < pegs.Count; i++)
            {
                Transform peg = pegs[i];
                if (peg == null)
                {
                    hash = hash * 31;
                    continue;
                }
                Vector3 p = peg.position;
                Vector3 s = peg.lossyScale;
                hash = hash * 31 + p.GetHashCode();
                hash = hash * 31 + s.GetHashCode();
                Peg pegComp = peg.GetComponent<Peg>();
                if (pegComp != null)
                {
                    hash = hash * 31 + pegComp.WrapTurnsOnStart;
                    hash = hash * 31 + (pegComp.WrapCounterClockwise ? 1 : 0);
                }
            }
            return hash;
        }
    }

    int ComputeSettingsSignature()
    {
        unchecked
        {
            int hash = 17;
            hash = hash * 31 + segmentCount;
            hash = hash * 31 + initialExtraTurns.GetHashCode();
            hash = hash * 31 + wrapRaySamples;
            hash = hash * 31 + particleRadius.GetHashCode();
            hash = hash * 31 + pegRadius.GetHashCode();
            return hash;
        }
    }

    void EnsurePegComponents()
    {
        for (int i = 0; i < pegs.Count; i++)
        {
            if (pegs[i] == null)
                continue;
            if (pegs[i].GetComponent<Peg>() == null)
                pegs[i].gameObject.AddComponent<Peg>();
        }
    }

    void BuildRope()
    {
        if (Application.isPlaying)
            EnsurePegComponents();

        Vector2[] path = BuildInitialPath(initialExtraTurns);
        float pathLength = 0f;
        for (int i = 1; i < path.Length; i++)
            pathLength += Vector2.Distance(path[i - 1], path[i]);

        if (pathLength < 0.01f)
            pathLength = Vector2.Distance(player1.position, player2.position);

        if (maximumLength > 0f)
        {
            pathLength = Mathf.Min(pathLength, maximumLength);
        }

        segmentCount = Mathf.Max(16, segmentCount);
        restLength = pathLength / segmentCount;
        totalRestLength = pathLength;

        int n = segmentCount + 1;
        pos = new Vector2[n];
        prev = new Vector2[n];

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

    Vector2[] BuildInitialPath(float fallbackExtraTurns)
    {
        var path = new List<Vector2> { player1.position };
        Vector2 cursor = player1.position;

        bool anyWrapFlag = false;
        for (int i = 0; i < pegs.Count; i++)
        {
            if (pegs[i] == null)
                continue;

            Peg peg = pegs[i].GetComponent<Peg>();
            int turns = peg != null ? peg.WrapTurnsOnStart : 0;
            if (turns <= 0)
                continue;

            anyWrapFlag = true;
            bool ccw = peg != null && peg.WrapCounterClockwise;
            AppendWrapAroundPeg(path, ref cursor, pegs[i], turns, ccw);
        }

        if (!anyWrapFlag && pegs.Count > 0 && pegs[0] != null)
        {
            Peg first = pegs[0].GetComponent<Peg>();
            bool ccw = first != null && first.WrapCounterClockwise;
            AppendWrapAroundPeg(path, ref cursor, pegs[0], Mathf.Max(1f, fallbackExtraTurns), ccw);
        }

        path.Add(player2.position);
        return path.ToArray();
    }

    void AppendWrapAroundPeg(List<Vector2> path, ref Vector2 cursor, Transform pegTransform, float extraTurns, bool counterClockwise)
    {
        Collider2D col = GetPegCollider(pegTransform);
        if (col != null)
        {
            AppendWrapAroundCollider(path, ref cursor, col, extraTurns, counterClockwise);
            return;
        }

        Vector2 c = pegTransform.position;
        AppendWrapAroundCircle(path, ref cursor, c, pegRadius + particleRadius, extraTurns, counterClockwise);
    }

    void AppendWrapAroundCollider(List<Vector2> path, ref Vector2 cursor, Collider2D col, float extraTurns, bool counterClockwise)
    {
        Vector2 center = col.bounds.center;
        float reach = col.bounds.extents.magnitude + 1.5f;
        int samples = Mathf.Max(16, wrapRaySamples);
        float skin = particleRadius + 0.02f;

        wrapRingBuffer.Clear();
        for (int i = 0; i < samples; i++)
        {
            float ang = (i / (float)samples) * Mathf.PI * 2f;
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            Vector2 from = center + dir * reach;
            if (TryLinecastCollider(from, center, col, out RaycastHit2D hit))
                wrapRingBuffer.Add(hit.point + hit.normal * skin);
            else
            {
                Vector2 closest = col.ClosestPoint(from);
                Vector2 normal = (from - closest).normalized;
                if (normal.sqrMagnitude < 1e-8f)
                    normal = dir;
                wrapRingBuffer.Add(closest + normal * skin);
            }
        }

        if (wrapRingBuffer.Count == 0)
            return;

        int start = 0;
        float best = float.MaxValue;
        for (int i = 0; i < wrapRingBuffer.Count; i++)
        {
            float d = (wrapRingBuffer[i] - cursor).sqrMagnitude;
            if (d < best)
            {
                best = d;
                start = i;
            }
        }

        path.Add(wrapRingBuffer[start]);
        int turns = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(1f, extraTurns)));
        int steps = wrapRingBuffer.Count * turns;
        int ringCount = wrapRingBuffer.Count;
        int stepDir = counterClockwise ? 1 : -1;
        for (int s = 1; s <= steps; s++)
        {
            int idx = ((start + stepDir * s) % ringCount + ringCount) % ringCount;
            path.Add(wrapRingBuffer[idx]);
        }

        cursor = path[path.Count - 1];
    }

    void AppendWrapAroundCircle(List<Vector2> path, ref Vector2 cursor, Vector2 c, float r, float extraTurns, bool counterClockwise)
    {
        Vector2 p2 = player2.position;

        float entry;
        float exit;
        if (counterClockwise)
        {
            GetTangentAngles(cursor, c, r, out float tInPlus, out _);
            GetTangentAngles(p2, c, r, out float tOutPlus, out _);
            entry = tInPlus;
            float shortSpan = Mathf.Repeat(tOutPlus - entry, Mathf.PI * 2f);
            if (shortSpan < 0.001f)
                shortSpan = Mathf.PI * 2f;
            exit = entry + shortSpan + Mathf.PI * 2f * Mathf.Max(0f, extraTurns);
        }
        else
        {
            GetTangentAngles(cursor, c, r, out _, out float tInMinus);
            GetTangentAngles(p2, c, r, out _, out float tOutMinus);
            entry = tInMinus;
            float shortSpan = Mathf.Repeat(entry - tOutMinus, Mathf.PI * 2f);
            if (shortSpan < 0.001f)
                shortSpan = Mathf.PI * 2f;
            exit = entry - shortSpan - Mathf.PI * 2f * Mathf.Max(0f, extraTurns);
        }

        int arcCount = Mathf.Max(24, Mathf.CeilToInt(Mathf.Abs(exit - entry) / (Mathf.PI * 2f) * 48f));
        path.Add(PointOnCircle(c, r, entry));
        for (int i = 1; i < arcCount; i++)
        {
            float t = i / (float)arcCount;
            path.Add(PointOnCircle(c, r, Mathf.Lerp(entry, exit, t)));
        }
        Vector2 exitPos = PointOnCircle(c, r, exit);
        path.Add(exitPos);
        cursor = exitPos;
    }

    void Simulate(float dt)
    {
        PinEnds();

        for (int i = 1; i < pos.Length - 1; i++)
        {
            Vector2 velocity = (pos[i] - prev[i]) * damping;
            prev[i] = pos[i];
            pos[i] += velocity;
        }

        for (int iter = 0; iter < solverIterations; iter++)
        {
            SatisfyDistanceConstraints();
            PinEnds();
        }

        CollideWithPegs();
        PinEnds();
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

    void ExpandRestLengthIfNeeded()
    {
        if (pos == null || pos.Length < 2)
            return;

        float pathLen = MeasurePathLength();
        if (pathLen <= totalRestLength + 0.001f)
            return;

        if (maximumLength > 0f)
        {
            totalRestLength = Mathf.Min(pathLen, maximumLength);
        }
        else
        {
            totalRestLength = pathLen;
        }

        restLength = totalRestLength / (pos.Length - 1);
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
            if (i == 0)
                pos[i + 1] -= delta * diff;
            else if (i == pos.Length - 2)
                pos[i] += delta * diff;
            else
            {
                Vector2 correction = delta * 0.5f * diff;
                pos[i] += correction;
                pos[i + 1] -= correction;
            }
        }
    }

    void CollideWithPegs()
    {
        float skin = particleRadius;
        for (int pegIndex = 0; pegIndex < pegs.Count; pegIndex++)
        {
            Transform pegTransform = pegs[pegIndex];
            if (pegTransform == null)
                continue;

            Collider2D col = GetPegCollider(pegTransform);
            if (col == null)
            {
                Vector2 c = pegTransform.position;
                float minDist = pegRadius + particleRadius;
                CollideParticlesWithCircle(c, minDist);
                ResolveSegmentIntersectionsCircle(c, minDist);
                continue;
            }

            CollideParticlesWithCollider(col, skin);
            ResolveSegmentIntersectionsCollider(col, skin);
        }
    }

    void CollideParticlesWithCollider(Collider2D col, float skin)
    {
        for (int i = 1; i < pos.Length - 1; i++)
        {
            Vector2 before = pos[i];
            Vector2 after = ResolvePointAgainstCollider(col, before, skin);
            Vector2 delta = after - before;
            if (delta.sqrMagnitude < 1e-12f)
                continue;

            pos[i] = after;
            Vector2 outward = delta.normalized;
            Vector2 vel = pos[i] - prev[i];
            float inward = Vector2.Dot(vel, outward);
            if (inward < 0f)
                prev[i] = pos[i] - (vel - outward * inward);
        }
    }

    Vector2 ResolvePointAgainstCollider(Collider2D col, Vector2 p, float skin)
    {
        if (col.OverlapPoint(p))
        {
            Vector2 center = col.bounds.center;
            Vector2 outward = p - center;
            if (outward.sqrMagnitude < 1e-8f)
                outward = Vector2.right;
            else
                outward.Normalize();

            float reach = col.bounds.extents.magnitude + 2f;
            Vector2 fromOutside = center + outward * reach;

            if (TryLinecastCollider(fromOutside, p, col, out RaycastHit2D hit) ||
                TryLinecastCollider(fromOutside, center, col, out hit))
            {
                Vector2 n = hit.normal.sqrMagnitude > 1e-8f ? hit.normal : outward;
                return hit.point + n * skin;
            }

            Vector2 closestInside = col.ClosestPoint(fromOutside);
            Vector2 n2 = (fromOutside - closestInside).normalized;
            if (n2.sqrMagnitude < 1e-8f)
                n2 = outward;
            return closestInside + n2 * skin;
        }

        Vector2 closest = col.ClosestPoint(p);
        float dist = Vector2.Distance(p, closest);
        if (dist < skin && dist > 1e-8f)
        {
            Vector2 n = (p - closest).normalized;
            return closest + n * skin;
        }

        return p;
    }

    void ResolveSegmentIntersectionsCollider(Collider2D col, float skin)
    {
        for (int i = 0; i < pos.Length - 1; i++)
        {
            Vector2 a = pos[i];
            Vector2 b = pos[i + 1];

            if (TryLinecastCollider(a, b, col, out RaycastHit2D hit) ||
                TryLinecastCollider(b, a, col, out hit))
            {
                Vector2 n = hit.normal;
                if (n.sqrMagnitude < 1e-8f)
                    n = ((a + b) * 0.5f - (Vector2)col.bounds.center).normalized;
                Vector2 correction = n * (skin * segmentCollisionStrength);
                ApplySegmentCorrection(i, correction);
                continue;
            }

            Vector2 mid = (a + b) * 0.5f;
            if (col.OverlapPoint(mid))
            {
                Vector2 resolved = ResolvePointAgainstCollider(col, mid, skin);
                Vector2 correction = (resolved - mid) * segmentCollisionStrength;
                ApplySegmentCorrection(i, correction);
            }
        }
    }

    void ApplySegmentCorrection(int segmentIndex, Vector2 correction)
    {
        bool pinA = segmentIndex == 0;
        bool pinB = segmentIndex + 1 == pos.Length - 1;
        if (!pinA && !pinB)
        {
            ApplyCollisionCorrection(segmentIndex, correction);
            ApplyCollisionCorrection(segmentIndex + 1, correction);
        }
        else if (!pinA)
            ApplyCollisionCorrection(segmentIndex, correction);
        else if (!pinB)
            ApplyCollisionCorrection(segmentIndex + 1, correction);
    }

    void CollideParticlesWithCircle(Vector2 c, float minDist)
    {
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
    }

    void ResolveSegmentIntersectionsCircle(Vector2 center, float radius)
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
            Vector2 pushDirection = distance > 1e-5f ? fromCenter / distance : Vector2.right;
            Vector2 correction = pushDirection * ((radius - distance) * segmentCollisionStrength);
            ApplySegmentCorrection(i, correction);
        }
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
        if (chord < totalRestLength * tautRatio)
            return;

        for (int i = 0; i < pegs.Count; i++)
        {
            if (pegs[i] == null)
                continue;

            Collider2D col = GetPegCollider(pegs[i]);
            if (col != null)
            {
                if (SegmentHitsCollider(p1, p2, col))
                    return;
            }
            else if (SegmentIntersectsCircle(p1, p2, pegs[i].position, pegRadius + clearContactPadding))
            {
                return;
            }

            if (Mathf.Abs(MeasureWinding(pegs[i].position)) > clearWindingRadians)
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
        float pad = particleRadius + clearContactPadding;
        float padSq = pad * pad;

        for (int pegIndex = 0; pegIndex < pegs.Count; pegIndex++)
        {
            if (pegs[pegIndex] == null)
                continue;

            Collider2D col = GetPegCollider(pegs[pegIndex]);
            if (col != null)
            {
                for (int i = 1; i < pos.Length - 1; i++)
                {
                    if (col.OverlapPoint(pos[i]))
                        return true;

                    Vector2 closest = col.ClosestPoint(pos[i]);
                    if ((pos[i] - closest).sqrMagnitude <= padSq)
                        return true;
                }
            }
            else
            {
                Vector2 c = pegs[pegIndex].position;
                float contactSq = (pegRadius + pad) * (pegRadius + pad);
                for (int i = 1; i < pos.Length - 1; i++)
                {
                    if ((pos[i] - c).sqrMagnitude <= contactSq)
                        return true;
                }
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

        EnsureLineRenderer();
        if (line == null)
            return;

        line.enabled = !broken;
        line.positionCount = pos.Length;
        for (int i = 0; i < pos.Length; i++)
            line.SetPosition(i, pos[i]);

        float t = Tension > 0f ? Mathf.InverseLerp(0f, 0.5f, Tension) : 0f;
        Color color = Color.Lerp(ropeColor, tautColor, Mathf.Clamp01(t));
        line.startColor = color;
        line.endColor = color;
    }

    void ApplyTension()
    {
        if (!initialized || broken)
            return;

        float slack = MaximumLength;
        float path = MeasurePathLength();
        float over = path - slack;
        if (over <= 1e-3f)
            return;

        PullEndpoint(player1, 0, over);
        int last = pos.Length - 1;
        PullEndpoint(player2, last, over);
    }

    void PullEndpoint(Rigidbody2D rb, int tipIndex, float overreach)
    {
        if (rb == null)
            return;

        int inwardIndex = tipIndex == 0 ? 1 : tipIndex - 1;
        Vector2 tip = pos[tipIndex];
        Vector2 towardRope = (pos[inwardIndex] - tip).normalized;
        if (towardRope.sqrMagnitude < 1e-6f)
            towardRope = (tipIndex == 0) ? Vector2.left : Vector2.right;

        Vector2 spring = towardRope * (tensionStrength * overreach);

        float alongVelocity = Vector2.Dot(rb.linearVelocity, towardRope);
        Vector2 dampingForce = towardRope * (-tensionDamping * alongVelocity);

        rb.AddForce(spring + dampingForce, ForceMode2D.Force);
    }

    public Vector2 ClampPlayerMove(PlayerController mover, Vector2 from, Vector2 to)
    {
        if (stageSetupMode)
            return to;
        for (int i = 0; i < pegs.Count; i++)
        {
            if (pegs[i] == null)
                continue;

            Collider2D col = GetPegCollider(pegs[i]);
            if (col != null)
            {
                to = ResolvePointAgainstCollider(col, to, 0.35f);
            }
            else
            {
                Vector2 c = pegs[i].position;
                float minDist = pegRadius + 0.35f;
                Vector2 away = to - c;
                if (away.sqrMagnitude < minDist * minDist)
                {
                    Vector2 direction = away.sqrMagnitude > 1e-8f ? away.normalized : ((Vector2)from - c).normalized;
                    if (direction.sqrMagnitude < 1e-8f)
                        direction = Vector2.right;
                    to = c + direction * minDist;
                }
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
                mover.Id == PlayerId.Player1 ? player2.transform : player1.transform, maxReach));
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

    void RemoveMissingPegs() => pegs.RemoveAll(item => item == null);

    Collider2D GetPegCollider(Transform pegTransform)
    {
        Peg peg = pegTransform.GetComponent<Peg>();
        if (peg != null && peg.Collider != null)
            return peg.Collider;
        return pegTransform.GetComponent<Collider2D>();
    }

    bool TryLinecastCollider(Vector2 a, Vector2 b, Collider2D target, out RaycastHit2D hit)
    {
        // Physics2D.Linecast(start, end, contactFilter, results) 사용 (NonAlloc 대체)
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(pegLayer);
        filter.useTriggers = true;

        int count = Physics2D.Linecast(a, b, filter, hitBuffer);
        for (int i = 0; i < count; i++)
        {
            if (hitBuffer[i].collider == target)
            {
                hit = hitBuffer[i];
                return true;
            }
        }
        hit = default;
        return false;
    }

    bool SegmentHitsCollider(Vector2 a, Vector2 b, Collider2D col)
    {
        if (col.OverlapPoint(a) || col.OverlapPoint(b))
            return true;
        return TryLinecastCollider(a, b, col, out _);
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