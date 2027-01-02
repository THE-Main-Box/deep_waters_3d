using UnityEngine;

/// <summary>Sample a continuous field in metres relative to the world's lower corner.
/// Return normalized elevation. Do not keep mutable per-chunk state on this asset.</summary>
public abstract class TerrainGenerationAlgorithm : ScriptableObject
{
    public virtual string Problem()=>null;
    public abstract float Height(uint seed,double x,double z);
}
