using System.Collections.Generic;
using UnityEngine;

public enum TraversalMode { Automatic, Interaction, Disabled }
public enum PortalViewMode { RenderTexture, Disabled }

/// <summary>Endpoint. Local +Z points toward the approaching entity. Front maps to back.</summary>
[DefaultExecutionOrder(900),DisallowMultipleComponent,RequireComponent(typeof(BoxCollider))]
public sealed class PortalComponent : MonoBehaviour,IInteractable
{
    internal static readonly List<PortalComponent> Active=new();
    public string id;
    [Range(0,.1f)] public float transitionDepth=.025f;
    [Tooltip("Null denotes open world. Generated interiors use their node root.")] public Transform sourceSpace;
    public PortalComponent destination;
    public Vector2 size=new(2,3);
    public bool isOpen=true;
    [Tooltip("When disabled only this endpoint can initiate a crossing.")] public bool bidirectional=true;
    public TraversalMode traversal=TraversalMode.Automatic;
    public PortalViewMode renderMode=PortalViewMode.RenderTexture;
    public LayerMask allowedEntityMask=~0;
    public bool preserveVelocity=true,preserveRotation=true,requireFullFit=true;
    [Min(0)] public float activationDistance=6,traversalBuffer=.2f,exitOffset=.03f;
    [Tooltip("Optional moving reference. Defaults to parent body.")] public Rigidbody referenceBody;
    BoxCollider gate;
    internal bool IsGate(Collider c)=>c==(gate?gate:GetComponent<BoxCollider>());
    Matrix4x4 previous;
    Vector3 lastPosition,linear,angular;
    Quaternion lastRotation;
    float blockedUntil;
    public string Failure {get;private set;}
    public bool Ready=>destination && destination!=this && destination.isActiveAndEnabled &&
        destination.destination==this && isOpen && destination.isOpen && destination.size==size &&
        size.x>0 && size.y>0 && transform.lossyScale==Vector3.one && destination.transform.lossyScale==Vector3.one;
    public bool CanDepart=>Ready && destination.bidirectional && traversal!=TraversalMode.Disabled;
    public string InteractionPrompt=>Time.time<blockedUntil?Failure:
        !Ready?name+" • Closed":name+" → "+destination.name;
    public bool CanInteract(GameObject actor)=>traversal==TraversalMode.Interaction &&
        actor.TryGetComponent<SpatialEntity>(out var e) && e.space==sourceSpace;
    public void Interact(GameObject actor)
    {
        if(CanInteract(actor)) TryTransfer(actor.GetComponent<SpatialEntity>());
    }

    void OnEnable()
    {
        gate=GetComponent<BoxCollider>();
        PassageContact.Apply(gate);
        if(!referenceBody) referenceBody=GetComponentInParent<Rigidbody>();
        previous=transform.worldToLocalMatrix;
        lastPosition=transform.position;lastRotation=transform.rotation;
        Active.Add(this);
        UpdateGate();
    }
    void Start()=>UpdateGate();
    void OnDisable()
    {
        Active.Remove(this);
        if(gate) gate.isTrigger=false;
    }

    public void Connect(PortalComponent other)
    {
        if(!other || other==this) return;
        if(destination && destination.destination==this) destination.destination=null;
        if(other.destination && other.destination.destination==other) other.destination.destination=null;
        destination=other;other.destination=this;
        UpdateGate();other.UpdateGate();
    }

    [ContextMenu("Toggle passage")]
    void TogglePassage()
    {
        SetOpen(!isOpen);
    }

    public void SetOpen(bool value)
    {
        isOpen=value;
        if(destination && destination.destination==this) destination.isOpen=isOpen;
        if(Application.isPlaying) {UpdateGate();if(destination) destination.UpdateGate();}
    }

    void UpdateGate()
    {
        if(!gate) return;
        Vector3 dimensions=new(Mathf.Max(.01f,size.x),Mathf.Max(.01f,size.y),.025f);
        if(gate.size!=dimensions) gate.size=dimensions;
        bool pass=CanDepart && traversal==TraversalMode.Automatic;
        if(gate.isTrigger!=pass) gate.isTrigger=pass;
    }

    void FixedUpdate()
    {
        UpdateGate();
        if(!referenceBody)
        {
            linear=(transform.position-lastPosition)/Time.fixedDeltaTime;
            (transform.rotation*Quaternion.Inverse(lastRotation)).ToAngleAxis(out var angle,out var axis);
            angular=axis*(Mathf.DeltaAngle(0,angle)*Mathf.Deg2Rad/Time.fixedDeltaTime);
            lastPosition=transform.position;lastRotation=transform.rotation;
        }
    }

    internal Vector3 Angular=>referenceBody?referenceBody.angularVelocity:angular;
    internal Vector3 Speed(Vector3 point)=>referenceBody?referenceBody.GetPointVelocity(point):
        linear+Vector3.Cross(angular,point-transform.position);

