using System;
using UnityEngine;

public enum FaceState { Automatic, Open, Closed }

/// <summary>One shared boundary in node coordinates. Width along X (Z for a side wall), height along Y (Z for floors).</summary>
[Serializable]
public struct FaceOpening
{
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
    public bool Matches(Vector3Int c,Vector3Int n,Side s)=>side==s &&
        ((cell==c && normal==n)||(cell==c+n && normal==-n));
}
