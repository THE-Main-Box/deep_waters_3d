using System;
using UnityEngine;

public enum FaceState { Automatic, Open, Closed }

/// <summary>One shared boundary in node coordinates. Width along X (Z for a side wall), height along Y (Z for floors).</summary>
[Serializable]
public struct FaceOpening
{
    [HideInInspector] public string id;
    // Inclusive tile offsets from the reference face. Legacy single tiles default to zero.
    [HideInInspector] public Vector2Int first,last;
    public Vector3Int cell,normal;
    public Side side;
    public FaceState state;
    public bool partial;
    public Vector2 offset,size;
    public float margin;
    public int Axis=>normal.x!=0?0:normal.y!=0?1:2;
    public int U=>Axis==0?2:0;
    public int V=>Axis==1?2:1;
    public Vector2 Span(Vector3 grid)=>new(grid[U],grid[V]);
    public Vector3 Point(Vector3 grid)
    {
        var c=Vector3.Scale((Vector3)cell+(Vector3)normal*.5f,grid);
        if(partial) {c[U]+=offset.x;c[V]+=offset.y;}
        return c;
    }
    public bool Valid(Vector3 grid)
    {
        if(side==Side.Both || normal.sqrMagnitude!=1) return false;
        if(!partial) return true;
        var span=Span(grid);
        return state==FaceState.Open && margin>=0 && size.x>0 && size.y>0 &&
            Mathf.Abs(offset.x)*2+size.x+2*margin<=span.x &&
            Mathf.Abs(offset.y)*2+size.y+2*margin<=span.y;
    }
    /// <summary>Calculate the occupied rectangle without visiting empty world space.</summary>
    public bool Measure(Vector3 grid)
    {
        first=last=default;
        if(!partial) return Valid(grid);
        if(side==Side.Both || normal.sqrMagnitude!=1 || state!=FaceState.Open ||
           !(size.x>.0001f && size.y>.0001f && margin>=0)) return false;
        var pitch=Span(grid);
        for(int i=0;i<2;i++)
        {
            float low=offset[i]-size[i]*.5f, high=offset[i]+size[i]*.5f;
            if(!float.IsFinite(low+high+margin) || pitch[i]<=0 ||
               Mathf.Max(Mathf.Abs(low),Mathf.Abs(high))>pitch[i]*1000000) return false;
            first[i]=Mathf.FloorToInt((low+.00001f)/pitch[i]+.5f);
            last[i]=Mathf.CeilToInt((high-.00001f)/pitch[i]-.5f);
            if(first[i]>last[i] || low-margin<(first[i]-.5f)*pitch[i]-.00002f ||
               high+margin>(last[i]+.5f)*pitch[i]+.00002f) return false;
        }
        return true;
    }

    public Vector3Int Tile(int u,int v)
    {
        var c=cell;
        c[U]+=u; c[V]+=v;
        return c;
    }

    public bool Matches(Vector3Int c,Vector3Int n,Side s)
    {
        if(side!=s || (normal!=n && normal!=-n)) return false;
        if(normal==-n) c+=n;
        var delta=c-cell;
        return delta[Axis]==0 && delta[U]>=first.x && delta[U]<=last.x &&
            delta[V]>=first.y && delta[V]<=last.y;
    }

    /// <summary>Remaining solid rectangles, shared by mesh, collision and editor previews.</summary>
    public bool Panel(Vector3 grid,Vector3Int tile,int index,out Vector2 min,out Vector2 max)
    {
        var pitch=Span(grid);
        var half=pitch*.5f;
        min=-half; max=half;
        if(!partial) return index==0;
        var delta=tile-cell;
        var center=offset-new Vector2(delta[U]*pitch.x,delta[V]*pitch.y);
        var lo=Vector2.Max(-half,center-size*.5f);
        var hi=Vector2.Min(half,center+size*.5f);
        switch(index)
        {
            case 0: max.x=lo.x;break;
            case 1: min.x=hi.x;break;
            case 2: min.x=lo.x;max=new(hi.x,lo.y);break;
            case 3: min=new(lo.x,hi.y);max.x=hi.x;break;
        }
        return max.x-min.x>.00001f && max.y-min.y>.00001f;
    }
}
