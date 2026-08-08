using Mono.Cecil;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using UnityEngine.Serialization;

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
    [SerializeField] int segmentCount = 30; // 권장값 20~30 (오차 감쇄 및 성능 최적화)
    [SerializeField] int solverIterations = 4;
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

    [Header("Audio")]
    [SerializeField] AudioClip[] tensionWarningClips;
    [SerializeField] AudioClip[] ropeBreakClips;
    [SerializeField, Range(0f, 1f)] float sfxVolume = 1f;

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

    [Header("Sub-step Acceleration")]
    [SerializeField] int currentSubSteps = 1; // 기본 서브스텝 (평소에는 1)

    [Header("Whip / Snap Pull Effect")]
    [SerializeField] float whipImpulseMultiplier = 15f;

    [Header("LineRenderer")]
    [SerializeField] LineRenderer line;
    [SerializeField] LineRenderer line2;

    [SerializeField] float tensionDeadzone = 0.3f; // 데드존 보정값

    // 정상 상태 배열
    Vector2[] pos;
    Vector2[] prev;

    // 끊어진 상태 배열 (조각 1: Player1 ~ 절단면)
    Vector2[] pos1;
    Vector2[] prev1;

    // 끊어진 상태 배열 (조각 2: 절단면 ~ Player2)
    Vector2[] pos2;
    Vector2[] prev2;

    int breakIndex = -1;

    float restLength;
    float totalRestLength;
    bool cleared;
    bool initialized;
    bool broken;
    bool stageSetupMode;
    bool tensionWarningActive;

    AudioSource sfxSource;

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

