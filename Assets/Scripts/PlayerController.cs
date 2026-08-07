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

    Effector effector;
    Rigidbody2D rb;
    Vector2 moveInput;

    public PlayerId Id => playerId;
    public Rigidbody2D Rb => rb != null ? rb : rb = GetComponent<Rigidbody2D>();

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
        moveInput = ReadMoveInput();
    }

    void FixedUpdate()
    {
        if (moveInput.sqrMagnitude > 0.001f)
            rb.AddForce(moveInput * thrust, ForceMode2D.Force);

        Vector2 v = rb.linearVelocity;
        if (v.magnitude > effector.CalculateMoveSpeed(moveSpeed))
            rb.linearVelocity = v.normalized * effector.CalculateMoveSpeed(moveSpeed);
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

        return input.sqrMagnitude > 1f ? input.normalized : input;
    }
}
