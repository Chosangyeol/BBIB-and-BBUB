using UnityEngine;

public enum EObstacleType
{
    NormalObstacle,
    RotateAsteroid,
    MoveAsteroid,
    TrashBundle,
    SleepingMonster
}

public enum EEffectToPlayer
{
    None = 0,
    Slow,
    Knockback,
    Kill
}

public enum EEffectToRope
{
    None = 0,
    Wrap,
    Pull,
    Cut
}

public class ObstacleInfo : MonoBehaviour
{
    [SerializeField] string obstacleId;
    [SerializeField] EObstacleType obstacleType;
    [SerializeField] EEffectToPlayer effectToPlayer;
    [SerializeField] EEffectToRope effectToRope;

    public string Id => obstacleId;
    public EObstacleType Type => obstacleType;
    public EEffectToPlayer PlayerEffect => effectToPlayer;
    public EEffectToRope RopeEffect => effectToRope;

}
