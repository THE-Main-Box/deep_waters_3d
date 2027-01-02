using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName="Construction/Internal External Structure Blueprint")]
public sealed class InternalExternalStructureBlueprint : ScriptableObject
{
    public string id = Guid.NewGuid().ToString("N"), structureName;
    public ModelSet models;
    public EquipmentPrefab equipment=new();

    // Unity prefab references retain child links, components and persistent UnityEvents.
    [Serializable]
    public sealed class EquipmentPrefab
    {
        public GameObject asset;
        public string key;
        public EquipmentPrefab Copy()=>new(){asset=asset,key=key};
    }

    public IEnumerable<EquipmentPrefab> Equipment()
    {
        yield return equipment;
        foreach(var node in nodes)
        {
            foreach(var part in node.Parts){yield return part.inside;yield return part.outside;}
            foreach(var prop in node.Props) yield return prop.model;
        }
    }
    public List<Wire> wires=new();
    [Tooltip("Cell spacing in metres. Cell coordinates specify centers.")]
    public Vector3 cellSize = new(4,3,4);
    [Tooltip("Thickness in metres of the interior box colliders."),Min(.01f)]
    public float wallThickness = .1f;
    [SerializeField, Tooltip("Use Tools/Deep Waters/Construction for occupancy and connections.")] List<Node> nodes = new();
    public IReadOnlyList<Node> Nodes => nodes;

    /// <summary>Creates independent logical data while sharing catalog assets.</summary>
    public InternalExternalStructureBlueprint Copy()
    {
        var copy=Instantiate(this);
        copy.hideFlags=HideFlags.HideAndDontSave;
        return copy;
    }

    void OnValidate()
    {
        cellSize=Vector3.Max(cellSize,Vector3.one*.1f);
        wallThickness=Mathf.Clamp(wallThickness,.01f,Mathf.Min(cellSize.x,Mathf.Min(cellSize.y,cellSize.z))*.45f);
    }

    public Node AddNode(Vector3 position=default)
    {
        var n=new Node { position=position };
        nodes.Add(n);
        return n;
    }

    public bool RemoveNode(Node node) => nodes.Remove(node);

    [Serializable]
    public class Placement
    {
        public string id=Guid.NewGuid().ToString("N"), type;
        public EquipmentPrefab model=new();
        public MountRules mount=new();
        public Side side;
        public Vector3 position;
        public Quaternion rotation=Quaternion.identity;
        public Vector3 scale=Vector3.one;
        [SerializeReference] public List<DeviceSettings> devices=new();
    }

    [Serializable]
    public sealed class Access
    {
        public string id=Guid.NewGuid().ToString("N"), linkedId;
        [Tooltip("Choose one representation per access point.")]
        public Side side;
        public Vector3 position;
        public Quaternion rotation=Quaternion.identity;
        public Vector2 dimensions=new(1,2);
        public bool portal,open=true,bidirectional=true;
        [Tooltip("Move both ends together in node coordinates. Existing offset pairs stay independent until aligned.")]
        public bool matchPosition=true;
        [HideInInspector] public string openingId;
        public TraversalMode traversal;
        public PortalViewMode view;
        [Range(0,.1f)] public float transitionDepth=.025f;
    }

    [Serializable]
    public sealed class Part
    {
        public string type;
        public EquipmentPrefab inside=new(),outside=new();
        public void CopyEquipment(Part source)
        {
            inside=source.inside.Copy();
            outside=source.outside.Copy();
        }
        public Vector3Int anchor;
        public int turns;
        public List<Vector3Int> cells=new();
    }

    [Serializable]
    struct Link { public Vector3Int a,b; public bool open; }

