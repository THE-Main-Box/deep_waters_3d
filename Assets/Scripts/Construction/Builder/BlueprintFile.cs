using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

/// <summary>Portable logical snapshot, resolved against the sandbox template rather than Unity instance IDs.</summary>
public static class BlueprintFile
{
    [Serializable] class Snapshot
    {
        public int version=1;
        public string data;
        public List<Function> functions=new();
        public List<string> water=new();
    }
    [Serializable] class Function
    {
        public string owner,json;
        public DeviceKind kind;
    }

    public static string Encode(B draft)
    {
        var data=draft.Copy();
        try
        {
            var snapshot=new Snapshot();
            data.models=null;
            foreach(var slot in data.Equipment()) slot.asset=null;
            foreach(var node in data.Nodes)
            {
                foreach(var pool in node.pools)
                {
                    snapshot.water.Add(pool.water?pool.water.id:null);
                    pool.water=null;
                }
                foreach(var prop in node.Props)
                {
                    foreach(var device in prop.devices)
                    {
                        if(device is EchoSettings echo && (echo.detection.PingOrigin || echo.detection.DirectionReference || echo.detection.TargetTransform))
                            throw new InvalidOperationException("Sonar with scene references requires an editor asset.");
                        snapshot.functions.Add(new Function{owner=prop.id,kind=device.kind,json=JsonUtility.ToJson(device)});
                    }
                    prop.devices.Clear();
                }
            }
            snapshot.data=JsonUtility.ToJson(data);
            return JsonUtility.ToJson(snapshot);
        }
        finally{Release(data);}
    }

    public static B Decode(string json,B template)
    {
        var snapshot=JsonUtility.FromJson<Snapshot>(json);
        if(snapshot==null || snapshot.version!=1 || string.IsNullOrEmpty(snapshot.data)) throw new InvalidDataException("Unknown blueprint format.");
        var data=ScriptableObject.CreateInstance<B>();
        try
        {
            JsonUtility.FromJsonOverwrite(snapshot.data,data);
            data.hideFlags=HideFlags.HideAndDontSave;
            data.models=template.models;
            var equipment=new Dictionary<string,GameObject>();
            foreach(var slot in template.Equipment())
                if(slot.asset && !string.IsNullOrEmpty(slot.key)) equipment[slot.key]=slot.asset;
            foreach(var slot in data.Equipment())
            {
                slot.asset=null;
                if(!string.IsNullOrEmpty(slot.key) && !equipment.TryGetValue(slot.key,out slot.asset))
                    throw new InvalidDataException("Missing equipment variant "+slot.key+" in template.");
            }
            var liquids=new Dictionary<string,Liquid>();
            foreach(var node in template.Nodes)
                foreach(var pool in node.pools) if(pool.water) liquids[pool.water.id]=pool.water;
            var owners=new Dictionary<string,B.Placement>();
            int index=0;
            foreach(var node in data.Nodes)
            {
                foreach(var pool in node.pools)
                {
                    string id=snapshot.water[index++];
                    if(!string.IsNullOrEmpty(id) && !liquids.TryGetValue(id,out pool.water))
                        throw new InvalidDataException("Missing liquid "+id);
                }
                foreach(var prop in node.Props) owners.Add(prop.id,prop);
            }
            foreach(var entry in snapshot.functions)
            {
                var device=DeviceSettings.Create(entry.kind);
                JsonUtility.FromJsonOverwrite(entry.json,device);
                if(device.kind!=entry.kind) throw new InvalidDataException("Device type mismatch.");
                owners[entry.owner].devices.Add(device);
            }
            var problem=ConstructionCore.Validate(data).Find(s=>!s.StartsWith("Warning"));
            if(problem!=null) throw new InvalidDataException(problem);
            return data;
        }
        catch{Release(data);throw;}
    }

    static void Release(B data)
    {
        if(Application.isPlaying) UnityEngine.Object.Destroy(data);
        else UnityEngine.Object.DestroyImmediate(data);
    }
}
