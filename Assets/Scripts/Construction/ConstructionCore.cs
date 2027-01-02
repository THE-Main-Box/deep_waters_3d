using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

/// <summary>Operations on detached blueprint data. The caller owns undo and presentation.</summary>
public static class ConstructionCore
{
    public static Vector3Int Cell(Vector3 point,Vector3 size,int floor)=>
        new(Mathf.RoundToInt(point.x/size.x),floor,Mathf.RoundToInt(point.z/size.z));

    public static Vector3 Snap(Vector3 v,float step)
    {
        if(step>0) for(int i=0;i<3;i++) v[i]=Mathf.Round(v[i]/step)*step;
        return v;
    }

    public static IEnumerable<DeviceSettings> AllDevices(B data)=>
        data.Nodes.SelectMany(n=>n.Props).SelectMany(p=>p.devices).Where(s=>s!=null);

    public static void Forget(B draft,string id)
    {
        draft.wires.RemoveAll(w=>w.source==id || w.target==id);
        foreach(var device in AllDevices(draft))
        {
            if(device is MonitorSettings monitor && monitor.source==id) monitor.source=null;
            if(device is GroupSettings owner)
                foreach(var g in owner.groups) g.links.RemoveAll(l=>l.target==id || l.source==id);
        }
    }

    public static B.Placement Duplicate(B draft,B.Node node,B.Placement p,bool duplicateWires=false)
    {
        var copy=node.AddProp(draft.models,p.type,p.side,p.position);
        copy.side=p.side;
        copy.model=p.model.Copy();
        copy.devices=PropConfiguration.Copy(p.devices,false);
        if(duplicateWires)
        {
            var ids=new System.Collections.Generic.Dictionary<string,string>();
            for(int j=0;j<p.devices.Count;j++) ids[p.devices[j].id]=copy.devices[j].id;
            foreach(var wire in draft.wires.ToArray())
            {
                if(!ids.ContainsKey(wire.source) && !ids.ContainsKey(wire.target)) continue;
                var clone=JsonUtility.FromJson<Wire>(JsonUtility.ToJson(wire));
                clone.id=Guid.NewGuid().ToString("N");
                if(ids.TryGetValue(wire.source,out var source)) clone.source=source;
                if(ids.TryGetValue(wire.target,out var targetId)) clone.target=targetId;
                draft.wires.Add(clone);
            }
        }
        copy.mount=JsonUtility.FromJson<MountRules>(JsonUtility.ToJson(p.mount));
        copy.rotation=p.rotation;
        copy.scale=p.scale;
        return copy;
    }

