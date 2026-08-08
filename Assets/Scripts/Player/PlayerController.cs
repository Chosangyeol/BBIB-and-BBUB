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

    Effector effector;
    Rigidbody2D rb;
    Vector2 moveInput;
    RopeSystem rope;
    bool inputEnabled = true;

    public PlayerId Id => playerId;
    public bool InputEnabled => inputEnabled;
    public float MoveSpeed => moveSpeed;
    public Rigidbody2D Body => rb != null ? rb : rb = GetComponent<Rigidbody2D>();

    public void SetRope(RopeSystem ropeSystem)
    {
        rope = ropeSystem;
    }

    public void SetInputEnabled(bool enabled)
    {
        inputEnabled = enabled;
        moveInput = Vector2.zero;
    }

    public void Configure(PlayerId id, float speed, RopeSystem ropeSystem)
    {
        playerId = id;
        moveSpeed = speed;
        rope = ropeSystem;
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
    }

    void Update()
    {
        if (!inputEnabled)
        {
            moveInput = Vector2.zero;
            return;
        }
        moveInput = ReadMoveInput();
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
        PlayerController otherPlayer =
            collision.gameObject.GetComponent<PlayerController>();

        if (otherPlayer == null)
            return;

        CanvasIngame.Instance.Death("둘이서 부딪히면 안됩니다.");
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