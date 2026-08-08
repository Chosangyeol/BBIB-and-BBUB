using UnityEngine;
using UnityEngine.InputSystem;

public enum PlayerId
{
    Player1,
    Player2
}

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] PlayerId playerId = PlayerId.Player1;
    [SerializeField] float moveSpeed = 5f;
    [SerializeField] float thrust = 60f;
    [SerializeField] Animator animator;
    [SerializeField] Transform playerSprite;
    [SerializeField] AudioSource bumpSFX;

    [Header("Whip / Pull Action")]
    [SerializeField] RopeSystem ropeSystem;
    [SerializeField] Rigidbody2D targetObjectToPull; // 이 플레이어가 당겼을 때 끌려올 타겟 오브젝트

    Effector effector;
    Rigidbody2D rb;
    Vector2 moveInput;
    RopeSystem rope;
    bool inputEnabled = true;

    public PlayerId Id => playerId;
    public bool InputEnabled => inputEnabled;
    public float MoveSpeed => moveSpeed;
    public Rigidbody2D Body => rb != null ? rb : rb = GetComponent<Rigidbody2D>();

    public void SetRope(RopeSystem ropeSystemRef)
    {
        rope = ropeSystemRef;
        ropeSystem = ropeSystemRef;
    }

    public void SetInputEnabled(bool enabled)
    {
        inputEnabled = enabled;
        moveInput = Vector2.zero;
    }

    public void Configure(PlayerId id, float speed, RopeSystem ropeSystemRef)
    {
        playerId = id;
        moveSpeed = speed;
        SetRope(ropeSystemRef);
    }

    /// <summary>세팅 연출용 강제 이동.</summary>
    public void TeleportTo(Vector2 worldPosition)
    {
        if (rb == null)
            rb = GetComponent<Rigidbody2D>();
        rb.position = worldPosition;
        transform.position = worldPosition;
    }

    void Awake()
    {
        effector = GetComponent<Effector>();
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.linearDamping = 0.5f;

        if (ropeSystem == null)
            ropeSystem = FindObjectOfType<RopeSystem>();
        rope = ropeSystem;
    }

    void Update()
    {
        // 플레이어 ID별 당기기 키 입력 처리 (P1: Space, P2: Right Shift 예시)
        CheckPullActionInput();

        if (!inputEnabled)
        {
            moveInput = Vector2.zero;
            return;
        }
        moveInput = ReadMoveInput();
    }

    void CheckPullActionInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        RopeSystem activeRope = rope != null ? rope : ropeSystem;
        if (activeRope == null || targetObjectToPull == null)
            return;

        bool pullTriggered = false;

        if (playerId == PlayerId.Player1)
        {
            // Player 1 당기기 키 (예: 스페이스바 뗄 때)
            if (keyboard.spaceKey.wasReleasedThisFrame)
            {
                pullTriggered = true;
            }
        }
        else
        {
            // Player 2 당기기 키 (예: 우측 시프트 키 뗄 때)
            if (keyboard.rightShiftKey.wasReleasedThisFrame)
            {
                pullTriggered = true;
            }
        }

        if (pullTriggered)
        {
            activeRope.TriggerWhipSnapPull(targetObjectToPull);
        }
    }

    void FixedUpdate()
    {
        if (!inputEnabled)
            return;

        if (moveInput.sqrMagnitude > 0.001f)
            rb.AddForce(moveInput * thrust, ForceMode2D.Force);

        float maxAllowedSpeed = effector != null ? effector.CalculateMoveSpeed(moveSpeed) : moveSpeed;
        Vector2 v = rb.linearVelocity;
        if (v.magnitude > maxAllowedSpeed)
            rb.linearVelocity = v.normalized * maxAllowedSpeed;
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        bumpSFX.Play();
        // PlayerController otherPlayer =
        //     collision.gameObject.GetComponent<PlayerController>();

        // if (otherPlayer == null)
        //     return;

        // CanvasIngame.Instance.Death("둘이서 부딪히면 안됩니다.");
    }

    Vector2 ReadMoveInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return Vector2.zero;

        Vector2 input = Vector2.zero;

        if (playerId == PlayerId.Player1)
        {
            if (keyboard.wKey.isPressed) input.y += 1f;
            if (keyboard.sKey.isPressed) input.y -= 1f;
            if (keyboard.aKey.isPressed) input.x -= 1f;
            if (keyboard.dKey.isPressed) input.x += 1f;
        }
        else
        {
            if (keyboard.upArrowKey.isPressed) input.y += 1f;
            if (keyboard.downArrowKey.isPressed) input.y -= 1f;
            if (keyboard.leftArrowKey.isPressed) input.x -= 1f;
            if (keyboard.rightArrowKey.isPressed) input.x += 1f;
        }

        if (input.Equals(Vector2.zero))
            animator?.SetBool("isMoving", false);
        else
            animator?.SetBool("isMoving", true);

        if (input.x > 0f)
            playerSprite.localScale = new Vector3(-0.5f, 0.5f, 1f);
        else if (input.x < 0f)
            playerSprite.localScale = new Vector3(0.5f, 0.5f, 1f);

        return input.sqrMagnitude > 1f ? input.normalized : input;
    }
}