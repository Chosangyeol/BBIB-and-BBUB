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

    Rigidbody2D rb;
    Vector2 moveInput;
    RopeSystem rope;

    public PlayerId Id => playerId;

    public void SetRope(RopeSystem ropeSystem)
    {
        rope = ropeSystem;
    }

    public void Configure(PlayerId id, float speed, RopeSystem ropeSystem)
    {
        playerId = id;
        moveSpeed = speed;
        rope = ropeSystem;
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
    }

    void Update()
    {
        moveInput = ReadMoveInput();
    }

    void FixedUpdate()
    {
        Vector2 target = rb.position + moveInput * moveSpeed * Time.fixedDeltaTime;
        if (rope != null)
            target = rope.ClampPlayerMove(this, rb.position, target);
        rb.MovePosition(target);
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
