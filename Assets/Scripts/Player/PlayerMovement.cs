using UnityEngine;

/// <summary>Converte o comando local em alvo horizontal e encaminha as intenções verticais.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(PlayerInputReader), typeof(MovementComponent), typeof(JumpComponent))]
public class PlayerMovement : MonoBehaviour
{
    [Tooltip("Fraction of horizontal acceleration and braking in the air.")]
    [SerializeField, Range(0f, 1f)] private float airControl = 0.3f;

    [Header("Sprint")]
    [Tooltip("Allow sprint with horizontal input and idle hands.")]
    public bool SprintEnabled=true;
    [Min(1),Tooltip("Multiplier for voluntary XZ speed, including swimming.")]
    public float SprintSpeedMultiplier=1.5f;
    public bool IsSprinting {get;private set;}
    private ItemHolderComponent holder;
    private PlayerInputReader input;
    private MovementComponent movement;
    private JumpComponent jump;
    private bool jumpHeld;
    private PlayerIdentity identity;
    private Vector3 requestedMove;
    private bool requestedSprint;

    /// <summary>External simulation input for the next Update only. Local axes, length at most one.</summary>
    public bool SubmitMovement(Vector3 axes,bool sprint=false)
    {
        if(!isActiveAndEnabled || !identity || identity.IsLocal || !float.IsFinite(axes.sqrMagnitude)) return false;
        requestedMove=Vector3.ClampMagnitude(axes,1);
        requestedSprint=sprint;
        return true;
    }
    private PlayerLiquidInteraction water;
    private bool swimming;
    public bool IsSwimming => swimming;

    private void Awake()
    {
        identity=GetComponent<PlayerIdentity>();
        holder=GetComponent<ItemHolderComponent>();
        water=GetComponent<PlayerLiquidInteraction>();
        if(!water && GetComponent<LiquidInteractionComponent>()) water=gameObject.AddComponent<PlayerLiquidInteraction>();
        input = GetComponent<PlayerInputReader>();
        movement = GetComponent<MovementComponent>();
        jump = GetComponent<JumpComponent>();
    }

    // Read yaw after PlayerLook.Update and submit commands before movement.LateUpdate.
    private void Update()
    {
        if(input.AtConsole)
        {
            if(water) water.StopCommand();
            if(jumpHeld) jump.CancelJump();
            jumpHeld=IsSprinting=false;
            jump.StopFastFall();
            if(movement.CanMove) movement.SetHorizontalTargetVelocity(Vector3.zero,movement.IsGrounded?1:airControl);
            else movement.ClearTargetVelocity();
            return;
        }
        bool local=!identity || identity.IsLocal;
        Vector3 move=local?input.Move:requestedMove;
        bool sprint=local?input.SprintHeld && !input.PointerCaptured:requestedSprint;
        requestedMove=default;
        requestedSprint=false;
        ExecuteMovement(move,sprint);
    }

    private void ExecuteMovement(Vector3 move,bool sprint)
    {
        IsSprinting=SprintEnabled && movement.CanMove && sprint &&
            (move.x!=0 || move.z!=0) && !(holder && holder.IsUsingItem);
        float scale=IsSprinting && float.IsFinite(SprintSpeedMultiplier)?Mathf.Max(1,SprintSpeedMultiplier):1;
        bool pressed = move.y > 0f;
        bool wet = water && water.Wet;
        if (wet)
        {
            if (!swimming && jump)
            {
                jump.CancelJump();
                jump.StopFastFall();
            }
            swimming = true;
            jumpHeld = pressed;
            water.Drive(move,scale);
            if(!water.CanSwim || !water.enabled) IsSprinting=false;
            return;
        }
        if(water) water.StopCommand();
        swimming = false;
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

        movement.SetHorizontalTargetVelocity(targetVelocity, grounded ? 1f : airControl,scale);
    }

    private void OnDisable()
    {
        requestedMove=default;requestedSprint=false;
        if (jump != null)
        {
            jump.CancelJump();
            jump.StopFastFall();
        }
        IsSprinting=false;
        if(water) water.StopCommand();
        swimming = false;
        jumpHeld = false;
        if (movement != null)
            movement.ClearTargetVelocity();
    }
}