// 접힌/겹친 밧줄을 무시하고, 실제로 당겨야 하는 최소 길이(직선 + Peg 감김 호) 기준 장력을 계산한다.
    public float Tension
    {
        get
        {
            if (broken || pos == null || pos.Length < 2) return 0f;

            float span = MeasureTautSpanLength();

            return Mathf.Max(0f, span - MaximumLength - tensionDeadzone);
        }
    }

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

    /// <summary>
    /// 채찍처럼 당겨둔 힘을 반대쪽 끝단 오브젝트에 순간적으로 폭발시키며 끌어오는 함수
    /// </summary>
    public void TriggerWhipSnapPull(Rigidbody2D targetRb)
    {
        if (pos == null || pos.Length < 2 || targetRb == null)
            return;

        int lastIdx = pos.Length - 1;
        Vector2 tipPos = pos[lastIdx];
        Vector2 innerPos = pos[lastIdx - 1];

        Vector2 pullDirection = (innerPos - tipPos).normalized;
        if (pullDirection.sqrMagnitude < 1e-6f)
            pullDirection = (pos[0] - tipPos).normalized;

        Vector2 particleVelocity = (pos[lastIdx] - prev[lastIdx]);
        Vector2 snapForce = (pullDirection * 10f + particleVelocity * 5f) * whipImpulseMultiplier;

        targetRb.AddForce(snapForce, ForceMode2D.Impulse);

        Vector2 ropeImpulse = (pullDirection * 5f + particleVelocity * 0.5f) * (whipImpulseMultiplier * 0.1f);
        pos[lastIdx] += ropeImpulse;
        prev[lastIdx] -= ropeImpulse;

        if (lastIdx > 0)
        {
            pos[lastIdx - 1] += ropeImpulse * 0.5f;
            prev[lastIdx - 1] -= ropeImpulse * 0.5f;
        }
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

    public void BeginStageSetup()
    {
        stageSetupMode = true;
        cleared = false;
        broken = false;
        tensionWarningActive = false;
        if (line != null)
            line.enabled = true;
    }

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
        breakIndex = Mathf.Clamp(pos.Length / 2, 1, pos.Length - 2);

        int len1 = breakIndex + 1;
        pos1 = new Vector2[len1];
        prev1 = new Vector2[len1];
        System.Array.Copy(pos, 0, pos1, 0, len1);
        System.Array.Copy(prev, 0, prev1, 0, len1);

        int len2 = pos.Length - breakIndex;
        pos2 = new Vector2[len2];
        prev2 = new Vector2[len2];
        System.Array.Copy(pos, breakIndex, pos2, 0, len2);
        System.Array.Copy(prev, breakIndex, prev2, 0, len2);

        PlayRopeBreakSounds();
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
        if (Application.isPlaying)
            EnsureSfxSource();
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
        if (!Application.isPlaying || !initialized)
            return;

        if (cleared && !stageSetupMode && !broken)
            return;

        Simulate(Time.fixedDeltaTime);

        if (!broken)
        {
            if (!stageSetupMode)
            {
                ApplyTension();
                CheckClear();
            }
        }
    }

    void LateUpdate()
    {
        if (!Application.isPlaying || !initialized)
            return;

        DrawRope();
    }

    void OnDrawGizmos()
    {
        if (!Application.isPlaying && previewInSceneView && IsPreviewDirty())
            RefreshScenePreview(force: false);

        if (!showSegmentGizmos)
            return;

        if (!broken && pos != null && pos.Length > 0)
        {
            DrawGizmosForArray(pos);
        }
        else if (broken)
        {
            if (pos1 != null && pos1.Length > 0) DrawGizmosForArray(pos1);
            if (pos2 != null && pos2.Length > 0) DrawGizmosForArray(pos2);
        }
    }

    void DrawGizmosForArray(Vector2[] targetPos)
    {
        for (int i = 0; i < targetPos.Length; i++)
        {
            bool endpoint = i == 0 || i == targetPos.Length - 1;
            Gizmos.color = endpoint ? segmentEndpointColor : segmentGizmoColor;
            Gizmos.DrawSphere(targetPos[i], endpoint ? segmentGizmoRadius * 1.25f : segmentGizmoRadius);
        }

        Gizmos.color = segmentGizmoColor;
        for (int i = 0; i < targetPos.Length - 1; i++)
            Gizmos.DrawLine(targetPos[i], targetPos[i + 1]);
    }

    void EnsureLineRenderer()
    {
        if (line == null)
            line = GetComponent<LineRenderer>();
        if (line == null)
            return;
        if (line2 == null)
        {
            LineRenderer[] allLines = GetComponentsInChildren<LineRenderer>();
            foreach (var lr in allLines)
            {
                if (lr != line)
                {
                    line2 = lr;
                    break;
                }
            }
        }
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

    // [수정] maximumLength 강제 압축 버그를 수정한 BuildRope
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

        // 💡 [수정] maximumLength로 pathLength를 자르지 않고 실제 배치 거리를 그대로 유지합니다.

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
        path.Add(player2.position);
        return path.ToArray();
    }

    void Simulate(float dt)
    {
        int steps = Mathf.Max(1, currentSubSteps);
        float subDt = dt / steps;

        for (int s = 0; s < steps; s++)
        {
            if (!broken)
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
                    SatisfyDistanceConstraints(pos, isBrokenSplit: false, isFirstPiece: true);
                    PinEnds();
                }

                CollideWithPegs(pos);
                PinEnds();

                if (stageSetupMode)
                {
                    ExpandRestLengthIfNeeded();
                }
            }
            else
            {
                if (player1 != null) pos1[0] = player1.position;

                for (int i = 1; i < pos1.Length; i++)
                {
                    Vector2 velocity = (pos1[i] - prev1[i]) * damping;
                    prev1[i] = pos1[i];
                    pos1[i] += velocity;
                }

                for (int iter = 0; iter < solverIterations; iter++)
                {
                    SatisfyDistanceConstraints(pos1, isBrokenSplit: true, isFirstPiece: true);
                    if (player1 != null) pos1[0] = player1.position;
                }

                CollideWithPegs(pos1);
                if (player1 != null) pos1[0] = player1.position;

                int lastIdx2 = pos2.Length - 1;
                if (player2 != null) pos2[lastIdx2] = player2.position;

                for (int i = 0; i < lastIdx2; i++)
                {
                    Vector2 velocity = (pos2[i] - prev2[i]) * damping;
                    prev2[i] = pos2[i];
                    pos2[i] += velocity;
                }

                for (int iter = 0; iter < solverIterations; iter++)
                {
                    SatisfyDistanceConstraints(pos2, isBrokenSplit: true, isFirstPiece: false);
                    if (player2 != null) pos2[lastIdx2] = player2.position;
                }

                CollideWithPegs(pos2);
                if (player2 != null) pos2[lastIdx2] = player2.position;
            }
        }
    }

    public void SetSubStepMultiplier(int subSteps)
    {
        currentSubSteps = Mathf.Max(1, subSteps);
    }

    void PinEnds()
    {
        if (player1 != null)
        {
            Vector2 p1 = player1.position;
            pos[0] = p1;
            prev[0] = p1;
        }
        if (player2 != null)
        {
            Vector2 p2 = player2.position;
            int last = pos.Length - 1;
            pos[last] = p2;
            prev[last] = p2;
        }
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

    void SatisfyDistanceConstraints(Vector2[] targetPos, bool isBrokenSplit, bool isFirstPiece)
    {
        for (int i = 0; i < targetPos.Length - 1; i++)
        {
            Vector2 delta = targetPos[i + 1] - targetPos[i];
            float dist = delta.magnitude;
            if (dist < 1e-6f)
                continue;

            float diff = (dist - restLength) / dist;

            bool isFixedStart = (!isBrokenSplit && i == 0) || (isBrokenSplit && isFirstPiece && i == 0);
            bool isFixedEnd = (!isBrokenSplit && i == targetPos.Length - 2) || (isBrokenSplit && !isFirstPiece && i == targetPos.Length - 2);

            if (isFixedStart)
            {
                targetPos[i + 1] -= delta * diff;
            }
            else if (isFixedEnd)
            {
                targetPos[i] += delta * diff;
            }
            else
            {
                Vector2 correction = delta * 0.5f * diff;
                targetPos[i] += correction;
                targetPos[i + 1] -= correction;
            }
        }
    }

    void CollideWithPegs(Vector2[] targetPos)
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
                CollideParticlesWithCircle(targetPos, c, minDist);
                ResolveSegmentIntersectionsCircle(targetPos, c, minDist);
                continue;
            }

            CollideParticlesWithCollider(targetPos, col, skin);
            ResolveSegmentIntersectionsCollider(targetPos, col, skin);
        }
    }

    void CollideParticlesWithCollider(Vector2[] targetPos, Collider2D col, float skin)
    {
        bool isP1 = !broken || targetPos == pos1;
        bool isP2 = !broken || targetPos == pos2;
        int startIndex = (broken && isP2) ? 0 : 1;
        int endIndex = (broken && isP1) ? targetPos.Length : targetPos.Length - 1;

        for (int i = startIndex; i < endIndex; i++)
        {
            Vector2 before = targetPos[i];
            Vector2 after = ResolvePointAgainstCollider(col, before, skin);
            Vector2 delta = after - before;
            if (delta.sqrMagnitude < 1e-12f)
                continue;

            targetPos[i] = after;
            Vector2 outward = delta.normalized;

            if (!broken)
            {
                Vector2 vel = targetPos[i] - prev[i];
                Vector2 tangent = new Vector2(-outward.y, outward.x);
                float tangentVel = Vector2.Dot(vel, tangent);
                float inward = Vector2.Dot(vel, outward);
                if (inward < 0f)
                    prev[i] = targetPos[i] - (tangent * tangentVel * 1.0f);
            }
            else if (targetPos == pos1)
            {
                Vector2 vel = targetPos[i] - prev1[i];
                Vector2 tangent = new Vector2(-outward.y, outward.x);
                float tangentVel = Vector2.Dot(vel, tangent);
                float inward = Vector2.Dot(vel, outward);
                if (inward < 0f)
                    prev1[i] = targetPos[i] - (tangent * tangentVel * 1.0f);
            }
            else
            {
                Vector2 vel = targetPos[i] - prev2[i];
                Vector2 tangent = new Vector2(-outward.y, outward.x);
                float tangentVel = Vector2.Dot(vel, tangent);
                float inward = Vector2.Dot(vel, outward);
                if (inward < 0f)
                    prev2[i] = targetPos[i] - (tangent * tangentVel * 1.0f);
            }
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

    void ResolveSegmentIntersectionsCollider(Vector2[] targetPos, Collider2D col, float skin)
    {
        for (int i = 0; i < targetPos.Length - 1; i++)
        {
            Vector2 a = targetPos[i];
            Vector2 b = targetPos[i + 1];

            if (TryLinecastCollider(a, b, col, out RaycastHit2D hit) ||
                TryLinecastCollider(b, a, col, out hit))
            {
                Vector2 n = hit.normal;
                if (n.sqrMagnitude < 1e-8f)
                    n = ((a + b) * 0.5f - (Vector2)col.bounds.center).normalized;
                Vector2 correction = n * (skin * segmentCollisionStrength);
                ApplySegmentCorrection(targetPos, i, correction);
                continue;
            }

            Vector2 mid = (a + b) * 0.5f;
            if (col.OverlapPoint(mid))
            {
                Vector2 resolved = ResolvePointAgainstCollider(col, mid, skin);
                Vector2 correction = (resolved - mid) * segmentCollisionStrength;
                ApplySegmentCorrection(targetPos, i, correction);
            }
        }
    }

    void ApplySegmentCorrection(Vector2[] targetPos, int segmentIndex, Vector2 correction)
    {
        bool isP1 = !broken || targetPos == pos1;
        bool isP2 = !broken || targetPos == pos2;

        bool pinA = (!broken && segmentIndex == 0) || (broken && isP1 && segmentIndex == 0);
        bool pinB = (!broken && segmentIndex + 1 == targetPos.Length - 1) || (broken && isP2 && segmentIndex + 1 == targetPos.Length - 1);

        if (!pinA && !pinB)
        {
            ApplyCollisionCorrection(targetPos, segmentIndex, correction);
            ApplyCollisionCorrection(targetPos, segmentIndex + 1, correction);
        }
        else if (!pinA)
            ApplyCollisionCorrection(targetPos, segmentIndex, correction);
        else if (!pinB)
            ApplyCollisionCorrection(targetPos, segmentIndex + 1, correction);
    }

    void CollideParticlesWithCircle(Vector2[] targetPos, Vector2 c, float minDist)
    {
        bool isP1 = !broken || targetPos == pos1;
        bool isP2 = !broken || targetPos == pos2;
        int startIndex = (broken && isP2) ? 0 : 1;
        int endIndex = (broken && isP1) ? targetPos.Length : targetPos.Length - 1;

        for (int i = startIndex; i < endIndex; i++)
        {
            Vector2 to = targetPos[i] - c;
            float d = to.magnitude;
            if (d < minDist && d > 1e-6f)
            {
                targetPos[i] = c + to / d * minDist;
                Vector2 outward = to / d;

                if (!broken)
                {
                    Vector2 vel = targetPos[i] - prev[i];
                    Vector2 tangent = new Vector2(-outward.y, outward.x);
                    float tangentVel = Vector2.Dot(vel, tangent);
                    float inward = Vector2.Dot(vel, outward);
                    if (inward < 0f)
                        prev[i] = targetPos[i] - (tangent * tangentVel * 0.95f);
                }
                else if (targetPos == pos1)
                {
                    Vector2 vel = targetPos[i] - prev1[i];
                    Vector2 tangent = new Vector2(-outward.y, outward.x);
                    float tangentVel = Vector2.Dot(vel, tangent);
                    float inward = Vector2.Dot(vel, outward);
                    if (inward < 0f)
                        prev1[i] = targetPos[i] - (tangent * tangentVel * 0.95f);
                }
                else
                {
                    Vector2 vel = targetPos[i] - prev2[i];
                    Vector2 tangent = new Vector2(-outward.y, outward.x);
                    float tangentVel = Vector2.Dot(vel, tangent);
                    float inward = Vector2.Dot(vel, outward);
                    if (inward < 0f)
                        prev2[i] = targetPos[i] - (tangent * tangentVel * 0.95f);
                }
            }
            else if (d <= 1e-6f)
            {
                targetPos[i] = c + Vector2.right * minDist;
            }
        }
    }

    void ResolveSegmentIntersectionsCircle(Vector2[] targetPos, Vector2 center, float radius)
    {
        float radiusSq = radius * radius;
        for (int i = 0; i < targetPos.Length - 1; i++)
        {
            Vector2 a = targetPos[i];
            Vector2 b = targetPos[i + 1];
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
            ApplySegmentCorrection(targetPos, i, correction);
        }
    }

    void ApplyCollisionCorrection(Vector2[] targetPos, int particleIndex, Vector2 correction)
    {
        targetPos[particleIndex] += correction;
        if (!broken)
        {
            prev[particleIndex] += correction;
        }
        else if (targetPos == pos1)
        {
            prev1[particleIndex] += correction;
        }
        else
        {
            prev2[particleIndex] += correction;
        }
    }

    void CheckClear()
    {
        if (cleared || broken)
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
        EnsureLineRenderer();
        if (line == null)
            return;

        float tension = Tension;
        float t = tension > 0f ? Mathf.InverseLerp(0f, 0.2f, tension) : 0f;
        Color color = Color.Lerp(ropeColor, tautColor, Mathf.Clamp01(t));
        UpdateTensionWarningSound(tension);

        if (!broken)
        {
            if (pos == null || pos.Length < 2) return;
            line.enabled = true;
            if (line2 != null) line2.enabled = false;

            line.positionCount = pos.Length;
            for (int i = 0; i < pos.Length; i++)
            {
                line.SetPosition(i, pos[i]);
            }

            line.startColor = color;
            line.endColor = color;
        }
        else
        {
            if (pos1 != null && pos1.Length >= 2)
            {
                line.enabled = true;
                line.positionCount = pos1.Length;
                for (int i = 0; i < pos1.Length; i++)
                {
                    line.SetPosition(i, pos1[i]);
                }
                line.startColor = color;
                line.endColor = color;
            }
            else
            {
                line.enabled = false;
            }

            if (line2 != null && pos2 != null && pos2.Length >= 2)
            {
                line2.enabled = true;
                line2.positionCount = pos2.Length;
                for (int i = 0; i < pos2.Length; i++)
                {
                    line2.SetPosition(i, pos2[i]);
                }
                line2.startColor = color;
                line2.endColor = color;
            }
            else if (line2 != null)
            {
                line2.enabled = false;
            }
        }
    }

    void UpdateTensionWarningSound(float tension)
    {
        if (broken || stageSetupMode)
        {
            tensionWarningActive = false;
            return;
        }

        if (!tensionWarningActive && tension >= 0.1f)
        {
            AudioClip clip = GetRandomClip(tensionWarningClips);
            if (clip != null)
            {
                EnsureSfxSource();
                sfxSource.PlayOneShot(clip, sfxVolume);
            }
            tensionWarningActive = true;
        }
        else if (tensionWarningActive && tension <= 0.02f)
        {
            tensionWarningActive = false;
        }
    }

    void PlayRopeBreakSounds()
    {
        if (ropeBreakClips == null || ropeBreakClips.Length == 0)
            return;

        EnsureSfxSource();
        for (int i = 0; i < ropeBreakClips.Length; i++)
        {
            if (ropeBreakClips[i] != null)
                sfxSource.PlayOneShot(ropeBreakClips[i], sfxVolume);
        }
    }

    void EnsureSfxSource()
    {
        if (sfxSource != null)
            return;

        sfxSource = GetComponent<AudioSource>();
        if (sfxSource == null)
            sfxSource = gameObject.AddComponent<AudioSource>();

        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
    }

    static AudioClip GetRandomClip(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0)
            return null;

        int startIndex = Random.Range(0, clips.Length);
        for (int offset = 0; offset < clips.Length; offset++)
        {
            AudioClip clip = clips[(startIndex + offset) % clips.Length];
            if (clip != null)
                return clip;
        }

        return null;
    }

    // [수정] 오직 장력(Pull) 연산만 물리적으로 가하도록 보정된 ApplyTension
    void ApplyTension()
    {
        if (!initialized || broken)
            return;

        float span = MeasureTautSpanLength();

        float slack = MaximumLength;
        float over = span - slack;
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

    // [수정] 이동 제한(FindAllowedEndpoint)을 지우고 장력 중심의 이동 처리를 적용한 ClampPlayerMove
    public Vector2 ClampPlayerMove(PlayerController mover, Vector2 from, Vector2 to)
    {
        if (stageSetupMode || broken)
            return to;

        // 기둥(Peg) 콜라이더 충돌 처리 유지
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

        // 한계 길이에 도달했을 때 이벤트를 호출해 상태를 알려주되, 
        // 좌표를 강제로 자르던 FindAllowedEndpoint 연산은 적용하지 않고 
        // ApplyTension()에서 가해지는 힘으로 자연스럽게 제어되도록 합니다.
        if (requestedPathLength > maxReach && requestedPathLength >= currentPathLength)
        {
            float directDistance = Vector2.Distance(pos[0], pos[pos.Length - 1]);
            bool isTaut = (directDistance / currentPathLength) >= tautRatio;

            if (isTaut)
            {
                LengthLimitReached?.Invoke(new RopeLimitContext(mover, from, to,
                    mover.Id == PlayerId.Player1 ? player2.transform : player1.transform, maxReach));
            }
        }

        return to;
    }

    float MeasurePathLength()
    {
        if (broken)
        {
            float len = 0f;
            if (pos1 != null)
                for (int i = 0; i < pos1.Length - 1; i++) len += Vector2.Distance(pos1[i], pos1[i + 1]);
            if (pos2 != null)
                for (int i = 0; i < pos2.Length - 1; i++) len += Vector2.Distance(pos2[i], pos2[i + 1]);
            return len;
        }

        if (pos == null || pos.Length < 2)
            return 0f;

        float length = 0f;
        for (int i = 0; i < pos.Length - 1; i++)
            length += Vector2.Distance(pos[i], pos[i + 1]);
        return length;
    }

    // 접힌(주름진) 구간은 직선으로 압축하고, Peg에 실제로 감긴 구간만 남겨
    // "끈을 끝까지 당겼을 때" 필요한 최소(taut) 길이를 계산한다.
    float MeasureTautSpanLength()
    {
        if (pos == null || pos.Length < 2)
            return 0f;

        var kept = new List<Vector2>(pos.Length);
        kept.Add(pos[0]);

        int scanned = 1;
        while (scanned < pos.Length)
        {
            Vector2 basePt = kept[kept.Count - 1];
            int best = scanned;

            for (int j = scanned; j < pos.Length; j++)
            {
                if (SegmentHitsAnyPeg(basePt, pos[j]))
                    break;
                best = j;
            }

            if (best > scanned)
            {
                kept.Add(pos[best]);
                scanned = best + 1;
            }
            else
            {
                kept.Add(pos[scanned]);
                scanned++;
            }
        }

        float length = 0f;
        for (int i = 0; i < kept.Count - 1; i++)
            length += Vector2.Distance(kept[i], kept[i + 1]);
        return length;
    }

    bool SegmentHitsAnyPeg(Vector2 a, Vector2 b)
    {
        for (int i = 0; i < pegs.Count; i++)
        {
            if (pegs[i] == null)
                continue;

            Collider2D col = GetPegCollider(pegs[i]);
            if (col != null)
            {
                if (SegmentHitsCollider(a, b, col))
                    return true;
            }
            else if (SegmentIntersectsCircle(a, b, pegs[i].position, pegRadius + clearContactPadding))
            {
                return true;
            }
        }
        return false;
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
