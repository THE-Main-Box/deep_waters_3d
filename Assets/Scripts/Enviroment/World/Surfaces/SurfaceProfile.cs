using System;
using UnityEngine;

[Serializable]
public sealed class SurfaceRule
{
    public SurfaceDefinition surface;
    [Min(0)] public float weight=1;
    public Vector2 slope=new(0,90),elevation=new(-10000,10000),depth=new(0,10000);
    [Tooltip("Feather outside each range, in degrees and metres respectively."),Min(0)]
    public float slopeFade=5,heightFade=3;

    static float Mask(float value,Vector2 range,float fade)
    {
        float distance=Mathf.Max(range.x-value,value-range.y);
        return distance<=0?1:fade<=0?0:Mathf.SmoothStep(1,0,distance/fade);
    }

    public float Suitability(in SurfaceSample p)=>weight*Mask(p.slope,slope,slopeFade)*
        Mask(p.elevation,elevation,heightFade)*Mask(p.depth,depth,heightFade);
}

[CreateAssetMenu(menuName="Deep Waters/World/Surface profile")]
public sealed class SurfaceProfile : ScriptableObject
{
    public SurfaceLibrary library;
    public SurfaceDistribution algorithm;
    [Tooltip("Noise cycles per metre."),Min(.0001f)] public float frequency=.035f;
    [Range(0,1)] public float intensity=.75f;
    [Range(.05f,1)] public float softness=.7f;
    [Tooltip("First positive-weight rule is the fallback when no ranges match.")]
    public SurfaceRule[] rules=Array.Empty<SurfaceRule>();
    public SurfaceDefinition cliff;

    public string Problem()
    {
        if(!library) return "Select a surface library.";
        if(!(frequency>0 && float.IsFinite(frequency) && intensity>=0 && intensity<=1 && softness>0 && softness<=1))
            return "Invalid surface frequency, intensity or softness.";
        bool fallback=false;
        foreach(var rule in rules)
        {
            if(rule==null || !rule.surface || Array.IndexOf(library.surfaces,rule.surface)<0)
                return "Choose each surface from this profile's library.";
            var s=rule.surface;
            if(!s.layer || !s.layer.diffuseTexture || string.IsNullOrEmpty(s.id) ||
                !(s.metres.x>0 && s.metres.y>0 && float.IsFinite(s.metres.sqrMagnitude)))
                return "Check ID, TerrainLayer, diffuse texture and scale on "+s.name;
            if(!(rule.weight>=0 && float.IsFinite(rule.weight) && rule.slope.x<=rule.slope.y &&
                rule.depth.x<=rule.depth.y && rule.elevation.x<=rule.elevation.y))
                return "Invalid ranges or weight on "+s.name;
            fallback|=rule.weight>0;
        }
        if(cliff && (!cliff.meshMaterial || Array.IndexOf(library.surfaces,cliff)<0))
            return "Cliff needs a library entry with a mesh material.";
        return fallback?null:"Add a surface rule with positive weight.";
    }
}