    [Serializable]
    public sealed class Node : ISerializationCallbackReceiver
    {
        public string id=Guid.NewGuid().ToString("N");
        public Vector3 position;
        public Quaternion rotation=Quaternion.identity;
        public List<Access> access=new();
        [HideInInspector] [UnityEngine.Serialization.FormerlySerializedAs("pool"),SerializeField] Moonpool legacyPool;
        public List<Moonpool> pools=new();
        public Moonpool AtPool(Vector3Int cell)=>pools.Find(p=>p.enabled && p.Contains(cell));
        public Moonpool PoolFor(Access a)=>pools.Find(p=>p.enabled && (p.innerId==a.id || p.outerId==a.id));
        internal void ResetBottom(Moonpool area)=>faces.RemoveAll(f=>f.id==area.innerId && f.normal==Vector3Int.down);
        [SerializeField,HideInInspector] List<FaceOpening> faces=new();

        public FaceOpening Face(Vector3Int c,Vector3Int d,Side side)
        {
            foreach(var f in faces)
                if(f.Matches(c,d,side))
                {
                    var result=f;
                    if(f.normal!=d) {result.cell+=f.normal;result.normal=d;}
                    return result;
                }
            return new FaceOpening{cell=c,normal=d,side=side};
        }

        /// <summary>Find the destination within this node.</summary>
        public Access Peer(Access a)
        {
            if(a!=null && !string.IsNullOrEmpty(a.linkedId))
                foreach(var b in access) if(b.id==a.linkedId && b!=a) return b;
            return null;
        }

        /// <summary>Link opposite representations at the same local coordinates by default.</summary>
        public void Link(Access a,Access b,bool align=true)
        {
            if(a==b || !access.Contains(a) || !access.Contains(b) || Peer(a)!=null || Peer(b)!=null) return;
            if((!string.IsNullOrEmpty(a.openingId) || !string.IsNullOrEmpty(b.openingId)) &&
                (a.openingId!=b.openingId || a.dimensions!=b.dimensions)) return;
            a.linkedId=b.id;
            b.linkedId=a.id;
            a.matchPosition=b.matchPosition=align && a.side!=b.side;
            if(a.matchPosition) b.position=a.position;
        }

        /// <summary>Preserve old offset pairs until the author explicitly requests alignment.</summary>
        public bool PositionsLinked(Access a)
        {
            var b=Peer(a);
            return b!=null && b.linkedId==a.id && b.side!=a.side &&
                a.matchPosition && b.matchPosition && a.position==b.position;
        }

        /// <summary>Apply a local move once, propagating it only for aligned pairs.</summary>
        public void MoveAnchor(Access a,Vector3 position)
        {
            if(!string.IsNullOrEmpty(a.openingId)) return;
            if(PositionsLinked(a)) Peer(a).position=position;
            a.position=position;
        }

        /// <summary>Generate matching cuts and opposite normals on a procedural hull face.</summary>
        public Access CreatePassage(InternalExternalStructureBlueprint data,FaceOpening face)
        {
            var part=GetPart(face.cell);
            if(part==null || Attached(face.id) || GetPart(face.cell+face.normal)!=null ||
               AtPool(face.cell)?.Owns(face.cell,face.normal)==true) return null;
            var type=data.models.Part(part.type);
            if(type.prefab || type.interiorPrefab) return null;
            var point=face.Point(data.cellSize);
            foreach(var endpoint in access) if(endpoint.position==point) return null;
            var size=face.partial?face.size:face.Span(data.cellSize);
            Vector3 outward=face.normal;
            var up=face.Axis==1?Vector3.forward:Vector3.up;
            var inner=new Access{portal=true,side=Side.Interior,position=point,dimensions=size,
                rotation=Quaternion.LookRotation(-outward,up)};
            var outer=new Access{portal=true,side=Side.Exterior,position=point,dimensions=size,
                rotation=Quaternion.LookRotation(outward,up)};
            var selected=face.side;
            face.state=FaceState.Open;
            var opposite=face;
            opposite.side=face.side==Side.Interior?Side.Exterior:Side.Interior;
            var existing=Face(face.cell,face.normal,opposite.side);
            if(!string.IsNullOrEmpty(existing.id) && existing.id!=face.id) return null;
            if(OpeningProblem(data,ref face)!=null || OpeningProblem(data,ref opposite)!=null) return null;
            if(string.IsNullOrEmpty(face.id)) face.id=Guid.NewGuid().ToString("N");
            inner.openingId=outer.openingId=face.id;
            face.side=Side.Interior;
            StoreFace(face);
            face.side=Side.Exterior;
            StoreFace(face);
            access.Add(inner);
            access.Add(outer);
            Link(inner,outer);
            return selected==Side.Interior?inner:outer;
        }

