using System.Collections.Generic;
using UnityEngine;
using Blueprint=InternalExternalStructureBlueprint;
using Node=InternalExternalStructureBlueprint.Node;

/// <summary>Builds independent frames from an instance-owned copy of the blueprint.</summary>
[DisallowMultipleComponent]
public sealed class StructureComponent : MonoBehaviour
{
    // Stable across regeneration of this instance. Blueprint and equipment IDs remain content-local.
    public string InstanceId {get;}=System.Guid.NewGuid().ToString("N");
    public Blueprint blueprint;
    [Tooltip("Defaults to this Transform. Assign different frames to separate the two views.")]
    public Transform interiorOrigin, exteriorOrigin;
    public Blueprint Instance {get; private set;}
    readonly Dictionary<(Node,Side),Representation> views=new();
    public Transform InteriorNode(Node n)=>Root(n,Side.Interior);
    public Transform Displacement(Node n)=>views[(n,Side.Exterior)].Displacement;
    public Transform ExteriorNode(Node n)=>Root(n,Side.Exterior);
    Transform Root(Node n,Side s)=>views.TryGetValue((n,s),out var v)?v.root:null;

    /// <summary>Raised after the geometry and colliders of one side are ready.</summary>
    public event System.Action<Node,Side,Transform> NodeBuilt;

    readonly Dictionary<string,StructureDeviceComponent> devices=new();
    public int DeviceVersion {get;private set;}
    public bool RegisterDevice(StructureDeviceComponent device)
    {
        if(!device || device.Owner!=this || string.IsNullOrEmpty(device.Id)) return false;
        if(devices.TryGetValue(device.Id,out var current) && current) return current==device;
        devices[device.Id]=device;
        DeviceVersion++;
        return true;
    }
    public void UnregisterDevice(StructureDeviceComponent device)
    {
        if(!device || GetDeviceById(device.Id)!=device) return;
        devices.Remove(device.Id);DeviceVersion++;
    }
    public StructureDeviceComponent GetDeviceById(string id)=>
        !string.IsNullOrEmpty(id) && devices.TryGetValue(id,out var d) && d?d:null;
    /// <summary>Filter by class or capability, optionally inside one logical node.</summary>
    public IEnumerable<T> GetDevices<T>(Node node=null) where T:class
    {
        foreach(var d in devices.Values) if(d && (node==null || d.Node==node) && d is T result) yield return result;
    }
    public PortalComponent Endpoint(Node n,Side side,string id)=>
        !string.IsNullOrEmpty(id) && views.TryGetValue((n,side),out var v)?v.anchors.GetValueOrDefault(id):null;

    void Install(Node n)
    {
        foreach(var p in n.Props)
        {
            if(p.devices.Count==0 || p.side==Side.Both || Instance.models.Prop(p.type)?.physical!=false) continue;
            var t=views[(n,p.side)].Prop(p.id);
            if(!t) continue;
            foreach(var s in p.devices)
            {
                if(s==null || string.IsNullOrEmpty(s.id)) continue;
                var d=GetDeviceById(s.id);
                if(d && d.transform!=t){Debug.LogWarning("Duplicate device "+s.id,this);continue;}
                if(!d)
                {
                    foreach(var existing in t.GetComponents<StructureDeviceComponent>())
                        if(existing.Settings==s) {d=existing;break;}
                    if(!d) d=StructureDeviceComponent.Install(t.gameObject,s.kind);
                }
                d.Attach(this,n,p,s);
            }
        }
    }
    public SignalGraph Wiring {get;private set;}
    int wiredVersion=-1;
    DeviceBus bus;
    void FixedUpdate()=>StepWiring(Time.fixedDeltaTime);

    /// <summary>Advance a local signal snapshot in seconds. Runtime scheduling belongs to FixedUpdate.</summary>
    public void StepWiring(float seconds)
    {
        if(!Instance || !isActiveAndEnabled || !float.IsFinite(seconds) || seconds<=0) return;
        EnsureWiring();
        bus.Tick(seconds);
    }

