using UnityEngine;

/// <summary>Damped physical grip. Inputs only change the target and distance.</summary>
[DisallowMultipleComponent,RequireComponent(typeof(SpatialEntity))]
public sealed class PhysicsGrabComponent : MonoBehaviour
{
    [Header("Selection")]
    [Tooltip("Aim origin. Forward is local Z.")] public Transform grabOrigin;
    public LayerMask detectionMask=~0;
    [Min(0)] public float grabRange=4,maximumGrabMass=80;
    public bool ignoreSelf=true,requireGrabbableComponent=true,allowKinematicObjects;
    [Header("Grip • metres")]
    public float holdDistance=2,minimumHoldDistance=.8f,maximumHoldDistance=4,distanceAdjustmentSpeed=.3f,maximumSeparationDistance=3;
    public bool allowDistanceAdjustment=true,grabAtHitPoint=true,preserveGravity=true,releaseOnSpaceMismatch=true;
    [Tooltip("Acceleration gains per metre and per m/s. Force is capped in N.")]
    public float grabStrength=100,grabDamping=19,maximumGrabForce=3500;
    [Header("Rotation")]
    public bool allowRotation=true;
    public float rotationStrength=55,rotationDamping=14,maximumRotationTorque=150;
    readonly RaycastHit[] hits=new RaycastHit[32];
    SpatialEntity owner,heldSpace;
    Grabbable permission;
    Transform Origin=>grabOrigin?grabOrigin:transform;
    Rigidbody held;
    Vector3 localPoint,previous;
    Quaternion goal;
    bool wasKinematic,gravity;
    CollisionDetectionMode detection;
    public Rigidbody Target {get; private set;}
    public string Blocked {get; private set;}
    public bool HasTarget=>Target;
    public bool CanGrab=>Target && Blocked==null && !held;
    public bool IsGrabbing=>held;
    public Rigidbody GrabbedRigidbody=>held;
    public GameObject GrabbedEntity=>held?held.gameObject:null;
    public Vector3 GrabPoint=>held?held.transform.TransformPoint(localPoint):default;
    public Vector3 TargetHoldPosition=>Origin.position+Origin.forward*holdDistance;
    public float CurrentHoldDistance=>holdDistance;
    public Vector3 CurrentGrabForce {get; private set;}
    public bool IsRotationMode {get; private set;}
    Vector3 hitPoint;

    void Awake()=>owner=GetComponent<SpatialEntity>();
    static float Positive(float x)=>float.IsFinite(x)?Mathf.Max(0,x):0;
    void OnValidate()
    {
        grabRange=Positive(grabRange); maximumGrabMass=Positive(maximumGrabMass);
        minimumHoldDistance=Positive(minimumHoldDistance);
        maximumHoldDistance=Mathf.Max(minimumHoldDistance,Positive(maximumHoldDistance));
        SetHoldDistance(holdDistance);
        maximumSeparationDistance=Positive(maximumSeparationDistance);
        distanceAdjustmentSpeed=Positive(distanceAdjustmentSpeed);
        grabStrength=Positive(grabStrength);grabDamping=Positive(grabDamping);maximumGrabForce=Positive(maximumGrabForce);
        rotationStrength=Positive(rotationStrength);rotationDamping=Positive(rotationDamping);maximumRotationTorque=Positive(maximumRotationTorque);
    }

    /// <summary>Consider all solid layers before applying the target filter.</summary>
    public void Probe()
    {
        Target=null;Blocked=null;
        if(!isActiveAndEnabled || held) return;
        if(!owner) owner=GetComponent<SpatialEntity>();
        int count=Physics.RaycastNonAlloc(Origin.position,Origin.forward,hits,grabRange+.75f,~0,QueryTriggerInteraction.Ignore);
        if(count==hits.Length) return;
        int best=-1;
        for(int i=0;i<count;i++)
        {
            if(ignoreSelf && hits[i].collider.transform.IsChildOf(transform)) continue;
            if(best<0 || hits[i].distance<hits[best].distance) best=i;
        }
        if(best<0) return;
        var hit=hits[best];
        var rb=hit.rigidbody;
        if(!rb || rb.TryGetComponent<StructuralHull>(out _)) return;
        rb.TryGetComponent<Grabbable>(out var tag);
        if(requireGrabbableComponent && !tag) return;
        Target=rb;
        hitPoint=hit.point;
        if((detectionMask.value & (1<<hit.collider.gameObject.layer))==0 ||
           (tag && (!tag.isActiveAndEnabled || !tag.allowGrab || tag.holder)) ||
           (rb.isKinematic && !allowKinematicObjects)) Blocked="Object locked";
        else if(rb.mass>maximumGrabMass) Blocked="Too heavy";
        else if(hit.distance>grabRange) Blocked="Out of reach";
        else if((rb.TryGetComponent<SpatialEntity>(out var space)?space.space:null)!=owner.space) Blocked="Different space";
    }

