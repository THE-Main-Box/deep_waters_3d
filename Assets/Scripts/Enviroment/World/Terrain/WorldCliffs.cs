using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class WorldLoader
{
    readonly List<Mesh> walls=new();
    Material fallback;
    public int CliffCount=>walls.Count;

    // Sample the actual quantized TerrainData edges. Split intervals at sign changes
    // so the two triangles never cross when the higher side swaps.
    void Join(Terrain first,Terrain second,bool east,Material material,Vector2Int cell)
    {
        var a=first.terrainData;
        var b=second.terrainData;
        int n=a.heightmapResolution-1;
        var left=a.GetHeights(east?n:0,east?0:n,east?1:n+1,east?n+1:1);
        var right=b.GetHeights(0,0,east?1:n+1,east?n+1:1);
        var vertices=new List<Vector3>();
        var indices=new List<int>();
        Vector3 Point(int k,float[,] edge)=>new(east?a.size.x:a.size.x*k/n,
            (east?edge[k,0]:edge[0,k])*a.size.y,east?a.size.z*k/n:a.size.z);
        void Triangle(Vector3 p,Vector3 q,Vector3 r)
        {
            if(Vector3.Cross(q-p,r-p).sqrMagnitude==0) return;
            int i=vertices.Count;
            vertices.Add(p);vertices.Add(q);vertices.Add(r);
            vertices.Add(r);vertices.Add(q);vertices.Add(p);
            for(int j=0;j<6;j++) indices.Add(i+j);
        }
        for(int i=0;i<n;i++)
        {
            var p=Point(i,left);var q=Point(i,right);
            var r=Point(i+1,left);var s=Point(i+1,right);
            float start=p.y-q.y,end=r.y-s.y;
            if(start*end<0)
            {
                var cross=Vector3.Lerp(p,r,start/(start-end));
                Triangle(p,q,cross);Triangle(r,s,cross);
            }
            else {Triangle(p,q,r);Triangle(r,q,s);}
        }
        if(vertices.Count==0) return;
        var mesh=new Mesh{name="Seabed cliff",hideFlags=HideFlags.DontSave};
        walls.Add(mesh);
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices,0);
        var uv=new Vector2[vertices.Count];
        for(int i=0;i<vertices.Count;i++)
        {
            var point=vertices[i];
            uv[i]=new Vector2(east?point.z:point.x,point.y);
        }
        mesh.uv=uv;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        var wall=new GameObject("Cliff");
        if(!Application.isPlaying) wall.hideFlags=HideFlags.HideAndDontSave;
        wall.transform.SetParent(first.transform,false);
        wall.AddComponent<MeshFilter>().sharedMesh=mesh;
        if(!material)
        {
            if(!fallback) fallback=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard"))
                {color=new Color(.19f,.24f,.26f),hideFlags=HideFlags.DontSave};
            material=fallback;
        }
        var renderer=wall.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        cliffs.Add((renderer,cell,cell+(east?Vector2Int.right:Vector2Int.up),material));
        var collider=wall.AddComponent<MeshCollider>();
        collider.cookingOptions=MeshColliderCookingOptions.CookForFasterSimulation;
        collider.sharedMesh=mesh;
    }
}
