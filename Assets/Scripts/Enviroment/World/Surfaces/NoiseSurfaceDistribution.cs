using UnityEngine;

[CreateAssetMenu(menuName="Deep Waters/World/Surface noise")]
public sealed class NoiseSurfaceDistribution : SurfaceDistribution
{
    [Range(0,1)] public float fineDetail=.25f;
    public override float Score(uint seed,in SurfaceSample sample,SurfaceRule rule,SurfaceProfile profile)
        =>Evaluate(seed,sample,profile,fineDetail);

    internal static float Evaluate(uint seed,in SurfaceSample p,SurfaceProfile profile,float detail=.25f)
    {
        double x=p.x*profile.frequency,z=p.z*profile.frequency;
        float coarse=WorldNoise.Value(seed,x,z);
        float fine=WorldNoise.Value(SeedProvider.Coordinate(seed,1,0),x*4,z*4);
        return 1+profile.intensity*Mathf.Lerp(coarse,fine,detail);
    }
}
