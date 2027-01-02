using UnityEngine;

[CreateAssetMenu(menuName="Deep Waters/World/Profile")]
public sealed class WorldProfile : ScriptableObject
{
    [Header("Terrain")]
    public string seed="Deep Waters";
    [Tooltip("Number of chunks on X and Z.")] public Vector2Int dimensions=new(3,3);
    [Tooltip("Width and length of each tile in metres."),Min(1)] public int chunkSize=256;
    [Tooltip("Height samples per side, 2^n + 1.")] public int resolution=129;
    [Tooltip("Lowest and highest elevations in metres, relative to the world origin.")]
    public Vector2 elevation=new(-220,-10);
    public TerrainGenerationAlgorithm algorithm;

    public float seaLevel;
    public TerrainMode mode;
    public TerrainTile[] tiles=System.Array.Empty<TerrainTile>();
    public TerrainTransition transition=TerrainTransition.Continuous;
    public Material cliffMaterial;
    [Tooltip("Shared terrain shader material, e.g. URP Terrain Lit. Leave empty for the Unity default.")]
    public Material terrainMaterial;
    public EdgeSettings[] edges=System.Array.Empty<EdgeSettings>();
    [Header("Biomes")]
    public BiomeDistribution distribution;
    public BiomeProfile[] biomes=System.Array.Empty<BiomeProfile>();
    public ChunkSettings[] overrides=System.Array.Empty<ChunkSettings>();
    [Header("Surfaces")]
    public SurfaceProfile surfaces;
    [Tooltip("Power of two, 16 to 1024.")] public int alphamapSize=64;
    [Min(0)] public float surfaceBlendWidth=12;
    [Range(0,1)] public float surfaceBlendIntensity=1;
    [Header("Environmental props")]
    public bool generateProps;
    public PropProfile props;
    [Header("Liquids")]
    public bool generateLiquids;
    public WaterVolume[] liquids=System.Array.Empty<WaterVolume>();

    public string Problem()
    {
        if(string.IsNullOrWhiteSpace(seed)) return "Enter a seed.";
        if(dimensions.x<1 || dimensions.y<1 || chunkSize<1) return "Dimensions and chunk size must be positive.";
        if(resolution<33 || resolution>4097 || !Mathf.IsPowerOfTwo(resolution-1))
            return "Resolution must be 33, 65, 129, 257, 513, 1025, 2049 or 4097.";
        long count=(long)dimensions.x*dimensions.y;
        if(count>1024 || count*resolution*resolution>34000000)
            return "Full loading budget exceeded (1024 tiles or 34 million samples).";
        if((long)Mathf.Max(dimensions.x,dimensions.y)*chunkSize>16777216)
            return "World extent exceeds metre precision.";
        float height=elevation.y-elevation.x;
        if(!(height>0) || !float.IsFinite(height)) return "Elevation needs finite, increasing limits.";
        if(!algorithm) return "Choose a reference terrain algorithm.";
        if(!float.IsFinite(seaLevel)) return "Invalid sea level.";
        bool Inside(Vector2Int c)=>c.x>=0 && c.y>=0 && c.x<dimensions.x && c.y<dimensions.y;
        bool Valid(TerrainTransition t)=>t.factor>=0 && t.factor<=1 && t.width>=0 && float.IsFinite(t.width);
        if(!Valid(transition)) return "Invalid transition.";
        var ids=new System.Collections.Generic.HashSet<string>();
        foreach(var b in biomes)
        {
            if(!b || string.IsNullOrWhiteSpace(b.id) || !ids.Add(b.id)) return "Missing biome or duplicate biome ID.";
            if(!(b.weight>=0 && b.frequency>0 && float.IsFinite(b.frequency+b.weight)) || !Valid(b.transition) ||
                !(b.elevation.x<=b.elevation.y && b.depth.x<=b.depth.y)) return "Invalid biome settings: "+b.displayName;
            if(b.terrain && b.terrain.Problem() is string error) return b.displayName+" "+error;
        }
        var cells=new System.Collections.Generic.HashSet<Vector2Int>();
        foreach(var o in overrides)
            if(o==null || !Inside(o.cell) || !cells.Add(o.cell) || o.biome && System.Array.IndexOf(biomes,o.biome)<0)
                return "Invalid chunk override or biome outside the library.";
        var pairs=new System.Collections.Generic.HashSet<(Vector2Int,bool)>();
        foreach(var e in edges)
            if(e==null || !Inside(e.cell) || !Inside(e.cell+(e.north?Vector2Int.up:Vector2Int.right)) ||
                !pairs.Add((e.cell,e.north)) || !Valid(e.transition)) return "Invalid or duplicate transition.";
        if(algorithm.Problem() is string issue) return issue;
        return SurfaceProblem();
    }

    public string SurfaceProblem()
    {
        if(!Mathf.IsPowerOfTwo(alphamapSize) || alphamapSize<16 || alphamapSize>1024 ||
            !(surfaceBlendWidth>=0 && float.IsFinite(surfaceBlendWidth) && surfaceBlendIntensity>=0 && surfaceBlendIntensity<=1))
            return "Invalid alphamap size or blending.";
        if(surfaces && surfaces.Problem() is string message) return message;
        foreach(var b in biomes)
            if(b && b.surfaces && b.surfaces.Problem() is string problem) return b.displayName+" / "+problem;
        return null;
    }
}
