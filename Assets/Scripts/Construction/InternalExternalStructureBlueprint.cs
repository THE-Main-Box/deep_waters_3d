using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName="Construction/Internal External Structure Blueprint")]
public sealed class InternalExternalStructureBlueprint : ScriptableObject
{
    public string id = Guid.NewGuid().ToString("N"), structureName;
    public ModelSet models;
    [Tooltip("Cell spacing in metres. Cell coordinates specify centers.")]
    public Vector3 cellSize = new(4,3,4);
    [Tooltip("Thickness in metres of the interior box colliders."),Min(.01f)]
    public float wallThickness = .1f;
    [SerializeField, Tooltip("Use Tools/Construction for occupancy and connections.")] List<Node> nodes = new();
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
        public Side side;
        public Vector3 position;
        public Quaternion rotation=Quaternion.identity;
        public Vector3 scale=Vector3.one;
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
        public TraversalMode traversal;
        public PortalViewMode view;
    }

    [Serializable]
    public sealed class Part
    {
        public string type;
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
        [HideInInspector] public Moonpool pool=new();
        internal void ResetBottom(Moonpool area)=>faces.RemoveAll(f=>area.Contains(f.cell) && f.normal==Vector3Int.down);
        [SerializeField,HideInInspector] List<FaceOpening> faces=new();

        public FaceOpening Face(Vector3Int c,Vector3Int d,Side side)
        {
            foreach(var f in faces)
                if(f.Matches(c,d,side))
                {
                    var result=f;
                    result.cell=c; result.normal=d;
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
            if(PositionsLinked(a)) Peer(a).position=position;
            a.position=position;
        }

        /// <summary>Generate matching cuts and opposite normals on a procedural hull face.</summary>
        public Access CreatePassage(InternalExternalStructureBlueprint data,FaceOpening face)
        {
            var part=GetPart(face.cell);
            if(part==null || GetPart(face.cell+face.normal)!=null || !face.Valid(data.cellSize) ||
               pool?.Owns(face.cell,face.normal)==true) return null;
            var type=data.models.Part(part.type);
            if(type.prefab || type.interiorPrefab) return null;
            var point=face.Point(data.cellSize);
            foreach(var existing in access) if(existing.position==point) return null;
            var size=face.partial?face.size:face.Span(data.cellSize);
            Vector3 outward=face.normal;
            var up=face.Axis==1?Vector3.forward:Vector3.up;
            var inner=new Access{portal=true,side=Side.Interior,position=point,dimensions=size,
                rotation=Quaternion.LookRotation(-outward,up)};
            var outer=new Access{portal=true,side=Side.Exterior,position=point,dimensions=size,
                rotation=Quaternion.LookRotation(outward,up)};
            var selected=face.side;
            face.state=FaceState.Open;
            face.side=Side.Interior;
            SetFace(data,face);
            face.side=Side.Exterior;
            SetFace(data,face);
            access.Add(inner);
            access.Add(outer);
            Link(inner,outer);
            return selected==Side.Interior?inner:outer;
        }

        /// <summary>True when an endpoint belongs to the paired well geometry.</summary>
        public bool IsPoolAnchor(Access a) => a!=null && pool is {enabled:true} &&
            (a.id==pool.innerId || a.id==pool.outerId);

        /// <summary>Delete one independent endpoint and clear inbound references without touching cuts.</summary>
        public bool RemoveAnchor(Access a)
        {
            if(a==null || IsPoolAnchor(a) || !access.Remove(a)) return false;
            foreach(var peer in access)
                if(peer.linkedId==a.id) peer.linkedId=null;
            return true;
        }

        /// <summary>Set the unique boundary seen from either neighbor. Automatic clears the override.</summary>
        public bool SetFace(InternalExternalStructureBlueprint data,FaceOpening f)
        {
            var part=GetPart(f.cell);
            if(part==null || !f.Valid(data.cellSize)) return false;
            var def=data.models.Part(part.type);
            if(f.side==Side.Interior?def.interiorPrefab:def.prefab) return false;
            faces.RemoveAll(x=>x.Matches(f.cell,f.normal,f.side));
            if(f.state!=FaceState.Automatic) faces.Add(f);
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
        public void OnAfterDeserialize() { occupied=null; openings=null; }

        public Part GetPart(Vector3Int cell)
        {
            if(occupied==null)
            {
                occupied=new();
                foreach(var p in parts) foreach(var c in p.cells) occupied.Add(c,p);
            }
            return occupied.GetValueOrDefault(cell);
        }

        /// <summary>Rotates the footprint clockwise about Y. Placement is atomic.</summary>
        public Part AddPart(ModelSet models,string type,Vector3Int cell,int turns=0)
        {
            var def=models.Part(type);
            if(def==null || !def.footprint.Contains(Vector3Int.zero)) return null;
            var p=new Part {type=type,anchor=cell,turns=turns&3};
            foreach(var offset in def.footprint)
            {
                var v=offset;
                for(int i=0;i<p.turns;i++) v=new(v.z,v.y,-v.x);
                v+=cell;
                if(GetPart(v)!=null || p.cells.Contains(v) || (pool is {enabled:true} && pool.Contains(v+Vector3Int.up))) return null;
                p.cells.Add(v);
            }
            parts.Add(p);
            foreach(var c in p.cells) occupied.Add(c,p);
            return p;
        }

        /// <summary>Removes the whole footprint and incident links. Props always survive.</summary>
        public bool RemovePart(Vector3Int cell)
        {
            var p=GetPart(cell);
            if(p==null) return false;
            if(pool!=null && pool.enabled && p.cells.Exists(pool.Contains)) pool.Remove(this);
            foreach(var c in p.cells) occupied.Remove(c);
            faces.RemoveAll(f=>p.cells.Contains(f.cell)||p.cells.Contains(f.cell+f.normal));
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

        /// <summary>Records a bidirectional passage between compatible neighbors.</summary>
        public bool SetInternalConnection(ModelSet set,Vector3Int a,Vector3Int b,bool open)
        {
            if(!Compatible(set,a,b)) return false;
            links.RemoveAll(l=>Key(l.a,l.b)==Key(a,b));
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
            if(set.Prop(type)==null) return null;
            var p=new Placement{type=type,side=side,position=local};
            props.Add(p);
            return p;
        }
        public Placement GetProp(string key)
        {
            foreach(var p in props) if(p.id==key) return p;
            return null;
        }
        public bool RemoveProp(string key)=>props.Remove(GetProp(key));
        public bool SetPropTransform(string key,Vector3 pos,Quaternion rot,Vector3 scale)
        {
            var p=GetProp(key);
            if(p==null) return false;
            p.position=pos;
            p.rotation=rot;
            p.scale=scale;
            return true;
        }
    }
}
