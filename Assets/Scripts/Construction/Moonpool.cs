using System;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

/// <summary>One rectangular well per node. Levels in metres above the lower face.</summary>
[Serializable]
public sealed class Moonpool
{
    public bool enabled;
    [Tooltip("Lowest X/Z tile of the rectangle.")]
    public Vector3Int cell;
    [Tooltip("Occupied tiles along X and Z. One continuous opening spans the footprint.")]
    public Vector2Int tiles=Vector2Int.one;
    public Liquid water;
    public Vector2 opening=new(2.2f,2.2f);
    [Min(0),Tooltip("Raised platform height in metres. Zero uses the existing floor.")]
    public float deck;
    [Min(0),Tooltip("Water height above the floor in metres. Zero is flush.")]
    public float waterHeight;
    [Min(.02f)] public float rim=.12f;
    [Tooltip("Connected water excluded from sealed displacement (m³).")]
    [Min(0)] public float floodedVolume=5;
    public string innerId,outerId;
    /// <summary>Old blueprints without a footprint still occupy one tile.</summary>
    public Vector2Int Tiles=>Vector2Int.Max(tiles,Vector2Int.one);
    public Vector2 Span(Vector3 size)=>new(size.x*Tiles.x,size.z*Tiles.y);
    public Vector3 Bottom(Vector3 size)=>Vector3.Scale((Vector3)cell+
        new Vector3((Tiles.x-1)*.5f,-.5f,(Tiles.y-1)*.5f),size);

    public bool Contains(Vector3Int c)=>c.y==cell.y && c.x>=cell.x && c.z>=cell.z &&
        c.x-cell.x<Tiles.x && c.z-cell.z<Tiles.y;

    /// <summary>Resize a draft, preserving the outer walkway width on each axis.</summary>
    public void Resize(Vector2Int count,Vector3 size)
    {
        var before=Span(size);
        tiles=Vector2Int.Max(Vector2Int.one,count);
        opening=Vector2.Max(Vector2.one*.85f,opening+Span(size)-before);
    }

    public string Problem(B data,B.Node node)
    {
        var size=data.cellSize;
        var span=Span(size);
        if(!water) return "Select the liquid asset.";
        if(!(opening.x>=.85f && opening.y>=.85f && rim>=.02f &&
            opening.x+2*rim<=span.x && opening.y+2*rim<=span.y)) return "Opening or rim outside the available floor.";
        if((span.x-opening.x)*.5f>=size.x || (span.y-opening.y)*.5f>=size.z)
            return "Widen the opening or use fewer tiles.";
        if(!(deck>=0 && deck<size.y-1.85f && waterHeight>=0 && waterHeight<size.y &&
            float.IsFinite(floodedVolume) && floodedVolume>=0)) return "Invalid level, headroom or displacement.";
        for(int z=0;z<Tiles.y;z++)
        for(int x=0;x<Tiles.x;x++)
        {
            var c=cell+new Vector3Int(x,0,z);
            var part=node.GetPart(c);
            if(part==null || node.GetPart(c+Vector3Int.down)!=null) return $"Choose an occupied bottom tile at {c}.";
            var type=data.models.Part(part.type);
            if(type.prefab || type.interiorPrefab) return $"Use procedural panels at {c}.";
            if((x>0 && !Clear(node,data,c,Vector3Int.left)) || (z>0 && !Clear(node,data,c,Vector3Int.back)))
                return $"Open the shared wall at {c} before expanding.";
        }
        return null;
    }

    static bool Clear(B.Node node,B data,Vector3Int c,Vector3Int d)
    {
        var f=node.Face(c,d,Side.Interior);
        return !f.partial && node.OpenFace(data.models,f) &&
            node.OpenFace(data.models,node.Face(c,d,Side.Exterior)) && !node.Face(c,d,Side.Exterior).partial;
    }

    // Keep the rim at the perimeter only. Adjacent tiles meet with no divider.
    void CutFloor(B data,B.Node node,Side side)
    {
        var size=data.cellSize;
        var border=(Span(size)-opening)*.5f;
        for(int z=0;z<Tiles.y;z++)
        for(int x=0;x<Tiles.x;x++)
        {
            var low=new Vector2(x==0?border.x:0,z==0?border.y:0);
            var high=new Vector2(x==Tiles.x-1?border.x:0,z==Tiles.y-1?border.y:0);
            var dimensions=new Vector2(size.x,size.z)-low-high;
            node.SetFace(data,new FaceOpening{cell=cell+new Vector3Int(x,0,z),normal=Vector3Int.down,
                side=side,state=FaceState.Open,partial=low!=Vector2.zero || high!=Vector2.zero,
                size=dimensions,offset=(low-high)*.5f,margin=Tiles==Vector2Int.one?rim:0});
        }
    }

    /// <summary>Apply the well atomically after validation. Both anchors share one footprint.</summary>
    public bool Apply(B data,B.Node node)
    {
        if(Problem(data,node)!=null) return false;
        var previous=node.pool;
        // Resizing the well must preserve traversal, rendering and open/closed state.
        var inner=node.access.Find(a=>a.id==innerId);
        var outer=node.access.Find(a=>a.id==outerId);
        if(previous!=null && previous.enabled) previous.Remove(node);
        enabled=true;
        for(int i=0;i<2;i++)
        {
            var side=(Side)i;
            CutFloor(data,node,side);
            var a=(i==0?inner:outer) ?? new B.Access{side=side,portal=true};
            a.position=Bottom(data.cellSize);
            a.dimensions=opening;
            a.rotation=Quaternion.LookRotation(i==0?Vector3.up:Vector3.down,Vector3.forward);
            if(i==0) innerId=a.id=string.IsNullOrEmpty(innerId)?a.id:innerId;
            else outerId=a.id=string.IsNullOrEmpty(outerId)?a.id:outerId;
            node.access.Add(a);
        }
        node.access[^2].linkedId=outerId;node.access[^1].linkedId=innerId;
        node.pool=this;
        return true;
    }

    public void Remove(B.Node n)
    {
        n.access.RemoveAll(a=>a.id==innerId || a.id==outerId);
        n.ResetBottom(this);
        enabled=false;
    }

    public bool Owns(Vector3Int c,Vector3Int d)=>enabled && Contains(c) && d==Vector3Int.down;
}
