using UnityEngine;

/// <summary>Retractable panel. An offset jamb control stays reachable while open.</summary>
public sealed class StructureDoorComponent:StructureDeviceComponent,IInteractable
{
    BoxCollider panel;
    MeshRenderer visual,opposite;
    // Closing a portal stops its camera. The other side still needs a visible
    // panel, but its gate already provides collision and owns the crossing.
    void SyncOpposite(PortalComponent gate)
    {
        if(!gate || !gate.destination || !visual || !visual.TryGetComponent<MeshFilter>(out var source))
        {
            ReleaseOpposite();
            return;
        }
        var parent=gate.destination.transform;
        if(opposite && opposite.transform.parent!=parent) ReleaseOpposite();
        if(!opposite)
        {
            var go=new GameObject("Door • opposite panel",typeof(MeshFilter),typeof(MeshRenderer));
            go.layer=visual.gameObject.layer;
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            opposite=go.GetComponent<MeshRenderer>();
            opposite.sharedMaterials=visual.sharedMaterials;
        }
        var t=visual.transform;
        opposite.transform.SetPositionAndRotation(gate.MapPoint(t.position),gate.Mapping*t.rotation);
        opposite.transform.localScale=t.lossyScale;
        opposite.enabled=!Open;
    }

    void ReleaseOpposite()
    {
        if(!opposite) return;
        opposite.enabled=false;
        if(Application.isPlaying) Destroy(opposite.gameObject);
        else DestroyImmediate(opposite.gameObject);
        opposite=null;
    }
    void OnDestroy()=>ReleaseOpposite();
    DoorSettings Config=>(DoorSettings)Settings;
    readonly Collider[] hits=new Collider[32];
    public bool Open {get;private set;}
    public bool Permitted {get;internal set;}=true;
    public string InteractionPrompt=>Open?"Close door":"Open door";
    public bool CanInteract(GameObject actor)=>Operational && Permitted && !Config.locked;
    public void Interact(GameObject actor)=>Execute(DeviceCommand.Toggle);

    public override void ResolveReferences()
    {
        if(panel)
        {
            var gate=Owner.Endpoint(Node,Prop.side,Config.anchor);
            if(gate && gate.destination) gate.SetOpen(Open);
            SyncOpposite(gate);
            return;
        }
        panel=GetComponentInChildren<BoxCollider>();
        if(!panel) return;
        PassageContact.Apply(panel);
        visual=panel.GetComponent<MeshRenderer>();
        var button=GameObject.CreatePrimitive(PrimitiveType.Cube);
        button.transform.SetParent(transform,false);
        button.transform.localPosition=new Vector3(.58f,0,0);
        button.transform.localScale=new Vector3(.15f,.22f,.22f);
        SetOpen(Config.open);
    }
    bool Occupied(Vector3 p,Vector3 half,Quaternion rotation)
    {
        int n=Physics.OverlapBoxNonAlloc(p,half,hits,rotation,~0,QueryTriggerInteraction.Ignore);
        if(n==hits.Length) return true;
        for(int i=0;i<n;i++)
        {
            var hit=hits[i];
            if(hit.transform.IsChildOf(transform)) continue;
            if(hit is CharacterController || (hit.attachedRigidbody && hit.attachedRigidbody!=Body)) return true;
        }
        return false;
    }
    bool SetOpen(bool value)
    {
        if(!panel || !visual) return false;
        var gate=Owner.Endpoint(Node,Prop.side,Config.anchor);
        if(!string.IsNullOrEmpty(Config.anchor) && (!gate || !gate.destination)) return false;
        if(!value)
        {
            var t=panel.transform;
            if(Occupied(t.position,t.lossyScale*.5f+Vector3.one*.04f,t.rotation)) return false;
            if(gate && (Occupied(gate.transform.position,new(gate.size.x*.5f,gate.size.y*.5f,.12f),gate.transform.rotation) ||
                Occupied(gate.destination.transform.position,new(gate.size.x*.5f,gate.size.y*.5f,.12f),gate.destination.transform.rotation))) return false;
        }
        Open=value;visual.enabled=panel.enabled=!value;
        if(gate) gate.SetOpen(value);
        SyncOpposite(gate);
        return true;
    }
    public override bool Execute(DeviceCommand command,string argument=null)
    {
        if(command is DeviceCommand.Open or DeviceCommand.Close or DeviceCommand.Toggle)
            return Operational && Permitted && !Config.locked && SetOpen(command==DeviceCommand.Toggle?!Open:command==DeviceCommand.Open);
        return base.Execute(command,argument);
    }
}