    public static List<string> Validate(B draft)
    {
        var issues=new List<string>();
        foreach(var slot in draft.Equipment())
            if(!slot.asset && !string.IsNullOrEmpty(slot.key)) issues.Add("Missing equipment prefab "+slot.key+". Restore prefab or select another.");
        IEnumerable<DeviceSettings> Devices()=>AllDevices(draft);
        if(!draft.models || draft.Nodes.Count==0){issues.Add("Choose a catalog and a node.");return issues;}
        if(!draft.Nodes.Any(n=>n.Parts.Count>0)) issues.Add("Place a module first.");
        issues.AddRange(new SignalGraph(Devices(),draft.wires).errors);
        var ids=Devices().Where(d=>d.id!=null).GroupBy(d=>d.id).ToDictionary(g=>g.Key,g=>g.First());
        var identities=new HashSet<string>();
        void Check(string id,string type)
        {
            if(string.IsNullOrWhiteSpace(id) || !identities.Add(id)) issues.Add(type+" invalid ID "+id);
        }
        foreach(var n in draft.Nodes)
        {
            Check(n.id,"Node");
            foreach(var part in n.Parts)
                if(draft.models.Part(part.type)==null) issues.Add("Missing part "+part.type);
            foreach(var a in n.access)
            {
                Check(a.id,"Anchor");
                var peer=n.Peer(a);
                if(a.portal && (peer==null || n.Peer(peer)!=a || peer.dimensions!=a.dimensions))
                    issues.Add("Portal "+a.id+" invalid link");
            }
            foreach(var pool in n.pools)
            {
                var error=pool.Problem(draft,n);
                if(error!=null) issues.Add(pool.label+" "+error);
                var a=n.access.Find(x=>x.id==pool.innerId);
                if(a==null || n.Peer(a)?.id!=pool.outerId) issues.Add(pool.label+" missing portal");
            }
            foreach(var p in n.Props)
            {
                Check(p.id,p.type);
                if(draft.models.Prop(p.type)==null) issues.Add("Missing prop "+p.type);
                if(!(p.scale.x>0 && p.scale.y>0 && p.scale.z>0 && float.IsFinite(p.scale.sqrMagnitude+p.position.sqrMagnitude)))
                    issues.Add("Invalid transform "+p.type);
                var m=p.mount;
                if(m.lockToSurface && (m.surfaceNormal==default || !string.IsNullOrEmpty(m.support) && n.GetProp(m.support)==null))
                    issues.Add(p.type+" missing mounting surface");
                if(p.devices.Count>0 && (p.side==Side.Both || draft.models.Prop(p.type)?.physical!=false))
                    issues.Add(p.type+" needs a fixed owner on one side");
                var extents=Vector3.Scale(draft.models.Prop(p.type)?.size??Vector3.zero,p.scale)*.5f;
                foreach(var pool in n.pools)
                {
                    var delta=p.position-pool.Bottom(draft.cellSize);
                    if(Mathf.Abs(delta.x)<pool.opening.x*.5f+extents.x && Mathf.Abs(delta.z)<pool.opening.y*.5f+extents.z &&
                       delta.y+extents.y>-.2f && delta.y-extents.y<pool.deck+1.8f)
                        issues.Add("Warning • "+p.type+" near opening "+pool.label);
                }
                if(!string.IsNullOrEmpty(m.parent) && !n.CanMount(p,n.GetProp(m.parent))) issues.Add(p.type+" invalid parent");
                for(int j=0;j<3;j++) if(m.minimum[j]>m.maximum[j]) issues.Add(p.type+" invalid bounds");
                foreach(var s in p.devices)
                {
                    if(s==null){issues.Add(p.type+" missing function");continue;}
                    Check(s.id,s.label);
                    if(DeviceSettings.MountSide(s.kind,p.side)!=p.side) issues.Add(s.label+" requires Exterior.");
                    if(s is EchoSettings echo && (echo.detection.PingOrigin || echo.detection.DirectionReference || echo.detection.TargetTransform))
                        issues.Add(s.label+" uses an external Transform. Use a local direction and offset for structural sonar.");
                    if(s is EchoSettings sensor)
                    {
                        var model=p.model.asset?p.model.asset:draft.models.Prop(p.type)?.prefab;
                        foreach(var path in new[]{sensor.originPath,sensor.referencePath,sensor.targetPath})
                            if(!string.IsNullOrEmpty(path) && (!model || !EchoSettings.Resolve(model.transform,path)))
                                issues.Add(s.label+" missing prefab transform "+path+". Reassign in Detection.");
                    }
                    if(s is MonitorSettings screen && !Devices().Any(other=>other.id==screen.source &&
                        other.kind==(s.kind==DeviceKind.CameraMonitor?DeviceKind.Camera:DeviceKind.Sonar))) issues.Add("Warning • "+s.label+" missing source");
                    if(s is CaptureSettings c && Vector3.Max(c.minimum,c.maximum)!=c.maximum) issues.Add(s.label+" invalid limits");
                    if(s is BallastSettings t && (t.capacity<=0 || t.density<=0 || t.fillRate<0 || t.emptyRate<0)) issues.Add(s.label+" invalid tank");
                    if(s is ThrustSettings && n.Parts.Count==0) issues.Add("Warning • "+s.label+" check exterior body");
                    if(s is GroupSettings console) foreach(var g in console.groups)
                    {
                        Check(g.id,g.label);
                        if(g.links.Count==0) issues.Add("Warning • "+g.label+" empty");
                        foreach(var l in g.links)
                        {
                            if(!ids.TryGetValue(l.target??"",out var device)) issues.Add(g.label+" missing target");
                            else if(s is PanelSettings && !PanelControl.Compatible(s.kind,device.kind,l))
                                issues.Add(g.label+" incompatible "+device.label+" / "+l.property);
                        }
                    }
                }
            }
        }
        return issues;
    }
}
