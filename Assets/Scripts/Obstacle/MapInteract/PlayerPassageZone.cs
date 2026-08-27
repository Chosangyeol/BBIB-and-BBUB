using System.Collections.Generic;
using UnityEngine;

public enum EPlayerPassageTarget
{
    Player1,
    Player2
}

/// <summary>
/// 지정된 플레이어만 통과할 수 있는 충돌 구역입니다.
/// 허용되지 않은 플레이어는 일반 Collider에 막힙니다.
/// </summary>
public class PlayerPassageZone : MonoBehaviour
{
    [SerializeField] EPlayerPassageTarget allowedPlayer = EPlayerPassageTarget.Player1;
    [SerializeField] Collider2D[] barrierColliders;

    readonly List<CollisionPair> ignoredCollisionPairs = new();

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

    public void RefreshPlayerCollisions()
    {
        RestoreIgnoredCollisions();

        PlayerController[] players = FindObjectsByType<PlayerController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (PlayerController player in players)
            ApplyPlayerCollision(player);

        IgnoreTrashCollisions();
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

    void IgnoreTrashCollisions()
    {
        if (barrierColliders == null || barrierColliders.Length == 0)
            return;

        ScoreTrashBase[] trashList = FindObjectsByType<ScoreTrashBase>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (ScoreTrashBase trash in trashList)
        {
            if (trash == null)
                continue;

            Collider2D[] trashColliders = trash.GetComponentsInChildren<Collider2D>(true);
            foreach (Collider2D barrier in barrierColliders)
            {
                if (barrier == null || barrier.isTrigger)
                    continue;

                foreach (Collider2D trashCollider in trashColliders)
                {
                    if (trashCollider == null || trashCollider.isTrigger)
                        continue;

                    Physics2D.IgnoreCollision(barrier, trashCollider, true);
                    ignoredCollisionPairs.Add(new CollisionPair(barrier, trashCollider));
                }
            }
        }
    }

    void OnDisable()
    {
        RestoreIgnoredCollisions();
    }

    void OnValidate()
    {
        if (barrierColliders == null || barrierColliders.Length == 0)
            barrierColliders = GetComponentsInChildren<Collider2D>(true);
    }
}
