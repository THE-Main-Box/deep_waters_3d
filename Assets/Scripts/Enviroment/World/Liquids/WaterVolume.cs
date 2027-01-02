using System;
using UnityEngine;

/// <summary>Local XZ rectangle in chunk fractions. Y bounds are metres above the world datum.</summary>
[Serializable]
public sealed class WaterVolume
{
    public Liquid liquid,visualOverride;
    public Rect footprint=new(0,0,1,1);
    public Vector2 levels=new(-220,0);
    public bool freeSurface=true,renderSurface=true,dynamicSurface;
    [Range(3,254)] public int resolution=64;
    public Vector3 flow;
    [Min(0)] public float blendWidth=8;
    public string Problem()
    {
        if(!liquid) return "Missing Liquid asset.";
        if(!(footprint.xMin>=0 && footprint.yMin>=0 && footprint.xMax<=1 && footprint.yMax<=1 &&
            footprint.width>0 && footprint.height>0 && levels.x<levels.y && float.IsFinite(levels.y-levels.x)))
            return "Liquid needs a positive rectangle within [0,1] and increasing levels.";
        return null;
    }
}
