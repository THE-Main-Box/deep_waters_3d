using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

/// <summary>Owns only the transient terrains and data it creates. Dispose before replacing a world.</summary>
public sealed partial class WorldLoader : IDisposable
{
    readonly List<(GameObject tile,TerrainData data)> owned=new();
    Terrain[,] grid;
    public int Count=>owned.Count;
    public Terrain At(int x,int z)=>grid[x,z];

    public void Load(WorldGenerator source,Vector3 origin,Scene scene,bool surfaces=true)
    {
        if(grid!=null) throw new InvalidOperationException("Clear the current terrain first.");
        if(!scene.IsValid() || !scene.isLoaded) throw new ArgumentException("Choose a loaded scene.");
        int width=source.Dimensions.x,depth=source.Dimensions.y;
        grid=new Terrain[width,depth];
        try
        {
            for(int z=0;z<depth;z++)
            for(int x=0;x<width;x++)
            {
                var heights=source.GenerateChunk(new(x,z));
                var data=new TerrainData();
                owned.Add((null,data));
                data.hideFlags=HideFlags.DontSave;
                data.heightmapResolution=source.Resolution;
                data.size=source.TileSize;
                data.SetHeights(0,0,heights);
                var go=new GameObject($"World Terrain [{x}, {z}]");
                owned[owned.Count-1]=(go,data);
                go.SetActive(false);
                SceneManager.MoveGameObjectToScene(go,scene);
                if(!Application.isPlaying) go.hideFlags=HideFlags.HideAndDontSave;
                go.transform.position=origin+new Vector3(x*source.TileSize.x,source.Base,z*source.TileSize.z);
                var tile=go.AddComponent<Terrain>();
                tile.allowAutoConnect=false;
                if(source.Profile.terrainMaterial) tile.materialTemplate=source.Profile.terrainMaterial;
                tile.terrainData=data;
                go.AddComponent<TerrainCollider>().terrainData=data;
                grid[x,z]=tile;
                go.SetActive(true);
            }
            Terrain Get(int x,int z)=>x<0 || z<0 || x>=width || z>=depth?null:grid[x,z];
            for(int z=0;z<depth;z++)
            for(int x=0;x<width;x++)
            {
                var cell=new Vector2Int(x,z);
                Terrain Neighbor(int a,int b)
                {
                    var other=Get(a,b);
                    if(!other) return null;
                    if(source.Connection(cell,new(a,b)).factor==1) return other;
                    if(a>x || b>z) Join(grid[x,z],other,a>x,source.CliffMaterial,cell);
                    return null;
                }
                grid[x,z].SetNeighbors(Neighbor(x-1,z),Neighbor(x,z+1),Neighbor(x+1,z),Neighbor(x,z-1));
            }
            loaded=source;
            if(surfaces) RegenerateSurfaces();
            source.ReleaseHeightCache();
            LoadWater(source,origin,scene);
            RegenerateProps();
        }
        catch {Dispose();throw;}
    }

    /// <summary>Local elevation of the final terrain at XZ measured from the world corner.</summary>
    public float Seabed(float x,float z)
    {
        if(loaded==null) throw new InvalidOperationException("Generate terrain first.");
        float u=x/loaded.TileSize.x,v=z/loaded.TileSize.z;
        if(!(u>=0 && u<loaded.Dimensions.x && v>=0 && v<loaded.Dimensions.y))
            throw new ArgumentOutOfRangeException("Spawn XZ outside world.");
        return loaded.Base+grid[(int)u,(int)v].terrainData.GetInterpolatedHeight(u-(int)u,v-(int)v);
    }

    public void Dispose()
    {
        ClearProps();
        foreach(var (tile,data) in owned)
        {
            if(tile) {tile.SetActive(false);Release(tile);}
            if(data) Release(data);
        }
        ClearWater();
        cliffs.Clear();
        ReleaseLayers();
        loaded=null;
        foreach(var mesh in walls) if(mesh) Release(mesh);
        walls.Clear();
        if(fallback) Release(fallback);
        fallback=null;
        owned.Clear();
        grid=null;
    }

    static void Release(Object item)
    {
        if(Application.isPlaying) Object.Destroy(item);
        else Object.DestroyImmediate(item);
    }
}
