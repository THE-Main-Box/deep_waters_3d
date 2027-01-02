using System;
using System.Collections.Generic;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

/// <summary>Copies serialized configuration, never installed components or live command state.</summary>
public static class PropConfiguration
{
    static DeviceSettings Clone(DeviceSettings source) =>
        (DeviceSettings)JsonUtility.FromJson(JsonUtility.ToJson(source),source.GetType());

    // References between functions on the same prop follow the clone. A reusable
    // definition cannot assume any particular external monitor, portal or group target.
    public static List<DeviceSettings> Copy(List<DeviceSettings> source,bool portable)
    {
        var ids=new Dictionary<string,string>();
        var result=new List<DeviceSettings>();
        foreach(var original in source)
        {
            var copy=Clone(original);
            copy.id=Guid.NewGuid().ToString("N");
            ids.Add(original.id,copy.id);
            result.Add(copy);
        }
        string Map(string key)=>string.IsNullOrEmpty(key)?key:
            ids.TryGetValue(key,out var id)?id:portable?null:key;
        foreach(var copy in result)
        {
            if(copy is DoorSettings door) door.anchor=null;
            if(copy is MonitorSettings monitor) monitor.source=Map(monitor.source);
            if(copy is not GroupSettings controls) continue;
            foreach(var group in controls.groups)
            {
                group.id=Guid.NewGuid().ToString("N");
                foreach(var link in group.links)
                {
                    link.target=Map(link.target);
                    link.source=Map(link.source);
                }
                if(portable) group.links.RemoveAll(link=>string.IsNullOrEmpty(link.target));
            }
        }
        return result;
    }

    public static ModelSet.PropType Capture(ModelSet.PropType source,B.Placement p,string title)
    {
        return new ModelSet.PropType
        {
            id=Guid.NewGuid().ToString("N"),displayName=title,
            prefab=p.model.asset?p.model.asset:source.prefab,
            primitive=source.primitive,size=source.size,material=source.material,
            mass=source.mass,volume=source.volume,physical=source.physical,grabbable=source.grabbable,
            functions=Copy(p.devices,true)
        };
    }

    public static Side SideFor(ModelSet.PropType definition,Side requested)
    {
        if(definition.functions.Count==0) return requested;
        if(definition.functions.Exists(d=>d!=null && DeviceSettings.Exterior(d.kind))) return Side.Exterior;
        return requested==Side.Both?Side.Interior:requested;
    }

    /// <summary>Restores authored defaults while retaining instance-specific references.</summary>
    public static DeviceSettings Defaults(ModelSet.PropType definition,DeviceSettings current)
    {
        var template=definition.functions.Find(d=>d!=null && d.kind==current.kind);
        var fresh=template==null?DeviceSettings.Create(current.kind):Clone(template);
        fresh.id=current.id;
        if(fresh is GroupSettings group && current is GroupSettings previous) group.groups=previous.groups;
        if(fresh is DoorSettings door) door.anchor=((DoorSettings)current).anchor;
        if(fresh is MonitorSettings monitor) monitor.source=((MonitorSettings)current).source;
        return fresh;
    }
}
