using UnityEngine;

/// <summary>Rotates a dedicated visual pivot after movement, leaving the controller upright.</summary>
[DefaultExecutionOrder(300),DisallowMultipleComponent,RequireComponent(typeof(PlayerLiquidInteraction))]
public sealed class SwimBodyOrientation : MonoBehaviour
{
    [Tooltip("Visual-only child pivot. Keep camera, equipment and physics outside.")]
    public Transform visualBodyTransform;
    public bool enableBodyRotation=true;
    [Min(.01f),Tooltip("Degrees per second.")] public float rotationSpeed=240,idleReturnSpeed=150;
    [Min(.001f),Tooltip("Minimum movement in m/s.")] public float movementThreshold=.15f;
    [Tooltip("Local axis pointing toward the head.")] public Vector3 modelForwardAxis=Vector3.up;
    [Tooltip("Local dorsal axis.")] public Vector3 modelUpAxis=Vector3.back;
    public Vector3 rotationOffset;
    PlayerLiquidInteraction swim;
    Transform pivot;
    Quaternion rest;
    Vector3 heading;
    bool moving;
    Transform rejected;

    void Awake()=>swim=GetComponent<PlayerLiquidInteraction>();
    void OnDisable()=>Restore();
    void Restore()
    {
        if(pivot) pivot.localRotation=rest;
        pivot=null;
        moving=false;
    }

    public bool ValidPivot(Transform t)=>t && t!=transform && t.IsChildOf(transform) &&
        !t.GetComponentInChildren<Collider>(true) && !t.GetComponentInChildren<Rigidbody>(true) &&
        !t.GetComponentInChildren<Camera>(true) && !t.GetComponentInChildren<ItemHolderComponent>(true);

    void LateUpdate()
    {
        if(!enableBodyRotation || !visualBodyTransform || pivot!=visualBodyTransform) Restore();
        if(!enableBodyRotation || !visualBodyTransform) return;
        if(!pivot)
        {
            if(rejected==visualBodyTransform) return;
            if(!ValidPivot(visualBodyTransform))
            {
                rejected=visualBodyTransform;
                Debug.LogWarning("Choose a visual child without camera, colliders, body or equipment.",this);
                return;
            }
            pivot=visualBodyTransform;
            rest=pivot.localRotation;
            heading=transform.forward;
        }
        pivot.localRotation=Next(pivot.localRotation,rest,pivot.parent.rotation,swim.SwimVelocity,Time.deltaTime);
    }

    public Quaternion Next(Quaternion current,Quaternion upright,Quaternion parent,Vector3 velocity,float seconds)
    {
        float threshold=Mathf.Max(.001f,movementThreshold)*(moving?.7f:1f);
        moving=velocity.sqrMagnitude>threshold*threshold &&
            Vector3.Cross(modelForwardAxis,modelUpAxis).sqrMagnitude>.00001f;
        Quaternion target=upright;
        if(moving && enableBodyRotation)
        {
            var dir=velocity.normalized;
            var flat=Vector3.ProjectOnPlane(dir,Vector3.up);
            if(flat.sqrMagnitude>.0025f) heading=flat.normalized;
            if(heading.sqrMagnitude<.5f) heading=Vector3.forward;
            var dorsal=Vector3.Cross(dir,Vector3.Cross(Vector3.up,heading));
            var world=Quaternion.LookRotation(dir,dorsal)*Quaternion.Inverse(Quaternion.LookRotation(modelForwardAxis,modelUpAxis));
            target=Quaternion.Inverse(parent)*world*Quaternion.Euler(rotationOffset);
        }
        float speed=moving?rotationSpeed:idleReturnSpeed;
        return Quaternion.RotateTowards(current,target,Mathf.Max(0,seconds)*Mathf.Max(.01f,speed));
    }
}
