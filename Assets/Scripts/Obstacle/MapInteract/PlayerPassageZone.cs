using System.Collections.Generic;
using UnityEngine;

public enum EPlayerPassageTarget
{
    Player1,
    Player2
}

/// <summary>
/// 지정된 플레이어만 통과할 수 있는 충돌 구역입니다.
/// Barrier Colliders는 Is Trigger가 꺼진 Collider를 지정해야 합니다.
/// </summary>
public class PlayerPassageZone : MonoBehaviour
{
    [SerializeField] EPlayerPassageTarget allowedPlayer = EPlayerPassageTarget.Player1;
    [SerializeField] Collider2D[] barrierColliders;

    [Header("Disallowed Player")]
    [SerializeField] bool killDisallowedPlayer = true;
    [SerializeField] string deathMessage = "이 구역은 해당 플레이어가 지나갈 수 없습니다.";

    readonly List<CollisionPair> ignoredCollisionPairs = new();
    bool deathRequested;

    struct CollisionPair
    {
        public Collider2D Barrier;
        public Collider2D Player;

        public CollisionPair(Collider2D barrier, Collider2D player)
        {
            Barrier = barrier;
            Player = player;
        }
    }

    void Awake()
    {
        if (barrierColliders == null || barrierColliders.Length == 0)
            barrierColliders = GetComponentsInChildren<Collider2D>(true);
    }

    void Start()
    {
        RefreshPlayerCollisions();
    }

    /// <summary>
    /// 플레이어가 런타임에 생성되거나 허용 대상을 변경했을 때 다시 호출합니다.
    /// </summary>
    public void RefreshPlayerCollisions()
    {
        RestoreIgnoredCollisions();

        PlayerController[] players = FindObjectsByType<PlayerController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (PlayerController player in players)
            ApplyPlayerCollision(player);
    }

    public void ApplyPlayerCollision(PlayerController player)
    {
        if (player == null || !IsAllowedPlayer(player))
            return;

        Collider2D[] playerColliders = player.GetComponentsInChildren<Collider2D>(true);

        foreach (Collider2D barrier in barrierColliders)
        {
            if (barrier == null || barrier.isTrigger)
                continue;

            foreach (Collider2D playerCollider in playerColliders)
            {
                if (playerCollider == null || playerCollider.isTrigger)
                    continue;

                Physics2D.IgnoreCollision(barrier, playerCollider, true);
                ignoredCollisionPairs.Add(new CollisionPair(barrier, playerCollider));
            }
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        TryKillDisallowedPlayer(collision.collider);
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        TryKillDisallowedPlayer(collision);
    }

    void TryKillDisallowedPlayer(Collider2D collision)
    {
        if (!killDisallowedPlayer || deathRequested || collision == null)
            return;

        PlayerController player = collision.GetComponentInParent<PlayerController>();
        if (player == null || IsAllowedPlayer(player))
            return;

        if (CanvasIngame.Instance == null)
        {
            Debug.LogWarning("CanvasIngame가 없어 사망 처리를 실행할 수 없습니다.", this);
            return;
        }

        deathRequested = true;
        CanvasIngame.Instance.Death(deathMessage);
    }

    bool IsAllowedPlayer(PlayerController player)
    {
        return allowedPlayer == EPlayerPassageTarget.Player1
            ? player.Id == PlayerId.Player1
            : player.Id == PlayerId.Player2;
    }

    void RestoreIgnoredCollisions()
    {
        foreach (CollisionPair pair in ignoredCollisionPairs)
        {
            if (pair.Barrier != null && pair.Player != null)
                Physics2D.IgnoreCollision(pair.Barrier, pair.Player, false);
        }

        ignoredCollisionPairs.Clear();
    }

    void OnDisable()
    {
        RestoreIgnoredCollisions();
        deathRequested = false;
    }

    void OnValidate()
    {
        if (barrierColliders == null || barrierColliders.Length == 0)
            barrierColliders = GetComponentsInChildren<Collider2D>(true);
    }
}
