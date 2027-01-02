using UnityEngine;

/// <summary>Keeps dry structure mass separate from objects currently in the cabin.</summary>
[DisallowMultipleComponent]
public sealed class StructuralHull : MonoBehaviour
{
    internal Transform cabin;
    internal float dryMass;
    internal Vector3 dryMoment;
    internal LiquidInteractionComponent liquid;
    internal readonly System.Collections.Generic.HashSet<BallastComponent> tanks=new();
    Vector3 previous;
    float lastMass;
    internal void Initialize(Transform interior,float mass,Vector3 moment,LiquidInteractionComponent interaction)
    {
        cabin=interior;dryMass=mass;dryMoment=moment;liquid=interaction;
        lastMass=0;
        FixedUpdate();
    }
    void FixedUpdate()
    {
        if(!cabin || !liquid || dryMass<=0) return;
        var moment=dryMoment;
        float total=dryMass;
        foreach(var tank in tanks)
        {
            if(!tank) continue;
            total+=tank.Mass;
            moment+=tank.Center*tank.Mass;
        }
        foreach(var item in SpatialEntity.Active)
        {
            if(item.space!=cabin || !item.IsCargo) continue;
            var rb=item.Body;
            total+=rb.mass;
            moment+=cabin.InverseTransformPoint(rb.worldCenterOfMass)*rb.mass;
        }
        var center=moment/total;
        if(total==lastMass && (center-previous).sqrMagnitude<1e-12f) return;
        previous=center;lastMass=total;
        liquid.SetMass(total);
        liquid.SetCenterOfMass(center);
    }
}
