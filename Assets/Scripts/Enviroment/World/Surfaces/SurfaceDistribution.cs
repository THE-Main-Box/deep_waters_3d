using UnityEngine;

public readonly struct SurfaceSample
{
    public readonly double x,z;
    public readonly float slope,elevation,depth;
    public SurfaceSample(double x,double z,float slope,float elevation,float seaLevel)
    {
        this.x=x;this.z=z;this.slope=slope;this.elevation=elevation;
        depth=Mathf.Max(0,seaLevel-elevation);
    }
}

/// <summary>Return a nonnegative relative score. The painter applies range masks and normalization.</summary>
public abstract class SurfaceDistribution : ScriptableObject
{
    public abstract float Score(uint seed,in SurfaceSample sample,SurfaceRule rule,SurfaceProfile profile);
}
