using System;
using UnityEngine;

[CreateAssetMenu(menuName="Deep Waters/World/Noise terrain")]
public sealed class NoiseTerrainAlgorithm : TerrainGenerationAlgorithm
{
    [Serializable]
    public struct Layer
    {
        [Tooltip("Stable layer key. Reordering the list does not change the seed.")]
        public int key;
        [Min(1)] public float wavelength;
        [Range(0,1)] public float amplitude;
    }

    [Range(0,1)] public float baseline=.45f;
    public Layer elevation=new(){key=0,wavelength=360,amplitude=.34f};
    public Layer[] detail={new(){key=1,wavelength=55,amplitude=.075f},
                           new(){key=2,wavelength=14,amplitude=.018f}};

    public override string Problem()
    {
        bool Valid(Layer l)=>l.wavelength>=1 && float.IsFinite(l.wavelength) && l.amplitude>=0 && l.amplitude<=1;
        if(!(baseline>=0 && baseline<=1) || !Valid(elevation)) return "Invalid elevation or baseline.";
        if(detail==null) return "Missing detail list.";
        foreach(var l in detail) if(!Valid(l)) return "Check detail wavelength and amplitude.";
        return null;
    }

    public override float Height(uint seed,double x,double z)
    {
        float h=baseline+Noise(seed,elevation,x,z);
        foreach(var l in detail) h+=Noise(seed,l,x,z);
        return Mathf.Clamp01(h);
    }

    static float Noise(uint seed,Layer layer,double x,double z)
    {
        seed=SeedProvider.Coordinate(seed,layer.key,0);
        x/=layer.wavelength;
        z/=layer.wavelength;
        return layer.amplitude*WorldNoise.Value(seed,x,z);
    }
}
