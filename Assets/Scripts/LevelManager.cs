using UnityEngine;

/// <summary>Connects scene-authored managers. This component never creates gameplay objects.</summary>
public class LevelManager : MonoBehaviour
{
    [Header("Scene Managers")]
    [SerializeField] PegManager pegManager;
    [SerializeField] PlayerManager playerManager;
    [SerializeField] GameManager gameManager;
    [SerializeField] RopeSystem rope;

    public PegManager PegManager => pegManager;
    public PlayerManager PlayerManager => playerManager;
    public RopeSystem Rope => rope;

    void Awake()
    {
        if (pegManager == null || playerManager == null || gameManager == null || rope == null)
        {
            Debug.LogError("LevelManager scene references are incomplete.", this);
            enabled = false;
            return;
        }

        SyncPegs();
        playerManager.BindRope(rope);
        gameManager.Bind(rope);
        pegManager.PegsChanged += SyncPegs;
    }

    void OnDestroy()
    {
        if (pegManager != null)
            pegManager.PegsChanged -= SyncPegs;
    }

    void SyncPegs()
    {
        rope.SetPegs(pegManager.Pegs);
        rope.SetPegRadius(pegManager.PegRadius);
    }
}