    void EnsureWiring()
    {
        if(wiredVersion!=DeviceVersion)
        {
            bus?.Disconnect();
            bus=new DeviceBus(this);
            Wiring=bus.graph;
            wiredVersion=DeviceVersion;
            foreach(var problem in Wiring.errors) Debug.LogWarning(problem,this);
        }
    }
    public void InvalidateWiring(){bus?.Disconnect();bus=null;Wiring=null;wiredVersion=-1;}
    void OnDisable()=>InvalidateWiring();
    void ResolveDevices()
    {
        foreach(var device in devices.Values) if(device) device.ResolveReferences();
        // Establish the counter baseline before a button can be pressed in Update.
        if(isActiveAndEnabled) EnsureWiring();
    }

    void Start() { if(blueprint && !Instance) Generate(); }
    void OnDestroy()=>Clear();
    GameObject equipment;
    void Clear()
    {
        if(equipment){equipment.SetActive(false);Release(equipment);}
        InvalidateWiring();
        foreach(var view in views.Values) view.Dispose();
        views.Clear();devices.Clear();DeviceVersion++;
        if(Instance) Release(Instance);
    }

    /// <summary>Resets runtime edits and rebuilds both frames.</summary>
    public void Generate()
    {
        Clear();
        if(!blueprint || !blueprint.models) return;
        Instance=blueprint.Copy();
        if(Instance.equipment.asset)
            equipment=Instantiate(Instance.equipment.asset,exteriorOrigin?exteriorOrigin:transform,false);
        foreach(var n in Instance.Nodes)
        {
            BuildInterior(n);BuildExterior(n);RefreshAnchors(n);Install(n);
        }
        ResolveDevices();
    }

    public Node AddNode(Vector3 position)
    {
        var n=Instance.AddNode(position);
        RebuildNode(n);
        return n;
    }

    public void RemoveNode(Node n)
    {
        if(!Instance.RemoveNode(n)) return;
        foreach(var p in n.Props)
            foreach(var s in p.devices)
                if(s!=null && GetDeviceById(s.id) is StructureDeviceComponent d && d.Node==n) UnregisterDevice(d);
        for(int i=0;i<2;i++)
            if(views.Remove((n,(Side)i),out var v)) v.Dispose();
    }

    public void BuildInterior(Node n)=>Build(n,Side.Interior,interiorOrigin);
    public void BuildExterior(Node n)=>Build(n,Side.Exterior,exteriorOrigin);
    public void RebuildNode(Node n)
    {
        BuildInterior(n); BuildExterior(n);
        RefreshAnchors(n);Install(n);ResolveDevices();
    }

    /// <summary>Recreate only endpoint objects after changing logical anchors.</summary>
    public void RefreshAnchors(Node n)
    {
        var inner=views[(n,Side.Interior)];
        var outer=views[(n,Side.Exterior)];
        inner.ClearAnchors();outer.ClearAnchors();
        foreach(var a in n.access)
        {
            if(!a.portal || a.side==Side.Both) continue;
            var view=a.side==Side.Interior?inner:outer;
            var t=new GameObject(a.side+" • "+a.id).transform;
            t.SetParent(view.root,false);
            t.SetLocalPositionAndRotation(a.position,a.rotation);
            var gate=t.gameObject.AddComponent<PortalComponent>();
            gate.transitionDepth=a.transitionDepth;gate.id=a.id;gate.size=a.dimensions;gate.isOpen=a.open;
            gate.sourceSpace=a.side==Side.Interior?inner.root:null;
            gate.traversal=a.traversal;gate.renderMode=a.view;gate.bidirectional=a.bidirectional;
            view.anchors.Add(a.id,gate);
        }
        foreach(var a in n.access)
        {
            if(!a.portal || string.IsNullOrEmpty(a.linkedId)) continue;
            var src=a.side==Side.Interior?inner:outer;
            if(src.anchors.TryGetValue(a.id,out var gate) &&
                (inner.anchors.TryGetValue(a.linkedId,out var peer) || outer.anchors.TryGetValue(a.linkedId,out peer)))
                gate.destination=peer;
        }
        // Direct anchor refresh also replaces the destination's visual children.
        foreach(var door in GetDevices<StructureDoorComponent>(n)) door.ResolveReferences();
    }