    /// <summary>Flip local X and Z so a front-to-back approach leaves along destination +Z with Y preserved.</summary>
    public Quaternion Mapping=>destination.transform.rotation*Quaternion.Euler(0,180,0)*Quaternion.Inverse(transform.rotation);
    public Vector3 MapPoint(Vector3 p)=>destination.transform.position+Mapping*(p-transform.position);
    internal Vector3 PreviousLocal(Vector3 point)=>previous.MultiplyPoint3x4(point);
    void LateUpdate()=>previous=transform.worldToLocalMatrix;

    bool Fail(string reason)
    {
        Failure=reason;blockedUntil=Time.time+1.5f;
        return false;
    }

    /// <summary>Validate both endpoint frames and the destination before committing the transfer.</summary>
    public bool TryTransfer(SpatialEntity e)=>TryTransfer(e,null);

    internal bool FitsOpening(Vector3 center,Vector3 extent,Quaternion rotation)
    {
        var local=transform.InverseTransformPoint(center);
        var inverse=Quaternion.Inverse(rotation);
        float x=requireFullFit?Radius(extent,inverse*transform.right):0;
        float y=requireFullFit?Radius(extent,inverse*transform.up):0;
        return Mathf.Abs(local.x)+x<=size.x*.5f+.001f && Mathf.Abs(local.y)+y<=size.y*.5f+.001f;
    }

    internal bool TryTransfer(SpatialEntity e,Vector3? crossing)
    {
        if(!isActiveAndEnabled || !CanDepart || !e || !e.isActiveAndEnabled || e.space!=sourceSpace ||
            (allowedEntityMask.value & (1<<e.gameObject.layer))==0 ||
            (e.LastExit==this && !(crossing.HasValue && e.Controller && traversal==TraversalMode.Automatic &&
                destination.traversal==TraversalMode.Automatic && bidirectional)))
            return Fail("Passage unavailable");
        var center=e.Center;
        Vector3 local=transform.InverseTransformPoint(center);
        if(Mathf.Abs(local.z)>activationDistance || (traversal==TraversalMode.Interaction && local.z<0))
            return Fail("Out of reach");
        var extent=e.Bounds.extents;
        var contact=crossing??(center-transform.forward*local.z);
        if(!FitsOpening(contact,extent,Quaternion.identity) || !FitsOpening(center,extent,Quaternion.identity))
            return Fail("Opening too small");
        if(traversal==TraversalMode.Interaction && !e.ClearPath(center,contact,Quaternion.identity,this,destination))
            return Fail("Entrance blocked");
        var q=Mapping;
        var rotation=preserveRotation?q:Quaternion.identity;
        // An upright controller cannot rotate the eye-to-centre vector like a rigid body.
        // Map the same eye used by PortalRenderer, then recover the upright capsule centre.
        bool continuous=traversal==TraversalMode.Automatic && destination.traversal==TraversalMode.Automatic && bidirectional;
        var eyeOffset=continuous && e.Controller ? e.ReferencePoint-center : Vector3.zero;
        var newCenter=MapPoint(center+eyeOffset)-eyeOffset;
        var normal=destination.transform.forward;
        if(!continuous || !e.Controller)
        {
            float clear=Mathf.Max(.01f,exitOffset);
            if(destination.traversal!=TraversalMode.Automatic || !bidirectional)
                clear+=Radius(extent,transform.forward)+.03f;
            newCenter+=normal*Mathf.Max(0,clear+local.z);
        }
        var orientation=e.Controller?Quaternion.identity:rotation;
        var start=MapPoint(contact+eyeOffset)-eyeOffset;
        if(!destination.FitsOpening(start,extent,orientation) ||
           !destination.FitsOpening(newCenter,extent,orientation) ||
           !e.ClearPath(start,newCenter,orientation,this,destination)) return Fail("Destination blocked");
        var v=preserveVelocity?q*(e.Velocity-Speed(center))+destination.Speed(newCenter):Vector3.zero;
        var spin=preserveVelocity?q*(e.Spin-Angular)+destination.Angular:Vector3.zero;
        e.Transfer(destination,newCenter,rotation,v,spin);
        Failure=null;blockedUntil=0;
        return true;
    }

    internal static float Radius(Vector3 e,Vector3 axis)=>
        Mathf.Abs(e.x*axis.x)+Mathf.Abs(e.y*axis.y)+Mathf.Abs(e.z*axis.z);

    void OnDrawGizmosSelected()
    {
        Gizmos.color=Ready?Color.cyan:Color.yellow;
        Gizmos.matrix=transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero,new(size.x,size.y,.02f));
        Gizmos.DrawLine(Vector3.zero,Vector3.forward);
    }
}
