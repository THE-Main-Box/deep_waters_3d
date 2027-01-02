using System;
using UnityEngine;

public enum TerrainMode { Procedural, Prebaked, Hybrid }

[Serializable]
public struct TerrainTransition
{
    [Range(0,1)] public float factor;
    [Min(0),Tooltip("Metres on each side. Zero affects only the border sample.")] public float width;
    public static TerrainTransition Continuous=>new(){factor=1,width=16};
}

[Serializable]
public class TerrainTile
{
    public TerrainData data;
    [Tooltip("Compatible reference seabed elevation in metres.")] public Vector2 elevation=new(-10000,10000);
    public Vector2 depth=new(0,10000);
    [Tooltip("Compatible local relief in metres.")] public Vector2 relief=new(0,10000);
    [Min(0),Tooltip("Max difference in metres from reference samples along the four edges.")]
    public float edgeTolerance=10000;
    public static bool Contains(Vector2 range,float value)=>range.x<=value && value<=range.y;
}

[CreateAssetMenu(menuName="Deep Waters/World/Biome")]
public sealed class BiomeProfile : ScriptableObject
{
    public string id=Guid.NewGuid().ToString("N");
    public string displayName="Biome";
    public Color mapColor=new(.2f,.7f,.7f);
    [Min(0)] public float weight=1;
    [Min(.001f),Tooltip("Spatial frequency in cycles per chunk.")] public float frequency=.25f;
    public Vector2 elevation=new(-10000,10000),depth=new(0,10000);
    public TerrainGenerationAlgorithm terrain;
    public SurfaceProfile surfaces;
    public PropProfile props;
    public TerrainTransition transition=TerrainTransition.Continuous;
    public TerrainTile[] tiles=Array.Empty<TerrainTile>();
    public WaterVolume[] liquids=Array.Empty<WaterVolume>();
}

[Serializable]
public class ChunkSettings
{
    public Vector2Int cell;
    public BiomeProfile biome;
    public bool replaceLiquids;
    public WaterVolume[] liquids=Array.Empty<WaterVolume>();
}

[Serializable]
public class EdgeSettings
{
    public Vector2Int cell;
    [Tooltip("X+ when disabled, Z+ when enabled.")] public bool north;
    public TerrainTransition transition=TerrainTransition.Continuous;
}
