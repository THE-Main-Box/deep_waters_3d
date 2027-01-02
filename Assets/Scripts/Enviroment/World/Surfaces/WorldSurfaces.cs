using System;
using System.Collections.Generic;
using UnityEngine;

public readonly struct SurfaceWeight
{
    public readonly SurfaceDefinition surface;
    public readonly float weight;
    public SurfaceWeight(SurfaceDefinition surface,float weight){this.surface=surface;this.weight=weight;}
}

public sealed partial class WorldLoader
{
    readonly Dictionary<(SurfaceDefinition,Vector2),TerrainLayer> layers=new();
    SurfaceDefinition[] definitions=Array.Empty<SurfaceDefinition>();
    WorldGenerator loaded;
    readonly List<(MeshRenderer renderer,Vector2Int a,Vector2Int b,Material original)> cliffs=new();

    void ReleaseLayers()
    {
        foreach(var layer in layers.Values) if(layer) Release(layer);
        layers.Clear();
        definitions=Array.Empty<SurfaceDefinition>();
    }

    TerrainLayer Layer(SurfaceDefinition surface,int x,int z)
    {
        var size=surface.metres;
        var phase=new Vector2((float)((double)x*loaded.TileSize.x%size.x),(float)((double)z*loaded.TileSize.z%size.y));
        var key=(surface,phase);
        if(layers.TryGetValue(key,out var layer)) return layer;
        layer=UnityEngine.Object.Instantiate(surface.layer);
        layer.hideFlags=HideFlags.DontSave;
        layer.tileSize=size;
        layer.tileOffset+=phase;
        layers.Add(key,layer);
        return layer;
    }

    /// <summary>Repaint existing tile data. No terrain geometry, collider or water replacement.</summary>
    public void RegenerateSurfaces()
    {
        if(loaded==null) throw new InvalidOperationException("Generate a world first.");
        var painter=new SurfacePainter(loaded,grid);
        if(definitions.Length==0 && painter.definitions.Length==0) return;
        foreach(var tile in grid)
            if(tile.terrainData.terrainLayers.Length>0) tile.terrainData.terrainLayers=Array.Empty<TerrainLayer>();
        ReleaseLayers();
        definitions=painter.definitions;
        for(int z=0;z<grid.GetLength(1);z++)
        for(int x=0;x<grid.GetLength(0);x++)
        {
            if(!painter.HasProfile(x,z)) continue;
            var data=grid[x,z].terrainData;
            var local=new TerrainLayer[definitions.Length];
            for(int i=0;i<local.Length;i++) local[i]=Layer(definitions[i],x,z);
            data.alphamapResolution=painter.Resolution;
            data.terrainLayers=local;
            data.SetAlphamaps(0,0,painter.Paint(x,z));
        }
        foreach(var wall in cliffs)
        {
            var s=painter.Cliff(wall.a.x,wall.a.y);
            if(!s) s=painter.Cliff(wall.b.x,wall.b.y);
            wall.renderer.sharedMaterial=s?s.meshMaterial:wall.original;
        }
    }

    /// <summary>Sample the painted map at world XZ. Returns the dominant definition or null.
    /// A supplied list is cleared and receives normalized nonzero weights.</summary>
    public SurfaceDefinition SampleSurface(Vector3 position,List<SurfaceWeight> weights=null)
    {
        weights?.Clear();
        if(loaded==null || definitions.Length==0) return null;
        var delta=position-grid[0,0].transform.position;
        float u=delta.x/loaded.TileSize.x,v=delta.z/loaded.TileSize.z;
        int width=grid.GetLength(0),depth=grid.GetLength(1);
        if(!(u>=0 && v>=0 && u<=width && v<=depth)) return null;
        int x=Math.Min((int)u,width-1),z=Math.Min((int)v,depth-1);
        var data=grid[x,z].terrainData;
        if(data.alphamapLayers==0) return null;
        int n=data.alphamapResolution-1;
        u=(u-x)*n;v=(v-z)*n;
        int a=Math.Min((int)u,n-1),b=Math.Min((int)v,n-1);
        var pixels=data.GetAlphamaps(a,b,2,2);
        float total=0,best=0;
        SurfaceDefinition dominant=null;
        float Value(int k)=>Mathf.Lerp(Mathf.Lerp(pixels[0,0,k],pixels[0,1,k],u-a),
            Mathf.Lerp(pixels[1,0,k],pixels[1,1,k],u-a),v-b);
        for(int i=0;i<definitions.Length;i++)
        {
            float value=Value(i);
            total+=value;
            if(value>best){best=value;dominant=definitions[i];}
        }
        if(weights!=null && total>0)
            for(int i=0;i<definitions.Length;i++)
                if(Value(i)>0) weights.Add(new SurfaceWeight(definitions[i],Value(i)/total));
        return dominant;
    }
}
