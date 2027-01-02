using System.Collections.Generic;
using UnityEngine;

/// <summary>One instance per authorized operator. Release all contributions on disposal.</summary>
public sealed class CommandController:System.IDisposable
{
    readonly StructureComponent owner;
    readonly Dictionary<DeviceLink,object> keys=new();
    readonly HashSet<ControllerGroup> held=new();
    public CommandController(StructureComponent owner)=>this.owner=owner;
    public bool Held(ControllerGroup group)=>held.Contains(group);
    public void Drive(ControllerGroup group,bool down,float level=1,Vector2 axis=default,float dt=0)
    {
        bool rising=down && held.Add(group);
        if(!down && !held.Remove(group)) return;
        foreach(var link in group.links)
        {
            var d=owner.GetDeviceById(link.target);
            if(!d || !d.Supports(link.command)) continue;
            if(link.command==DeviceCommand.Signal && d is CommandInput input)
            {
                if(!keys.TryGetValue(link,out var key)) keys[link]=key=new object();
                input.Set(key,down,level*link.power,axis*link.power,rising);
            }
            else if(link.command==DeviceCommand.Power && d is IPowerControl motor)
            {
                if(!keys.TryGetValue(link,out var key)) keys[link]=key=new object();
                motor.SetPower(key,down?link.power*Mathf.Clamp(level,-1,1):0);
            }
            else if(link.command==DeviceCommand.Rotate && d is StructureCameraComponent camera)
            {
                if(down && camera.Operational) camera.Rotate(axis,dt);
            }
            else if(rising) d.Execute(link.command,link.source);
        }
    }
    public void Dispose()
    {
        foreach(var pair in keys)
            {
                if(!owner) continue;
                var target=owner.GetDeviceById(pair.Key.target);
                if(target is IPowerControl motor) motor.SetPower(pair.Value,0);
                if(target is CommandInput input) input.Set(pair.Value,false,0,default,false);
            }
        held.Clear();keys.Clear();
    }
}
