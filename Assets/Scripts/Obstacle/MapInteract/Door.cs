using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class Door : MonoBehaviour
{
    [SerializeField] bool isOpen;

    [Tooltip("기존 프리팹 호환을 위해 두 오브젝트를 유지합니다. 두 오브젝트는 함께 사라집니다.")]
    [SerializeField] GameObject door1;
    [SerializeField] GameObject door2;

    [Header("Fade")]
    [FormerlySerializedAs("OpenSpeed")]
    [SerializeField, Min(0f)] float openSpeed = 2f;
    [SerializeField, Min(0f)] float closeSpeed = 2f;
    [SerializeField, Range(0f, 1f)] float colliderDisableAlpha = 0.05f;
    [SerializeField, Range(0f, 1f)] float colliderEnableAlpha = 0.5f;

    readonly List<SpriteRenderer> renderers = new();
    readonly List<Color> originalColors = new();
    readonly List<Collider2D> colliders = new();

    float visibility;
    bool collidersEnabled;

    void Awake()
    {
        CacheDoorComponents();

        visibility = isOpen ? 0f : 1f;
        ApplyVisibility();
        SetCollidersEnabled(!isOpen);
    }

    void Update()
    {
        float targetVisibility = isOpen ? 0f : 1f;
        float speed = isOpen ? openSpeed : closeSpeed;

        visibility = Mathf.MoveTowards(
            visibility,
            targetVisibility,
            speed * Time.deltaTime
        );

        ApplyVisibility();
        UpdateColliderState();
    }

    public void OpenDoor()
    {
        isOpen = true;
    }

    public void CloseDoor()
    {
        isOpen = false;
    }

    void CacheDoorComponents()
    {
        renderers.Clear();
        originalColors.Clear();
        colliders.Clear();

        var rendererSet = new HashSet<SpriteRenderer>();
        var colliderSet = new HashSet<Collider2D>();

        CacheComponentsFrom(door1, rendererSet, colliderSet);
        CacheComponentsFrom(door2, rendererSet, colliderSet);

        // 별도 Door 오브젝트를 지정하지 않은 경우 현재 오브젝트 전체를 사용한다.
        if (rendererSet.Count == 0)
            CacheComponentsFrom(gameObject, rendererSet, colliderSet);

        foreach (SpriteRenderer targetRenderer in rendererSet)
        {
            renderers.Add(targetRenderer);
            originalColors.Add(targetRenderer.color);
        }

        colliders.AddRange(colliderSet);
    }

    static void CacheComponentsFrom(
        GameObject target,
        HashSet<SpriteRenderer> rendererSet,
        HashSet<Collider2D> colliderSet)
    {
        if (target == null)
            return;

        foreach (SpriteRenderer targetRenderer in
                 target.GetComponentsInChildren<SpriteRenderer>(true))
        {
            rendererSet.Add(targetRenderer);
        }

        foreach (Collider2D targetCollider in
                 target.GetComponentsInChildren<Collider2D>(true))
        {
            colliderSet.Add(targetCollider);
        }
    }

    void ApplyVisibility()
    {
        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] == null)
                continue;

            Color color = originalColors[i];
            color.a *= visibility;
            renderers[i].color = color;
        }
    }

    void UpdateColliderState()
    {
        if (isOpen && collidersEnabled && visibility <= colliderDisableAlpha)
        {
            SetCollidersEnabled(false);
        }
        else if (!isOpen && !collidersEnabled && visibility >= colliderEnableAlpha)
        {
            SetCollidersEnabled(true);
        }
    }

    void SetCollidersEnabled(bool enabledState)
    {
        collidersEnabled = enabledState;

        foreach (Collider2D targetCollider in colliders)
        {
            if (targetCollider != null)
                targetCollider.enabled = enabledState;
        }
    }

    void OnValidate()
    {
        openSpeed = Mathf.Max(0f, openSpeed);
        closeSpeed = Mathf.Max(0f, closeSpeed);
        colliderDisableAlpha = Mathf.Clamp01(colliderDisableAlpha);
        colliderEnableAlpha = Mathf.Clamp01(colliderEnableAlpha);

        if (colliderEnableAlpha < colliderDisableAlpha)
            colliderEnableAlpha = colliderDisableAlpha;
    }
}
