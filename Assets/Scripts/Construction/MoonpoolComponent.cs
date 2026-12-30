using UnityEngine;

/// <summary>Builds the local water column using the existing sensor, wave solver and URP renderer.</summary>
public sealed class MoonpoolComponent : MonoBehaviour
{
    public LiquidRegion Region {get;private set;}
    BoxCollider sensor;
    Vector3 bottom;
    float ceiling;
    public void Build(Moonpool pool,Vector3 size)
    {
        bottom=pool.Bottom(size);
        ceiling=size.y;
        gameObject.AddComponent<LiquidComponent>().liquid=pool.water;
        gameObject.AddComponent<LiquidRenderer>();
        var region=new GameObject("Local water");
        region.transform.SetParent(transform,false);
        sensor=region.AddComponent<BoxCollider>();
        sensor.isTrigger=true;
        sensor.size=new Vector3(pool.opening.x,1,pool.opening.y);
        SetLevel(pool.waterHeight);
        Region=region.AddComponent<LiquidRegion>();
        Region.HasSurface=true;
        region.AddComponent<LiquidSurface>();
    }

    /// <summary>Fixed gameplay level above the portal. Extend below it to cover a straddling capsule.</summary>
    public void SetLevel(float metres)
    {
        if(!sensor || !float.IsFinite(metres)) return;
        float h=Mathf.Clamp(metres,0,ceiling);
        sensor.transform.localPosition=bottom+Vector3.up*((h-1)*.5f);
        sensor.size=new Vector3(sensor.size.x,h+1,sensor.size.z);
    }
}
