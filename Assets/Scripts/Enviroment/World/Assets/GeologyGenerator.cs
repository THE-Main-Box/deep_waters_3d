using System.Collections.Generic;
using UnityEngine;

public enum GeologyShape { Rock, Formation, Column }

[CreateAssetMenu(menuName="Deep Waters/World/Geology generator")]
public sealed class GeologyGenerator : PropMeshGenerator
{
    public GeologyShape shape;
    [Range(4,24)] public int sides=8;
    [Range(2,12)] public int segments=4;
    public Vector3 dimensions=new(2,1.3f,1.8f);
    [Range(0,.45f)] public float deformation=.24f;
    [Range(0,1)] public float angularity=.8f;
    [Range(2,12)] public int rocks=5;

    public override void Build(Mesh destination,uint seed)
    {
        if(!float.IsFinite(dimensions.sqrMagnitude) || Mathf.Min(dimensions.x,dimensions.y,dimensions.z)<=0)
            throw new System.ArgumentException("Use positive dimensions in metres.");
        var vertices=new List<Vector3>();
        var uv=new List<Vector2>();
        var normals=new List<Vector3>();
        var indices=new List<int>();
        int n=Mathf.Clamp(sides,4,24),rows=Mathf.Clamp(segments,2,12);
        bool column=shape==GeologyShape.Column;
        int count=shape==GeologyShape.Formation?Mathf.Clamp(rocks,2,12):1;
        float RandomAt(int part,int key)=>(SeedProvider.Coordinate(seed,part,key)>>8)/16777216f;
        for(int part=0;part<count;part++)
        {
            float angle=part*2.399963f+RandomAt(part,-3)*.5f;
            float size=part==0?1:.38f+.45f*RandomAt(part,-1);
            float distance=part==0?0:.35f+.4f*RandomAt(part,-2);
            var offset=Vector3.Scale(dimensions,new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*distance);
            var rings=new Vector3[rows+1,n];
            for(int row=0;row<=rows;row++)
            for(int side=0;side<n;side++)
            {
                float h=(float)row/rows;
                float radius=column?1-.16f*h:.32f+.68f*Mathf.Sin(Mathf.PI*(.12f+.88f*h));
                float rough=RandomAt(part,side+row*n)*2-1;
                radius*=.5f*(1+Mathf.Clamp(deformation,0,.45f)*rough);
                float a=angle+side*2*Mathf.PI/n;
                var p=new Vector3(Mathf.Cos(a)*radius,h,Mathf.Sin(a)*radius);
                rings[row,side]=offset+Vector3.Scale(dimensions,p)*size;
            }
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector2 u,Vector2 v,Vector2 w,bool cap=false)
            {
                var normal=Vector3.Cross(b-a,c-a).normalized;
                void Vertex(Vector3 point,Vector2 tex)
                {
                    var radial=point-offset;
                    radial.y=column?0:radial.y-size*dimensions.y*.45f;
                    indices.Add(vertices.Count);
                    vertices.Add(point);
                    normals.Add(cap?normal:Vector3.Lerp(radial.normalized,normal,angularity).normalized);
                    uv.Add(tex);
                }
                Vertex(a,u);Vertex(b,v);Vertex(c,w);
            }
            for(int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                float u=(float)i/n,v=(float)(i+1)/n;
                for(int r=0;r<rows;r++)
                {
                    float y=(float)r/rows,t=(float)(r+1)/rows;
                    Face(rings[r,i],rings[r+1,i],rings[r,j],new(u,y),new(u,t),new(v,y));
                    Face(rings[r,j],rings[r+1,i],rings[r+1,j],new(v,y),new(u,t),new(v,t));
                }
                Vector2 Cap(int k)=>new(.5f+.5f*Mathf.Cos(k*2*Mathf.PI/n),.5f+.5f*Mathf.Sin(k*2*Mathf.PI/n));
                Face(offset,rings[0,i],rings[0,j],new(.5f,.5f),Cap(i),Cap(j),true);
                Face(offset+Vector3.up*(size*dimensions.y),rings[rows,j],rings[rows,i],new(.5f,.5f),Cap(j),Cap(i),true);
            }
        }
        destination.SetVertices(vertices);
        destination.SetUVs(0,uv);
        destination.SetTriangles(indices,0);
        destination.SetNormals(normals);
        destination.RecalculateTangents();
    }
}
