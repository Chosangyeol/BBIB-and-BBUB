using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public enum EDoorOpenType
{
    Slide,
    Fade
}

public class Door : MonoBehaviour
{
    [SerializeField] bool isOpen;
    [SerializeField] EDoorOpenType openType = EDoorOpenType.Fade;

    [Header("Interaction Target Visual")]
    [SerializeField] SpriteRenderer interactionSpriteRenderer;
    [Tooltip("Player1, Player2, Both 순서로 Sprite를 지정합니다.")]
    [SerializeField] Sprite[] interactionSprites = new Sprite[3];

    [Header("Slide")]
    [SerializeField] Transform leftDoor;
    [SerializeField] Transform rightDoor;
    [SerializeField] Vector3 leftOpenOffset = Vector3.left;
    [SerializeField] Vector3 rightOpenOffset = Vector3.right;
    [SerializeField, Min(0f)] float slideSpeed = 2f;

    [Header("Fade")]
    [FormerlySerializedAs("doorObject")]
    [FormerlySerializedAs("door1")]
    [SerializeField] GameObject fadeDoorObject;
    [FormerlySerializedAs("OpenSpeed")]
    [SerializeField, Min(0f)] float fadeOpenSpeed = 2f;
    [SerializeField, Min(0f)] float fadeCloseSpeed = 2f;
    [SerializeField, Range(0f, 1f)] float colliderDisableAlpha = 0.05f;
    [SerializeField, Range(0f, 1f)] float colliderEnableAlpha = 0.5f;

    readonly List<SpriteRenderer> renderers = new();
    readonly List<Color> originalColors = new();
    readonly List<Collider2D> colliders = new();
    readonly HashSet<ButtonInteract> activeButtons = new();

    Vector3 leftClosedPosition;
    Vector3 rightClosedPosition;
    float visibility;
    bool collidersEnabled;

    void Awake()
    {
        if (leftDoor != null)
            leftClosedPosition = leftDoor.localPosition;

        if (rightDoor != null)
            rightClosedPosition = rightDoor.localPosition;

        CacheDoorComponents();

        visibility = isOpen ? 0f : 1f;
        ApplyInitialState();
    }

    void Update()
    {
        if (openType == EDoorOpenType.Slide)
            UpdateSlideDoor();
        else
            UpdateFadeDoor();
    }

    public void OpenDoor()
    {
        isOpen = true;
    }

    public void CloseDoor()
    {
        isOpen = false;
    }

    public void PressButton(ButtonInteract button)
    {
        if (button == null)
            return;

        activeButtons.Add(button);
        isOpen = true;
    }

    public void ReleaseButton(ButtonInteract button)
    {
        if (button == null)
            return;

        activeButtons.Remove(button);
        if (activeButtons.Count == 0)
            isOpen = false;
    }

    public void SetInteractionTargetVisual(EPlayerInteractionTarget interactionTarget)
    {
        if (interactionSpriteRenderer == null)
            interactionSpriteRenderer = GetComponentInChildren<SpriteRenderer>();

        int spriteIndex = (int)interactionTarget;
        if (interactionSpriteRenderer == null ||
            interactionSprites == null ||
            spriteIndex < 0 ||
            spriteIndex >= interactionSprites.Length ||
            interactionSprites[spriteIndex] == null)
        {
            return;
        }

        interactionSpriteRenderer.sprite = interactionSprites[spriteIndex];
    }

    void UpdateSlideDoor()
    {
        bool reachedTarget = true;

        if (leftDoor != null)
        {
            Vector3 target = leftClosedPosition + (isOpen ? leftOpenOffset : Vector3.zero);
            leftDoor.localPosition = Vector3.MoveTowards(
                leftDoor.localPosition,
                target,
                slideSpeed * Time.deltaTime);
            reachedTarget &= leftDoor.localPosition == target;
        }

        if (rightDoor != null)
        {
            Vector3 target = rightClosedPosition + (isOpen ? rightOpenOffset : Vector3.zero);
            rightDoor.localPosition = Vector3.MoveTowards(
                rightDoor.localPosition,
                target,
                slideSpeed * Time.deltaTime);
            reachedTarget &= rightDoor.localPosition == target;
        }

        if (!isOpen)
            SetCollidersEnabled(true);
        else if (reachedTarget)
            SetCollidersEnabled(false);
    }

    void UpdateFadeDoor()
    {
        float targetVisibility = isOpen ? 0f : 1f;
        float speed = isOpen ? fadeOpenSpeed : fadeCloseSpeed;

        visibility = Mathf.MoveTowards(
            visibility,
            targetVisibility,
            speed * Time.deltaTime);

        ApplyVisibility();
        UpdateFadeColliderState();
    }

    void ApplyInitialState()
    {
        if (openType == EDoorOpenType.Slide)
        {
            if (leftDoor != null)
                leftDoor.localPosition = leftClosedPosition + (isOpen ? leftOpenOffset : Vector3.zero);

            if (rightDoor != null)
                rightDoor.localPosition = rightClosedPosition + (isOpen ? rightOpenOffset : Vector3.zero);
        }
        else
        {
            ApplyVisibility();
        }

        // 현재 Collider 상태와 반대값으로 설정해 첫 적용이 생략되지 않게 한다.
        collidersEnabled = isOpen;
        SetCollidersEnabled(!isOpen);
    }

    void CacheDoorComponents()
    {
        renderers.Clear();
        originalColors.Clear();
        colliders.Clear();

        var rendererSet = new HashSet<SpriteRenderer>();
        var colliderSet = new HashSet<Collider2D>();

        if (openType == EDoorOpenType.Slide)
        {
            CacheComponentsFrom(leftDoor != null ? leftDoor.gameObject : null, rendererSet, colliderSet);
            CacheComponentsFrom(rightDoor != null ? rightDoor.gameObject : null, rendererSet, colliderSet);
        }
        else
        {
            CacheComponentsFrom(fadeDoorObject, rendererSet, colliderSet);
        }

        if (rendererSet.Count == 0 && colliderSet.Count == 0)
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

        foreach (SpriteRenderer targetRenderer in target.GetComponentsInChildren<SpriteRenderer>(true))
            rendererSet.Add(targetRenderer);

        foreach (Collider2D targetCollider in target.GetComponentsInChildren<Collider2D>(true))
            colliderSet.Add(targetCollider);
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

    void UpdateFadeColliderState()
    {
        if (isOpen && collidersEnabled && visibility <= colliderDisableAlpha)
            SetCollidersEnabled(false);
        else if (!isOpen && !collidersEnabled && visibility >= colliderEnableAlpha)
            SetCollidersEnabled(true);
    }

    void SetCollidersEnabled(bool enabledState)
    {
        if (collidersEnabled == enabledState)
            return;

        collidersEnabled = enabledState;

        foreach (Collider2D targetCollider in colliders)
        {
            if (targetCollider != null)
                targetCollider.enabled = enabledState;
        }
    }

    void OnValidate()
    {
        slideSpeed = Mathf.Max(0f, slideSpeed);
        fadeOpenSpeed = Mathf.Max(0f, fadeOpenSpeed);
        fadeCloseSpeed = Mathf.Max(0f, fadeCloseSpeed);
        colliderDisableAlpha = Mathf.Clamp01(colliderDisableAlpha);
        colliderEnableAlpha = Mathf.Clamp01(colliderEnableAlpha);

        if (colliderEnableAlpha < colliderDisableAlpha)
            colliderEnableAlpha = colliderDisableAlpha;
    }
}
