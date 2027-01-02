using System;
using UnityEngine;
using Blueprint=InternalExternalStructureBlueprint;

[RequireComponent(typeof(WorldRun))]
public sealed class StructureSpawnPoint : MonoBehaviour
{
    public Blueprint submarine;
    public WorldSpawn vessel=new();
    public bool staticStructure;
    [Min(.1f)] public float maxSpeed=9;
    [Tooltip("Unique interior origin offset for this structure, in metres.")]
    public Vector3 interiorOffset;
    public StructureComponent Structure {get;private set;}
    public SubmarineComponent Vessel=>Structure?Structure.GetComponent<SubmarineComponent>():null;
    public Blueprint Source=>deployed?deployed:submarine;
    Blueprint deployed;
    WorldRun run;

    void OnEnable()
    {
        run=GetComponent<WorldRun>();
        run.Preparing+=Spawn;
        run.Stopping+=Clear;
        if(run.ActiveProfile) Spawn();
    }
    void OnDisable()
    {
        run.Preparing-=Spawn;
        run.Stopping-=Clear;
        Clear();
    }
    void OnDestroy(){if(deployed) Destroy(deployed);}
    void Clear(){Retire(Structure);Structure=null;}
    internal static void Retire(StructureComponent old)
    {
        if(!old) return;
        foreach(var console in old.GetDevices<CommandConsoleComponent>()) console.Leave();
        old.gameObject.SetActive(false);
        Destroy(old.gameObject);
    }
    void Spawn()
    {
        if(!Source) return;
        foreach(var point in GetComponents<StructureSpawnPoint>())
            if(point!=this && point.Structure && point.interiorOffset==interiorOffset)
                throw new InvalidOperationException("Choose a separate Interior Offset for each structure.");
        Structure=Build(Source,staticStructure,null);
    }
    internal void Commit(StructureComponent next,Blueprint data,bool stationary)
    {
        Clear();
        if(deployed) Destroy(deployed);
        Structure=next;
        deployed=data;
        staticStructure=stationary;
    }

    internal StructureComponent Build(Blueprint submarine,bool stationary,Transform replacedActor)
    {
        var bounds=run.Envelope(run.ActiveProfile);
        var old=Structure;
        if(!submarine.models || submarine.Nodes.Count==0) throw new InvalidOperationException("Submarine needs a model set and node.");
        var root=new GameObject(submarine.structureName);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,gameObject.scene);
        try
        {
            root.transform.SetPositionAndRotation(run.Resolve(vessel),Quaternion.Euler(0,vessel.yaw,0));
            var s=root.AddComponent<StructureComponent>();
            if(!stationary) root.AddComponent<SubmarineComponent>();
            s.blueprint=submarine;
            s.interiorOrigin=new GameObject("Isolated cabin").transform;
            s.interiorOrigin.SetParent(root.transform,false);
            s.interiorOrigin.position=transform.position+interiorOffset+Vector3.up*(Mathf.Min(run.verticalLimits.x,run.ActiveProfile.elevation.x)-500);
            s.interiorOrigin.rotation=Quaternion.identity;
            s.Generate();
            Physics.SyncTransforms();
            foreach(var node in s.Instance.Nodes)
            {
                var hull=s.ExteriorNode(node);
                if(!stationary)
                {
                    if(!hull.TryGetComponent<Rigidbody>(out var body) || body.isKinematic)
                        throw new InvalidOperationException("The submarine requires a dynamic hull with positive mass.");
                    body.maxLinearVelocity=Mathf.Max(.1f,maxSpeed);
                    body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                }
                var box=new Bounds(hull.position,Vector3.zero);
                foreach(var c in hull.GetComponentsInChildren<Collider>())
                    if(c.enabled && !c.isTrigger) box.Encapsulate(c.bounds);
                if(!bounds.Contains(box.min) || !bounds.Contains(box.max)) throw new InvalidOperationException("Submarine outside navigation limits.");
                foreach(var hit in Physics.OverlapBox(box.center,box.extents,Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
                    if(!hit.transform.IsChildOf(root.transform) && !(old && hit.transform.IsChildOf(old.transform)) && !(replacedActor && hit.transform.IsChildOf(replacedActor)))
                        throw new InvalidOperationException("Submarine spawn obstructed by "+hit.name+". Move the vessel or raise its offset.");
            }
            return s;
        }
        catch{root.SetActive(false);Destroy(root);throw;}
    }
}
