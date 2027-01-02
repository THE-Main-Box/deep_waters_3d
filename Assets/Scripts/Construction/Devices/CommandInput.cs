using UnityEngine;
using System.Collections.Generic;

/// <summary>Publish optional group signals on logical ports without adding a physical controller.</summary>
public sealed class CommandInput:StructureDeviceComponent
{
    readonly Dictionary<object,(float level,Vector2 axis)> held=new();
    int presses;
    float value;
    Vector2 vector;
    public void Set(object key,bool down,float level,Vector2 axis,bool edge)
    {
        if(!down || !Operational) held.Remove(key);
        else
        {
            held[key]=(level,axis);
            if(edge) presses++;
        }
        value=0;vector=default;
        foreach(var item in held.Values){value+=item.level;vector+=item.axis;}
    }
    public Vector3 Read(Port port)
    {
        if(port==Port.Pressed) return Vector3.right*presses;
        if(!Operational) return default;
        if(port==Port.RotateInput) return vector;
        if(port==Port.Active) return Vector3.right;
        return Vector3.right*(port==Port.State?(held.Count>0?1:0):value);
    }
    protected override void OnDisable(){held.Clear();value=0;vector=default;base.OnDisable();}
}
