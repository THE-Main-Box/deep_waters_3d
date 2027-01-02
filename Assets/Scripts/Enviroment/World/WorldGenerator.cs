using System;
using UnityEngine;

/// <summary>Fixed grid for a generation pass. Heights follow TerrainData's [z,x] layout.</summary>
public sealed partial class WorldGenerator
{
    public readonly Vector2Int Dimensions;
    public readonly Vector3 TileSize;
    public readonly float Base;
    public readonly int Resolution;
    internal WorldProfile Profile=>profile;
    internal uint PropSeed=>SeedProvider.Derive(seed,"environmental-props");
    internal uint SurfaceSeed=>SeedProvider.Derive(seed,"surfaces");
    readonly uint terrainSeed;
    readonly TerrainGenerationAlgorithm algorithm;

    public WorldGenerator(WorldProfile profile)
    {
        if(!profile) throw new ArgumentNullException(nameof(profile));
        var issue=profile.Problem();
        if(issue!=null) throw new ArgumentException(issue,nameof(profile));
        this.profile=profile;
        seed=SeedProvider.Parse(profile.seed);
        foreach(var item in profile.overrides) local.Add(item.cell,item);
        foreach(var e in profile.edges) connections.Add((e.cell,e.north),e.transition);
        Dimensions=profile.dimensions;
        Base=profile.elevation.x;
        TileSize=new(profile.chunkSize,profile.elevation.y-Base,profile.chunkSize);
        Resolution=profile.resolution;
        terrainSeed=SeedProvider.Derive(SeedProvider.Parse(profile.seed),"terrain");
        algorithm=profile.algorithm;
    }

    float[,] Procedural(Vector2Int cell,TerrainGenerationAlgorithm algorithm)
    {
        if(cell.x<0 || cell.y<0 || cell.x>=Dimensions.x || cell.y>=Dimensions.y)
            throw new ArgumentOutOfRangeException(nameof(cell));
        int stride=Resolution-1;
        double step=(double)TileSize.x/stride;
        var heights=new float[Resolution,Resolution];
        // Shared edges have exactly the same integer sample indices on both tiles.
        for(int z=0;z<Resolution;z++)
        for(int x=0;x<Resolution;x++)
        {
            float h=algorithm.Height(terrainSeed,(cell.x*stride+x)*step,(cell.y*stride+z)*step);
            if(!float.IsFinite(h)) throw new InvalidOperationException($"Non-finite height in {cell} at {x},{z}");
            heights[z,x]=Mathf.Clamp01(h);
        }
        return heights;
    }
}
