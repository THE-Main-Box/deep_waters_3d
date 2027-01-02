using UnityEngine;
using UnityEngine.Events;

/// <summary>Samples the completed liquid step once per frame, including after portal contact recovery.</summary>
[DisallowMultipleComponent,DefaultExecutionOrder(200)]
[RequireComponent(typeof(LiquidInteractionComponent),typeof(MovementComponent))]
public sealed class PlayerLiquidInteraction : MonoBehaviour
{
    [SerializeField] bool canSwim=true;
    [Header("Swimming · zero inherits Movement Component")]
    [Min(0)] public float swimSpeed,ascendingSpeed,descendingSpeed;
    [Min(0)] public float swimAcceleration,swimDeceleration;
    [Tooltip("Minimum normalized input for active swimming.")] [Range(0,.99f)] public float idleThreshold=.01f;
    [Header("Events")]
    public UnityEvent OnEnterLiquid=new(),OnExitLiquid=new(),OnLiquidChanged=new();
    public UnityEvent OnSwimStarted=new(),OnSwimStopped=new();

    LiquidInteractionComponent contact;
    MovementComponent motor;
    bool commanded;
    public bool CanSwim
    {
        get=>canSwim;
        set{canSwim=value;if(!value) StopCommand();}
    }
    public bool IsInLiquid {get;private set;}
    public bool IsSwimming {get;private set;}
    public Liquid CurrentLiquid {get;private set;}
    public LiquidRegion CurrentRegion=>contact?contact.CurrentRegion:null;
    public Vector3 SwimVelocity=>IsSwimming?motor.Velocity:Vector3.zero;
    public Vector3 SwimDirection=>SwimVelocity.normalized;
    internal bool Wet=>contact && contact.EffectsActive;

    void Awake()
    {
        contact=GetComponent<LiquidInteractionComponent>();
        motor=GetComponent<MovementComponent>();
    }

    internal void StopCommand()
    {
        if(commanded && motor) motor.ClearTargetVelocity();
        commanded=false;
    }

    internal void Drive(Vector3 input,float sprint)
    {
        if(!isActiveAndEnabled || !canSwim || !Wet || !motor.CanMove)
        {
            commanded=false;
            motor.ClearTargetVelocity();
            return;
        }
        commanded=input.sqrMagnitude>idleThreshold*idleThreshold;
        var axis=commanded?Vector3.ClampMagnitude(input,1):Vector3.zero;
        float horizontal=swimSpeed>0?swimSpeed:motor.MaxSpeed;
        float vertical=axis.y>0?ascendingSpeed:descendingSpeed;
        var target=Quaternion.Euler(0,transform.eulerAngles.y,0)*axis*horizontal;
        target.y=axis.y*(vertical>0?vertical:horizontal);
        motor.SetSwimTarget(target,sprint,swimAcceleration,swimDeceleration);
    }

    void LateUpdate()
    {
        var liquid=contact.isActiveAndEnabled && contact.CachedSubmersionFraction>0?contact.CurrentLiquid:null;
        bool wet=liquid!=null;
        bool changed=wet && IsInLiquid && liquid!=CurrentLiquid;
        bool transition=wet!=IsInLiquid;
        CurrentLiquid=liquid;
        IsInLiquid=wet;
        SetSwimming(Wet && canSwim && commanded && motor.CanMove);
        if(transition) (wet?OnEnterLiquid:OnExitLiquid).Invoke();
        else if(changed) OnLiquidChanged.Invoke();
    }

    void SetSwimming(bool active)
    {
        if(IsSwimming==active) return;
        IsSwimming=active;
        (active?OnSwimStarted:OnSwimStopped).Invoke();
    }

    void OnDisable()
    {
        StopCommand();
        SetSwimming(false);
        CurrentLiquid=null;
        if(IsInLiquid){IsInLiquid=false;OnExitLiquid.Invoke();}
    }
}
