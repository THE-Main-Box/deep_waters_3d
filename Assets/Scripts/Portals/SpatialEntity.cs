using UnityEngine;
using System.Collections.Generic;

/// <summary>One physical identity. Null space denotes the common world.</summary>
[DefaultExecutionOrder(800),DisallowMultipleComponent]
public sealed class SpatialEntity : MonoBehaviour
{
    internal static readonly List<SpatialEntity> Active=new();
    [Tooltip("Logical space. Leave empty for the ocean.")] public Transform space;
    public string PropId {get; internal set;}
    public Rigidbody Body {get; private set;}
    public CharacterController Controller {get; private set;}
    public bool IsCargo=>Body && !Body.isKinematic;
    // Cross when the view crosses the plane. Fit and mass still use the body.
    Transform eye;
    internal Vector3 ReferencePoint => eye ? eye.position : Center;

    void OnEnable()
    {
        Body=GetComponent<Rigidbody>();
        Controller=GetComponent<CharacterController>();
        movement=GetComponent<MovementComponent>();
        look=GetComponent<PlayerLook>();
        liquid=GetComponent<LiquidInteractionComponent>();
        grip=GetComponent<PhysicsGrabComponent>();
        RefreshBounds();
        var view=Controller ? GetComponentInChildren<Camera>() : null;
        eye=view ? view.transform : null;
        previous=ReferencePoint;
        Active.Add(this);
    }
    void Start() { if(PropId!=null) transform.SetParent(null,true); }
    void OnDisable() {Active.Remove(this);LastExit=null;}
    readonly List<Collider> shapes=new();
    readonly Collider[] obstacles=new Collider[48];
    readonly RaycastHit[] sweep=new RaycastHit[32];
    Vector3 previous;
    // A clear endpoint alone cannot rule out crossing a thin wall in one frame.
    internal bool ClearPath(Vector3 start,Vector3 end,Quaternion rotation,PortalComponent from,PortalComponent to)
    {
        if(!Fits(start,rotation,from,to) || !Fits(end,rotation,from,to)) return false;
        var delta=end-start;
        if(delta.sqrMagnitude<1e-10f) return true;
        int count=Physics.BoxCastNonAlloc(start,HalfSize,delta.normalized,sweep,rotation,
            delta.magnitude,~0,QueryTriggerInteraction.Ignore);
        if(count==sweep.Length) return false;
        for(int i=0;i<count;i++)
            if(Blocks(sweep[i].collider,from,to)) return false;
        return true;
    }

    Vector3 HalfSize=>Vector3.Max(Vector3.one*.005f,Bounds.extents-Vector3.one*.001f);
    bool Blocks(Collider c,PortalComponent from,PortalComponent to)=>
        c.transform!=from.transform && c.transform!=to.transform && !c.transform.IsChildOf(transform);

    MovementComponent movement;
    PlayerLook look;
    LiquidInteractionComponent liquid;
    PhysicsGrabComponent grip;
    public PortalComponent LastExit {get;private set;}
    public Bounds Bounds
    {
        get
        {
            if(Controller) return Controller.bounds;
            var bounds=new Bounds(transform.position,Vector3.zero);
            bool first=true;
            foreach(var c in shapes)
            {
                if(!c || !c.enabled || !c.gameObject.activeInHierarchy || c.isTrigger || c.attachedRigidbody!=Body) continue;
                if(first) bounds=c.bounds;else bounds.Encapsulate(c.bounds);
                first=false;
            }
            return bounds;
        }
    }
    public Vector3 Center=>Bounds.center;
    internal Vector3 Velocity=>Body?Body.linearVelocity:movement?movement.Velocity:Vector3.zero;
    internal Vector3 Spin=>Body?Body.angularVelocity:Vector3.zero;
    void OnTransformChildrenChanged()=>RefreshBounds();
    public void RefreshBounds()=>GetComponentsInChildren(true,shapes);