        /// <summary>True when an endpoint belongs to the paired well geometry.</summary>
        public bool IsPoolAnchor(Access a) => a!=null && PoolFor(a)!=null;

        /// <summary>Delete one independent endpoint and clear inbound references without touching cuts.</summary>
        public bool RemoveAnchor(Access a)
        {
            if(a==null || IsPoolAnchor(a) || !access.Remove(a)) return false;
            foreach(var peer in access)
                if(peer.linkedId==a.id) peer.linkedId=null;
            return true;
        }

        /// <summary>Resolve a generated anchor to the source rectangle on its own side.</summary>
        public bool GetOpening(Access endpoint,out FaceOpening face)
        {
            if(!string.IsNullOrEmpty(endpoint.openingId))
                foreach(var f in faces)
                    if(f.id==endpoint.openingId && f.side==endpoint.side) {face=f;return true;}
            face=default;
            return false;
        }

        public bool HasCuts
        {
            get
            {
                foreach(var f in faces) if(f.partial || Attached(f.id)) return true;
                return false;
            }
        }

        public bool Attached(string openingId)
        {
            if(!string.IsNullOrEmpty(openingId))
                foreach(var a in access) if(a.openingId==openingId) return true;
            return false;
        }

        /// <summary>Validate the whole footprint before changing either representation.</summary>
        public string OpeningProblem(InternalExternalStructureBlueprint data,ref FaceOpening f)
        {
            if(string.IsNullOrEmpty(f.id)) f.id=Face(f.cell,f.normal,f.side).id;
            if(!f.Measure(data.cellSize)) return "Check size and margin. Use zero margin for a tile edge.";
            if((long)(f.last.x-f.first.x+1)*(f.last.y-f.first.y+1)>OccupiedCount())
                return "The opening extends beyond the structure.";
            bool shared=GetPart(f.cell+f.normal)!=null;
            for(int u=f.first.x;u<=f.last.x;u++)
            for(int v=f.first.y;v<=f.last.y;v++)
            {
                var c=f.Tile(u,v);
                var part=GetPart(c);
                if(part==null || (GetPart(c+f.normal)!=null)!=shared) return $"Missing coplanar support at {c}.";
                var type=data.models.Part(part.type);
                if(f.side==Side.Interior?type.interiorPrefab:type.prefab) return "Cannot cut a custom prefab.";
                var pool=AtPool(c);
                if(pool!=null && pool.Contains(c+f.normal)) return "Shared moonpool wall.";
                if(pool?.Owns(c,f.normal)==true) return "Edit the moonpool instead.";
                foreach(var old in faces)
                    if(old.Matches(c,f.normal,f.side) && (string.IsNullOrEmpty(f.id) || old.id!=f.id) &&
                        (!string.IsNullOrEmpty(f.id) || !old.Matches(f.cell,f.normal,f.side)))
                        return $"Another face override occupies {c}.";
            }
            return null;
        }

        int OccupiedCount()
        {
            if(occupied==null) GetPart(default);
            return occupied.Count;
        }

        void StoreFace(FaceOpening f)
        {
            faces.RemoveAll(x=>x.side==f.side && ((!string.IsNullOrEmpty(f.id) && x.id==f.id) ||
                (string.IsNullOrEmpty(x.id) && x.Matches(f.cell,f.normal,f.side))));
            if(f.state!=FaceState.Automatic) faces.Add(f);
        }

