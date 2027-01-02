using System;
using UnityEngine;

public enum WaterFilter { Any, Submerged, Dry }

[Serializable]
public class PropRule
{
    [Tooltip("Select one asset or leave empty to select by tag.")] public AssetDefinition asset;
    public string tag;
    [Min(0)] public float weight=1;
    public SurfaceDefinition[] surfaces=Array.Empty<SurfaceDefinition>();
    [Range(0,1)] public float minimumWeight=.25f;
    public Vector2 slope=new(0,90),depth=new(0,10000),elevation=new(-10000,10000);
    public WaterFilter water;
    public Vector2 scale=new(.8f,1.2f),yaw=new(0,360);
    [Min(0)] public float spacing=3;
    public bool align=true;
    public float offset;
}

[CreateAssetMenu(menuName="Deep Waters/World/Prop profile")]
public sealed class PropProfile : ScriptableObject
{
    public AssetLibrary library;
    [Tooltip("Per 1000 m². One pass counts candidates. Additional passes retry rejected placements up to the density target."),Min(0)] public float density=2;
    [Range(1,6)] public int placementPasses=1;
    [Min(0), Tooltip("Across all chunks using this profile. Zero means no extra cap.")] public int maxInstances;
    [Range(0,1)] public float clustering;
    [Min(.01f),Tooltip("Noise wavelength in metres. Smaller values give more frequent clusters.")] public float clusterSize=35;
    public PropRule[] rules=Array.Empty<PropRule>();
}