    internal bool Fits(Vector3 center,Quaternion rotation,PortalComponent from,PortalComponent to)
    {
        Vector3 half=HalfSize;
        int count=Physics.OverlapBoxNonAlloc(center,half,obstacles,Controller?Quaternion.identity:rotation,~0,QueryTriggerInteraction.Ignore);
        if(count==obstacles.Length) return false;
        for(int i=0;i<count;i++)
        {
            var c=obstacles[i];
            if(Blocks(c,from,to)) return false;
        }
        return true;
    }

    internal void Transfer(PortalComponent exit,Vector3 center,Quaternion rotation,Vector3 velocity,Vector3 spin)
    {
        if(grip) grip.Release();
        if(TryGetComponent<Grabbable>(out var tag) && tag.holder) tag.holder.Release();
        var offset=transform.position-Center;
        if(Body)
        {
            var targetRotation=rotation*Body.rotation;
            transform.SetPositionAndRotation(center+rotation*offset,targetRotation);
            Body.position=transform.position;
            Body.rotation=targetRotation;
            if(!Body.isKinematic) {Body.linearVelocity=velocity;Body.angularVelocity=spin;}
        }
        else if(Controller)
        {
            Controller.enabled=false;
            transform.position=center+offset;
            if(look) look.TransformView(rotation);
            else transform.rotation=rotation*transform.rotation;
            Controller.enabled=true;
            if(movement) movement.TransferVelocity(rotation,velocity);
        }
        space=exit.sourceSpace;
        LastExit=exit;
        Physics.SyncTransforms();
        previous=ReferencePoint;
        if(liquid) liquid.RefreshAfterTransfer();
        if(TryGetComponent<InteractionComponent>(out var interaction)) interaction.DetectTarget();
    }

    // Sweep the reference point, including frames where neither end lies inside a trigger.
    void LateUpdate()
    {
        if(!Body && !Controller) return;
        var now=ReferencePoint;
        if(LastExit)
        {
            var t=LastExit.transform;
            var bounds=Bounds;
            // Keep the capsule inside the rim until the trailing end has emerged.
            float clearance=t.InverseTransformPoint(bounds.center).z-PortalComponent.Radius(bounds.extents,t.forward);
            if(clearance>0 && t.InverseTransformPoint(now).z>LastExit.traversalBuffer) LastExit=null;
            else if(Controller && !LastExit.FitsOpening(bounds.center,bounds.extents,Quaternion.identity))
            {
                var safe=t.TransformPoint(LastExit.PreviousLocal(previous));
                Controller.enabled=false;
                transform.position+=safe-now;
                Controller.enabled=true;
                previous=safe;
                return;
            }
        }
        foreach(var gate in PortalComponent.Active)
        {
            if(gate.sourceSpace!=space || gate.traversal!=TraversalMode.Automatic) continue;
            var a=gate.PreviousLocal(previous);
            var b=gate.transform.InverseTransformPoint(now);
            if(Mathf.Min(Mathf.Abs(a.z),Mathf.Abs(b.z))>gate.activationDistance && a.z*b.z>0) continue;
            if((a.z>0)==(b.z>0)) continue;
            var cross=Vector3.Lerp(a,b,a.z/(a.z-b.z));
            if(Mathf.Abs(cross.x)>gate.size.x*.5f || Mathf.Abs(cross.y)>gate.size.y*.5f) continue;
            var contact=gate.transform.TransformPoint(cross)+(Center-now);
            if(a.z>0 && gate.TryTransfer(this,contact)) return;
            // Rejected crossing: return to the approach side and remove inward relative speed.
            var normal=gate.transform.forward*(a.z>0?1:-1);
            var shift=gate.transform.TransformPoint(a)-now;
            var v=Velocity;
            v-=normal*Mathf.Min(0,Vector3.Dot(v-gate.Speed(now),normal));
            if(Body)
            {
                Body.position+=shift;
                if(!Body.isKinematic) Body.linearVelocity=v;
            }
            else
            {
                Controller.enabled=false;transform.position+=shift;Controller.enabled=true;
                if(movement) movement.TransferVelocity(Quaternion.identity,v);
            }
            now+=shift;break;
        }
        previous=now;
    }
}