        /// <summary>Commit once. Paired cuts and attached endpoints share one persistent identifier.</summary>
        public bool SetFace(InternalExternalStructureBlueprint data,FaceOpening f)
        {
            if(OpeningProblem(data,ref f)!=null) return false;
            bool linked=Attached(f.id);
            var other=f;
            other.side=f.side==Side.Interior?Side.Exterior:Side.Interior;
            bool paired=!string.IsNullOrEmpty(f.id) && faces.Exists(x=>x.side==other.side && x.id==other.id);
            if(paired && OpeningProblem(data,ref other)!=null) return false;
            if(f.partial && string.IsNullOrEmpty(f.id)) f.id=Guid.NewGuid().ToString("N");
            StoreFace(f);
            if(paired) StoreFace(other);
            if(linked)
            {
                foreach(var a in access)
                {
                    if(a.openingId!=f.id) continue;
                    if(f.state!=FaceState.Open) {a.openingId=null;a.open=false;a.portal=false;continue;}
                    a.position=f.Point(data.cellSize);
                    a.dimensions=f.partial?f.size:f.Span(data.cellSize);
                }
            }
            return true;
        }

        public bool OpenFace(ModelSet models,FaceOpening f)
        {
            if(f.state!=FaceState.Automatic) return f.state==FaceState.Open;
            return f.side==Side.Exterior?GetPart(f.cell+f.normal)!=null:IsOpen(models,f.cell,f.cell+f.normal);
        }
        [SerializeField,HideInInspector] List<Part> parts=new();
        [SerializeField,HideInInspector] List<Placement> props=new();
        [SerializeField,HideInInspector] List<Link> links=new();
        public IReadOnlyList<Part> Parts=>parts;
        public IReadOnlyList<Placement> Props=>props;
        [NonSerialized] Dictionary<Vector3Int,Part> occupied;
        [NonSerialized] Dictionary<(Vector3Int,Vector3Int),bool> openings;
        static readonly Vector3Int[] directions={Vector3Int.forward,Vector3Int.right,Vector3Int.back,Vector3Int.left};
        static (Vector3Int,Vector3Int) Key(Vector3Int a,Vector3Int b) =>
            a.x>b.x || a.y>b.y || a.z>b.z ? (b,a):(a,b);

        public void OnBeforeSerialize() { }
        public void OnAfterDeserialize() { occupied=null; openings=null;
            pools??=new();
            if(legacyPool is {enabled:true} && !pools.Exists(p=>p.innerId==legacyPool.innerId)) pools.Add(legacyPool);
            if(legacyPool is {enabled:true})
            {
                // Original single-tile assets stored anonymous floor cuts.
                for(int i=0;i<faces.Count;i++)
                {
                    var f=faces[i];
                    if(!string.IsNullOrEmpty(f.id) || !f.partial || f.cell!=legacyPool.cell ||
                       f.normal!=Vector3Int.down || f.size!=legacyPool.opening) continue;
                    f.id=legacyPool.innerId;
                    faces[i]=f;
                }
            }
            legacyPool=null;
        }

        public Part GetPart(Vector3Int cell)
        {
            if(occupied==null)
            {
                occupied=new();
                foreach(var p in parts) foreach(var c in p.cells) occupied.Add(c,p);
            }
            return occupied.GetValueOrDefault(cell);
        }

