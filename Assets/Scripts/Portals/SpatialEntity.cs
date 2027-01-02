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
    void OnDisable() {Active.Remove(this);LastExit=rim=null;}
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
        !from.IsGate(c) && !to.IsGate(c) && !c.transform.IsChildOf(transform);

    MovementComponent movement;
    PlayerLook look;
    LiquidInteractionComponent liquid;
    PhysicsGrabComponent grip;
    PortalComponent rim;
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
        rim=exit.traversal==TraversalMode.Automatic ? exit : null;
        Physics.SyncTransforms();
        previous=ReferencePoint;
        if(liquid) liquid.RefreshAfterTransfer();
        if(TryGetComponent<InteractionComponent>(out var interaction)) interaction.DetectTarget();
    }

    // While the body spans the aperture a single endpoint owns the constraint.
    // Resolve only the violated tangent axes. Normal motion (including gravity)
    // must still reach the crossing test in the same frame.
    void ConstrainRim(PortalComponent gate,Bounds bounds)
    {
        var t=gate.transform;
        var local=t.InverseTransformPoint(bounds.center);
        float x=gate.size.x*.5f-PortalComponent.Radius(bounds.extents,t.right);
        float y=gate.size.y*.5f-PortalComponent.Radius(bounds.extents,t.up);
        if(x<0 || y<0) return;
        float dx=Mathf.Clamp(local.x,-x,x)-local.x;
        float dy=Mathf.Clamp(local.y,-y,y)-local.y;
        if(Mathf.Abs(dx)<.0001f && Mathf.Abs(dy)<.0001f) return;
        var shift=t.right*dx+t.up*dy;
        var relative=Velocity-gate.Speed(bounds.center);
        var velocity=Velocity;
        if(dx*Vector3.Dot(relative,t.right)<0) velocity-=t.right*Vector3.Dot(relative,t.right);
        if(dy*Vector3.Dot(relative,t.up)<0) velocity-=t.up*Vector3.Dot(relative,t.up);
        Correct(shift,velocity);
    }

    // Sweep the reference point, including frames where neither end lies inside a trigger.
    void LateUpdate()
    {
        if(!Body && !Controller) return;
        var now=ReferencePoint;
        if(LastExit && (!LastExit.isActiveAndEnabled ||
            Mathf.Max(LastExit.transform.InverseTransformPoint(now).z,
                LastExit.PreviousLocal(previous).z)>LastExit.traversalBuffer)) LastExit=null;

        if(rim && (!rim.isActiveAndEnabled || rim.sourceSpace!=space ||
            rim.traversal!=TraversalMode.Automatic || !rim.Ready)) rim=null;
        if(rim)
        {
            var t=rim.transform;
            var bounds=Bounds;
            float clearance=t.InverseTransformPoint(bounds.center).z-PortalComponent.Radius(bounds.extents,t.forward);
            // A grounded controller may rest one skin width inside a floor.
            // Release at the same depth used for acquisition to avoid a sticky lip.
            float skin=Controller?Controller.skinWidth:0;
            if(clearance>=-skin) rim=null;
            else if(rim.requireFullFit)
            {
                ConstrainRim(rim,bounds);
                now=ReferencePoint;
            }
        }
        foreach(var gate in PortalComponent.Active)
        {
            if((rim && rim!=gate) || gate.sourceSpace!=space || gate.traversal!=TraversalMode.Automatic) continue;
            var a=gate.PreviousLocal(previous);
            var b=gate.transform.InverseTransformPoint(now);
            if(Mathf.Min(Mathf.Abs(a.z),Mathf.Abs(b.z))>gate.activationDistance && a.z*b.z>0) continue;
            // Keep ownership at zero. A real return must cross the opposite edge
            // of this small band, even if the eye stopped inside it for many frames.
            float edge=Controller && gate.CanDepart && gate.bidirectional &&
                gate.destination.traversal==TraversalMode.Automatic ? -.002f : 0;
            bool front=a.z>=edge;
            if(front==(b.z>=edge))
            {
                if(!front || !Controller || rim || !gate.requireFullFit || !gate.CanDepart) continue;
                var bounds=Controller.bounds;
                var t=gate.transform;
                float depth=t.InverseTransformPoint(bounds.center).z;
                if(Mathf.Abs(depth)+Controller.skinWidth>=PortalComponent.Radius(bounds.extents,t.forward)) continue;
                var prior=t.TransformPoint(a);
                if(!gate.FitsOpening(prior+bounds.center-now,bounds.extents,Quaternion.identity)) continue;
                rim=gate;
                ConstrainRim(gate,bounds);
                now=ReferencePoint;
                break;
            }
            var cross=Vector3.Lerp(a,b,a.z/(a.z-b.z));
            cross.z=0;
            if(Mathf.Abs(cross.x)>gate.size.x*.5f || Mathf.Abs(cross.y)>gate.size.y*.5f)
            {
                var ext=Bounds.extents;
                if(Mathf.Abs(cross.x)>gate.size.x*.5f+PortalComponent.Radius(ext,gate.transform.right) ||
                   Mathf.Abs(cross.y)>gate.size.y*.5f+PortalComponent.Radius(ext,gate.transform.up)) continue;
            }
            var contact=gate.transform.TransformPoint(cross)+(Center-now);
            if(front && gate.TryTransfer(this,contact)) return;
            // Rejected crossing: return to the approach side and remove inward relative speed.
            var normal=gate.transform.forward*(front?1:-1);
            // Keep the legal tangent displacement on an oblique, rejected approach.
            var shift=Vector3.Project(gate.transform.TransformPoint(a)-now,normal);
            Restore(shift,normal,gate.Speed(now));
            now=ReferencePoint;
            break;
        }
        previous=now;
    }

    void Restore(Vector3 shift,Vector3 normal,Vector3 frameSpeed)
    {
        var v=Velocity;
        v-=normal*Mathf.Min(0,Vector3.Dot(v-frameSpeed,normal));
        Correct(shift,v);
    }

    void Correct(Vector3 shift,Vector3 v)
    {
        if(Body)
        {
            Body.position+=shift;
            if(!Body.isKinematic) Body.linearVelocity=v;
        }
        else
        {
            // A local contact correction must not reset the controller's ground state.
            transform.position+=shift;
            if(movement) movement.TransferVelocity(Quaternion.identity,v);
        }
        Physics.SyncTransforms();
    }
}