    void Build(Node n,Side side,Transform parent)
    {
        if(!views.TryGetValue((n,side),out var view))
            views[(n,side)]=view=new Representation(parent?parent:transform,side);
        // A simulated exterior may already have travelled away from the blueprint pose.
        bool moving=side==Side.Exterior && view.root.TryGetComponent<Rigidbody>(out _);
        view.Build(Instance,n,!moving);
        NodeBuilt?.Invoke(n,side,view.root);
    }

    /// <summary>Synchronizes only prop instances after editing their logical records.</summary>
    public void RefreshProps(Node n)
    {
        for(int i=0;i<2;i++)
            if(views.TryGetValue((n,(Side)i),out var v)) v.SyncProps(Instance,n);
        Install(n);ResolveDevices();
        FixedPropsChanged?.Invoke(n);
    }

    public event System.Action<Node> FixedPropsChanged;

    static void Release(Object o)
    {
        if(!o) return;
        if(Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }

    /// <summary>One generated node side. Its root, mesh and unchanged prop instances survive rebuilds.</summary>
    public sealed class Representation
    {
        internal readonly Dictionary<string,PortalComponent> anchors=new();
        internal void ClearAnchors()
        {
            foreach(var gate in anchors.Values)
                if(gate) {gate.gameObject.SetActive(false);Release(gate.gameObject);}
            anchors.Clear();
        }
        public readonly Transform root;
        readonly Side side;
        readonly Mesh mesh=new(){name="Structure panels",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
        readonly List<Vector3> vertices=new();
        readonly List<Vector2> uv=new();
        readonly List<Material> materials=new();
        readonly List<List<int>> indices=new();
        readonly Dictionary<string,Transform> objects=new();
        readonly HashSet<string> stale=new();
        readonly Material fallback;
        Transform panels;
        public Transform Displacement {get; private set;}
        public int? PreviewFloor;
        public bool HideRoof,HideWalls;

        public Representation(Transform parent,Side side)
        {
            this.side=side;
            root=new GameObject(side+"Node").transform;
            root.SetParent(parent,false);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            fallback=root.gameObject.AddComponent<MeshRenderer>().sharedMaterial;
            if(!fallback)
            {
                fallback=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                ownsMaterial=true;
            }
        }
        readonly bool ownsMaterial;
        public void Dispose()
        {
            foreach(var t in objects.Values) if(t && t.parent!=root) Release(t.gameObject);
            if(root) {root.gameObject.SetActive(false); Release(root.gameObject);}
            Release(mesh);
            if(ownsMaterial) Release(fallback);
        }
        public Transform Prop(string id)=>objects.GetValueOrDefault(id);

        public void UpdateTransform(Blueprint.Placement p)
        {
            if(!objects.TryGetValue(p.id,out var t) || !t) return;
            t.SetLocalPositionAndRotation(p.position,p.rotation);
            t.localScale=p.scale;
        }

        /// <summary>Resolve a mesh or collider child to its logical placement on this side.</summary>
        public string OwnerOf(Transform child)
        {
            while(child && child.parent!=root) child=child.parent;
            if(child)
                foreach(var entry in objects)
                    if(entry.Value==child) return entry.Key;
            return null;
        }

        public void RemoveVisual(string key)
        {
            if(!objects.Remove(key,out var t) || !t) return;
            // Edit mode may destroy the object without invoking MonoBehaviour.OnDisable.
            foreach(var device in t.GetComponents<StructureDeviceComponent>())
                if(device.Owner) device.Owner.UnregisterDevice(device);
            t.gameObject.SetActive(false);
            Release(t.gameObject);
        }

        /// <summary>Apply a single placement without touching the structural mesh.</summary>
        public void SyncProp(Blueprint data,Blueprint.Placement p)
        {
            var type=data.models.Prop(p.type);
            if((type!=null && type.physical && p.side==Side.Both && side==Side.Exterior) || (p.side!=Side.Both && p.side!=side) || type==null)
            {
                RemoveVisual(p.id);
                return;
            }
            if(!objects.TryGetValue(p.id,out var t) || !t)
            {
                objects[p.id]=t=new GameObject(type.ToString()).transform;
                t.SetParent(root,false);
                var model=p.model.asset?p.model.asset:type.prefab;
                if(model) Instantiate(model,t,false);
                else
                {
                    var shape=GameObject.CreatePrimitive(type.primitive);
                    shape.transform.SetParent(t,false);
                    shape.transform.localScale=type.size;
                    if(type.material) shape.GetComponent<Renderer>().sharedMaterial=type.material;
                }
            }
            else if(Application.isPlaying && type.physical) return;
            UpdateTransform(p);
            if(!Application.isPlaying || !type.physical) return;
            // Detach after the origin has been positioned by the node builder.
            var rb=t.gameObject.AddComponent<Rigidbody>();
            rb.mass=Mathf.Max(.01f,type.mass);
            var entity=t.gameObject.AddComponent<SpatialEntity>();
            entity.PropId=p.id;
            entity.space=side==Side.Interior?root:null;
            t.gameObject.AddComponent<Grabbable>().allowGrab=type.grabbable;
            var liquid=t.gameObject.AddComponent<LiquidInteractionComponent>();
            liquid.SetMass(Mathf.Max(.01f,type.mass));
            liquid.SetVolume(type.volume);
        }

        public void SyncProps(Blueprint data,Node node)
        {
            stale.Clear();
            foreach(var key in objects.Keys) stale.Add(key);
            foreach(var p in node.Props)
            {
                stale.Remove(p.id);
                SyncProp(data,p);
            }
            foreach(var key in stale) RemoveVisual(key);
        }

        public void Build(Blueprint data,Node node,bool resetPose=true)
        {
            root.name=side+"Node "+node.id;
            if(resetPose) root.SetLocalPositionAndRotation(node.position,node.rotation);
            if(panels) {panels.gameObject.SetActive(false); Release(panels.gameObject);}
            panels=new GameObject("Structure").transform;
            panels.SetParent(root,false);
            vertices.Clear(); uv.Clear(); materials.Clear();
            foreach(var list in indices) list.Clear();
            bool inside=side==Side.Interior;
            if(!inside && Application.isPlaying)
            {
                Displacement=new GameObject("Displacement").transform;
                Displacement.SetParent(panels,false);
            }
            Vector3 size=data.cellSize;
            foreach(var p in node.Parts)
            {
                if(PreviewFloor.HasValue && !p.cells.Exists(c=>c.y==PreviewFloor.Value)) continue;
                var type=data.models.Part(p.type);
                if(Displacement)
                    foreach(var cell in p.cells)
                    {
                        var sensor=Displacement.gameObject.AddComponent<BoxCollider>();
                        sensor.center=Vector3.Scale(cell,size);
                        sensor.size=size;
                        sensor.isTrigger=true;
                    }
                var prefab=inside?type.interiorPrefab:type.prefab;
                var variant=(inside?p.inside:p.outside).asset;
                if(variant || prefab)
                {
                    var model=Instantiate(variant?variant:prefab,panels,false);
                    model.transform.SetLocalPositionAndRotation(Vector3.Scale(p.anchor,size),Quaternion.Euler(0,p.turns*90,0));
                    if(prefab) continue;
                }
                Material mat=inside?type.interiorMaterial:type.material;
                if(!mat) mat=fallback;
                int group=materials.IndexOf(mat);
                if(group<0)
                {
                    group=materials.Count;
                    materials.Add(mat);
                    if(group==indices.Count) indices.Add(new());
                }
                foreach(var c in p.cells)
                {
                    if(PreviewFloor.HasValue && c.y!=PreviewFloor.Value) continue;
                    for(int axis=0;axis<3;axis++)
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var d=Vector3Int.zero;
                        d[axis]=sign;
                        if((HideRoof && d.y>0)||(HideWalls && d.y==0)) continue;
                        var f=node.Face(c,d,side);
                        bool open=node.OpenFace(data.models,f);
                        if(open && !f.partial) continue;
                        Vector2 half=f.Span(size)*.5f;
                        bool shared=node.GetPart(c+d)!=null;
                        if(!open) Panel(-half,half);
                        else for(int segment=0;segment<4;segment++)
                            if(f.Panel(size,c,segment,out var lo,out var hi)) Panel(lo,hi);

                        void Panel(Vector2 min,Vector2 max)
                        {
                            if(max.x<=min.x || max.y<=min.y) return;
                            var face=Vector3.Scale((Vector3)c+(Vector3)d*.5f,size);
                            face[f.U]+=(min.x+max.x)*.5f;
                            face[f.V]+=(min.y+max.y)*.5f;
                            var extent=size;
                            extent[f.U]=max.x-min.x;
                            extent[f.V]=max.y-min.y;
                            extent[axis]=Mathf.Min(size[axis],data.wallThickness);
                            // A shared divider has two viewing sides and one physical slab.
                            if(!shared || sign>0) Box(shared?face:face+(Vector3)d*((inside?1:-1)*extent[axis]*.5f),extent,open && f.partial);
                            var u=Vector3.zero; var v=Vector3.zero;
                            int a=(axis+1)%3,b=(axis+2)%3;
                            u[a]=extent[a]*.5f;
                            v[b]=extent[b]*.5f*sign*(inside?-1:1);
                            int k=vertices.Count;
                            vertices.Add(face-u-v);vertices.Add(face+u-v);
                            vertices.Add(face+u+v);vertices.Add(face-u+v);
                            uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.one);uv.Add(Vector2.up);
                            var tris=indices[group];
                            tris.Add(k);tris.Add(k+1);tris.Add(k+2);
                            tris.Add(k);tris.Add(k+2);tris.Add(k+3);
                        }
                    }
                }
            }
            if(inside) foreach(var pool in node.pools)
            if(pool.enabled && pool.Problem(data,node)==null &&
               (!PreviewFloor.HasValue || PreviewFloor.Value==pool.cell.y))
            {
                var center=pool.Bottom(size)+Vector3.up*(pool.deck*.5f);
                var material=data.models.Part(node.GetPart(pool.cell).type).interiorMaterial;
                var area=pool.Span(size);
                for(int sign=-1;pool.deck>0 && sign<=1;sign+=2)
                {
                    float x=(area.x-pool.opening.x)*.5f,z=(area.y-pool.opening.y)*.5f;
                    Deck(center+Vector3.right*(sign*(area.x-x)*.5f),new(x,pool.deck,area.y));
                    Deck(center+Vector3.forward*(sign*(area.y-z)*.5f),new(pool.opening.x,pool.deck,z));
                }
                if(Application.isPlaying)
                {
                    var water=new GameObject(pool.label);
                    water.transform.SetParent(panels,false);
                    water.AddComponent<MoonpoolComponent>().Build(pool,size);
                }
                void Deck(Vector3 point,Vector3 span)
                {
                    var slab=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    slab.name="Deck";
                    slab.transform.SetParent(panels,false);
                    slab.transform.localPosition=point; slab.transform.localScale=span;
                    if(material) slab.GetComponent<Renderer>().sharedMaterial=material;
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetUVs(0,uv);
            mesh.subMeshCount=materials.Count;
            for(int i=0;i<materials.Count;i++) mesh.SetTriangles(indices[i],i,false);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            root.GetComponent<MeshRenderer>().SetSharedMaterials(materials);
            SyncProps(data,node);
        }

        void Box(Vector3 center,Vector3 size,bool guard)
        {
            var box=panels.gameObject.AddComponent<BoxCollider>();
            box.center=center;
            if(guard) PassageContact.Apply(box);
            box.size=size;
        }
    }
}