        /// <summary>Shared dry run for editor and sandbox. Reject edits that would orphan a cut or link.</summary>
        public string PlanPart(ModelSet models,string type,Vector3Int cell,int turns,Part moving,List<Vector3Int> footprint)
        {
            footprint.Clear();
            var def=models.Part(type);
            if(def==null || !def.footprint.Contains(Vector3Int.zero)) return "Invalid catalog footprint.";
            if(moving!=null && (!parts.Contains(moving) || moving.type!=type)) return "Unknown part.";
            foreach(var offset in def.footprint)
            {
                var v=offset;
                for(int i=0;i<(turns&3);i++) v=new(v.z,v.y,-v.x);
                v+=cell;
                var occupant=GetPart(v);
                if(occupant!=null && occupant!=moving || footprint.Contains(v)) return "Occupied cell "+v;
                if(AtPool(v+Vector3Int.up)!=null) return "Reserved moonpool shaft.";
                foreach(var f in faces)
                    if(Attached(f.id) && f.Matches(v,-f.normal,f.side) && GetPart(v)==null)
                        return "Would block a passage.";
                footprint.Add(v);
            }
            if(moving!=null && (moving.anchor!=cell || moving.turns!=(turns&3)))
            {
                foreach(var c in moving.cells)
                {
                    if(AtPool(c)!=null) return "Move the moonpool first.";
                    foreach(var f in faces)
                        if(f.Matches(c,f.normal,f.side) || f.Matches(c,-f.normal,f.side)) return "Remove affected opening first.";
                    if(links.Exists(l=>l.a==c || l.b==c)) return "Remove custom connections first.";
                }
            }
            return null;
        }

        public bool MovePart(ModelSet models,Part part,Vector3Int cell,int turns)
        {
            var result=new List<Vector3Int>();
            if(part==null || PlanPart(models,part.type,cell,turns,part,result)!=null) return false;
            foreach(var c in part.cells) occupied.Remove(c);
            part.anchor=cell;
            part.turns=turns&3;
            part.cells=result;
            foreach(var c in result) occupied.Add(c,part);
            return true;
        }

        public Part AddPart(ModelSet models,string type,Vector3Int cell,int turns=0)
        {
            var p=new Part {type=type,anchor=cell,turns=turns&3};
            if(PlanPart(models,type,cell,turns,null,p.cells)!=null) return null;
            parts.Add(p);
            foreach(var c in p.cells) occupied.Add(c,p);
            return p;
        }

        /// <summary>Removes the whole footprint and incident links. Props always survive.</summary>
        public bool RemovePart(Vector3Int cell)
        {
            var p=GetPart(cell);
            if(p==null) return false;
            foreach(var pool in pools.FindAll(x=>p.cells.Exists(x.Contains))) pool.Remove(this);
            foreach(var c in p.cells) occupied.Remove(c);
            faces.RemoveAll(f=>
            {
                foreach(var c in p.cells)
                    if(f.Matches(c,f.normal,f.side) || f.Matches(c,-f.normal,f.side))
                    {
                        if(Attached(f.id)) foreach(var a in access)
                            if(a.openingId==f.id) {a.open=false;a.portal=false;a.openingId=null;}
                        return true;
                    }
                return false;
            });
            links.RemoveAll(l=>p.cells.Contains(l.a)||p.cells.Contains(l.b));
            openings=null;
            return parts.Remove(p);
        }

        static bool Port(ModelSet set,Part p,int dir) =>
            ((int)set.Part(p.type).ports & (1<<((dir-p.turns)&3)))!=0;

        /// <summary>Structural adjacency N/E/S/W independent of interior doors.</summary>
        public Ports GetConnections(ModelSet set,Vector3Int cell)
        {
            var p=GetPart(cell);
            Ports result=0;
            if(p==null) return result;
            for(int i=0;i<4;i++)
            {
                var q=GetPart(cell+directions[i]);
                if(q!=null && (p==q || Port(set,p,i)&&Port(set,q,i+2))) result|=(Ports)(1<<i);
            }
            return result;
        }

        bool Compatible(ModelSet set,Vector3Int a,Vector3Int b)
        {
            var p=GetPart(a);
            var q=GetPart(b);
            if(p==null || q==null || (a-b).sqrMagnitude!=1) return false;
            if(a.y!=b.y) return set.Part(p.type).allowVertical && set.Part(q.type).allowVertical;
            int i=Array.IndexOf(directions,b-a);
            return p==q || Port(set,p,i)&&Port(set,q,i+2);
        }