    public bool TryGrab()
    {
        Probe();
        if(!CanGrab) return false;
        held=Target;
        permission=held.GetComponent<Grabbable>() ?? held.gameObject.AddComponent<Grabbable>();
        permission.holder=this;
        heldSpace=held.GetComponent<SpatialEntity>() ?? held.gameObject.AddComponent<SpatialEntity>();
        wasKinematic=held.isKinematic;gravity=held.useGravity;detection=held.collisionDetectionMode;
        held.isKinematic=false;
        held.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
        if(!preserveGravity) held.useGravity=false;
        localPoint=held.transform.InverseTransformPoint(grabAtHitPoint?hitPoint:held.worldCenterOfMass);
        goal=held.rotation;
        previous=TargetHoldPosition;
        return true;
    }
    public void SetHoldDistance(float value)=>holdDistance=Mathf.Clamp(Positive(value),minimumHoldDistance,maximumHoldDistance);
    public void AdjustHoldDistance(float steps)
    {
        if(allowDistanceAdjustment) SetHoldDistance(holdDistance+steps*distanceAdjustmentSpeed);
    }
    public void SetRotationMode(bool active)
    {
        IsRotationMode=active && held && allowRotation;
    }
    public void RotateGrabbedObject(Vector2 degrees)
    {
        if(IsRotationMode) goal=Quaternion.AngleAxis(degrees.x,Origin.up)*Quaternion.AngleAxis(-degrees.y,Origin.right)*goal;
    }
    void FixedUpdate()
    {
        if(!held || !held.gameObject.activeInHierarchy || !permission || !permission.isActiveAndEnabled ||
           !permission.allowGrab || held.isKinematic || !heldSpace || !owner ||
           (releaseOnSpaceMismatch && owner.space!=heldSpace.space))
        { if(!ReferenceEquals(held,null)) Release();return; }
        if(owner.space!=heldSpace.space) {CurrentGrabForce=default;previous=TargetHoldPosition;return;}
        var point=GrabPoint;
        var target=TargetHoldPosition;
        var delta=target-point;
        if(delta.sqrMagnitude>maximumSeparationDistance*maximumSeparationDistance) {Release();return;}
        float dt=Time.fixedDeltaTime;
        var relative=(target-previous)/dt-held.GetPointVelocity(point);
        previous=target;
        // Implicit spring coefficients limit overshoot under large gains.
        float gain=held.mass/(1+dt*(grabDamping+dt*grabStrength));
        CurrentGrabForce=Vector3.ClampMagnitude((delta*grabStrength+relative*grabDamping)*gain,maximumGrabForce);
        held.AddForceAtPosition(CurrentGrabForce,point);
        if(!allowRotation) return;
        (goal*Quaternion.Inverse(held.rotation)).ToAngleAxis(out var angle,out var axis);
        var acceleration=axis*(Mathf.DeltaAngle(0,angle)*Mathf.Deg2Rad*rotationStrength)-held.angularVelocity*rotationDamping;
        Quaternion axes=held.rotation*held.inertiaTensorRotation;
        var torque=axes*Vector3.Scale(held.inertiaTensor,Quaternion.Inverse(axes)*acceleration);
        held.AddTorque(Vector3.ClampMagnitude(torque,maximumRotationTorque));
    }

    /// <summary>Restore temporary physics settings without resetting momentum.</summary>
    public void Release()
    {
        if(held)
        {
            held.collisionDetectionMode=detection;
            if(wasKinematic) held.isKinematic=true;
            held.useGravity=gravity;
        }
        if(permission) permission.holder=null;
        permission=null;held=Target=null;heldSpace=null;
        CurrentGrabForce=default;IsRotationMode=false;
    }
    void OnDisable()=>Release();
}
