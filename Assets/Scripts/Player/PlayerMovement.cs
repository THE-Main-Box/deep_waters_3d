using UnityEngine;

/// <summary>Converte o comando local em alvo horizontal e encaminha as intenções verticais.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(PlayerInputReader), typeof(MovementComponent), typeof(JumpComponent))]
public class PlayerMovement : MonoBehaviour
{
    [Tooltip("Fraction of horizontal acceleration and braking in the air.")]
    [SerializeField, Range(0f, 1f)] private float airControl = 0.3f;

    private PlayerInputReader input;
    private MovementComponent movement;
    private JumpComponent jump;
    private bool jumpHeld;

    private void Awake()
    {
        input = GetComponent<PlayerInputReader>();
        movement = GetComponent<MovementComponent>();
        jump = GetComponent<JumpComponent>();
    }

    // Read yaw after PlayerLook.Update and submit commands before movement.LateUpdate.
    private void Update()
    {
        Vector3 move = input.Move;
        bool pressed = move.y > 0f;
        if (jump != null)
        {
            if (pressed && !jumpHeld)
                jump.RequestJump();
            else if (!pressed && jumpHeld)
                jump.ReleaseJump();
            else
                jump.SetJumpHeld(pressed);

            if (move.y < 0f && jump.EnableFastFall)
                jump.RequestFastFall();
            else
                jump.StopFastFall();
        }
        jumpHeld = pressed;

        if (!movement.CanMove)
        {
            movement.ClearTargetVelocity();
            return;
        }

        bool grounded = movement.IsGrounded && (jump == null || !jump.WillLaunch);
        move.y = 0f;
        Vector3 targetVelocity = Vector3.zero;
        if (move.x != 0f || move.z != 0f)
        {
            Vector3 localDirection = Vector3.ClampMagnitude(move, 1f);
            Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            targetVelocity = yaw * localDirection * movement.MaxSpeed;
        }

        movement.SetHorizontalTargetVelocity(targetVelocity, grounded ? 1f : airControl);
    }

    private void OnDisable()
    {
        if (jump != null)
        {
            jump.CancelJump();
            jump.StopFastFall();
        }
        jumpHeld = false;
        if (movement != null)
            movement.ClearTargetVelocity();
    }
}