        /// <summary>Checks the passage override, then horizontal defaults. Vertical defaults to closed.</summary>
        public bool IsOpen(ModelSet set,Vector3Int a,Vector3Int b)
        {
            var face=Face(a,b-a,Side.Interior);
            if(face.state!=FaceState.Automatic) return face.state==FaceState.Open;
            if(!Compatible(set,a,b)) return false;
            if(openings==null)
            {
                openings=new();
                foreach(var l in links) openings[Key(l.a,l.b)]=l.open;
            }
            if(openings.TryGetValue(Key(a,b),out bool open)) return open;
            return a.y==b.y && (GetPart(a)==GetPart(b) ||
                set.Part(GetPart(a).type).openByDefault && set.Part(GetPart(b).type).openByDefault);
        }

        public bool HasConnectionOverride(Vector3Int a,Vector3Int b)=>links.Exists(l=>Key(l.a,l.b)==Key(a,b));

        public void ResetConnection(Vector3Int a,Vector3Int b)
        {
            links.RemoveAll(l=>Key(l.a,l.b)==Key(a,b));
            openings=null;
        }

        /// <summary>Records a bidirectional passage between compatible neighbors.</summary>
        public bool SetInternalConnection(ModelSet set,Vector3Int a,Vector3Int b,bool open)
        {
            if(!Compatible(set,a,b) || (AtPool(a)?.Contains(b)==true)) return false;
            ResetConnection(a,b);
            if(a.y==b.y || open) links.Add(new Link{a=a,b=b,open=open});
            openings=null;
            return true;
        }
        public bool AddVerticalConnection(ModelSet set,Vector3Int lower) =>
            SetInternalConnection(set,lower,lower+Vector3Int.up,true);
        public bool RemoveVerticalConnection(ModelSet set,Vector3Int lower) =>
            SetInternalConnection(set,lower,lower+Vector3Int.up,false);

        /// <summary>Places an independent object in node-local metres, without claiming grid cells.</summary>
        public Placement AddProp(ModelSet set,string type,Side side,Vector3 local)
        {
            var definition=set.Prop(type);
            if(definition==null) return null;
            var p=new Placement{type=type,side=PropConfiguration.SideFor(definition,side),position=local};
            if(definition.functions.Count>0) p.devices=PropConfiguration.Copy(definition.functions,true);
            else if(type.StartsWith("device/",StringComparison.Ordinal) && Enum.TryParse<DeviceKind>(type.Substring(7),out var kind))
            {
                p.side=DeviceSettings.MountSide(kind,side);
                p.devices.Add(DeviceSettings.Create(kind));
            }
            props.Add(p);
            return p;
        }
        public Placement GetProp(string key)
        {
            foreach(var p in props) if(p.id==key) return p;
            return null;
        }
        public bool RemoveProp(string key)
        {
            foreach(var child in props) if(child.mount.parent==key) child.mount.parent=null;
            return props.Remove(GetProp(key));
        }

        public bool CanMount(Placement child,Placement parent)
        {
            if(parent==null || child.side!=parent.side) return false;
            for(int i=0;parent!=null;i++,parent=GetProp(parent.mount.parent))
                if(i>=props.Count || parent==child) return false;
            return true;
        }
        public bool SetPropTransform(string key,Vector3 pos,Quaternion rot,Vector3 scale)
        {
            var p=GetProp(key);
            if(p==null) return false;
            foreach(var child in props)
            {
                if(child.mount.parent!=p.id || !CanMount(child,p)) continue;
                var delta=rot*Quaternion.Inverse(p.rotation);
                SetPropTransform(child.id,pos+delta*(child.position-p.position),delta*child.rotation,child.scale);
            }
            p.position=pos;
            p.rotation=rot;
            p.scale=scale;
            return true;
        }
    }
}
