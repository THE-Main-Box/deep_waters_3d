using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

public sealed partial class ConstructionWindow
{
    Wire candidate;
    SignalGraph bench;
    bool related,duplicateWires;
    string search="";
    readonly Dictionary<(string,Port),Vector3> samples=new();
    readonly List<string> issues=new();
    IEnumerable<DeviceSettings> Devices()=>draft.Nodes.SelectMany(n=>n.Props).SelectMany(p=>p.devices).Where(d=>d!=null);
    void Forget(string id)
    {
        ConstructionCore.Forget(draft,id);
        bench=null;candidate=null;
    }
    void ValidateDraft()
    {
        issues.Clear();
        issues.AddRange(ConstructionCore.Validate(draft));
        if(issues.Count==0) issues.Add("No issues found");
    }
    void StartWire(DeviceSettings device,bool from)
    {
        candidate ??= new Wire();
        if(from) candidate.source=device.id;
        else candidate.target=device.id;
        ShowPanel(Panel.Wiring);
        SceneView.RepaintAll();
        GUIUtility.ExitGUI();
    }

    void WiringPanel()
    {
        var devices=new Dictionary<string,DeviceSettings>();
        var sides=new Dictionary<string,Side>();
        foreach(var n in draft.Nodes)
        foreach(var p in n.Props)
        foreach(var d in p.devices)
            if(d!=null && devices.TryAdd(d.id??"",d)) sides[d.id??""]=p.side;
        string Name(string id)=>devices.TryGetValue(id??"",out var d)?$"{sides[id]} · {d.label}":"?";
        if(GUILayout.Button("Validate blueprint")) ValidateDraft();
        foreach(var issue in issues) EditorGUILayout.HelpBox(issue,issue.StartsWith("Warning")?MessageType.Warning:
            issue=="No issues found"?MessageType.Info:MessageType.Error);
        if(mode!=Side.Both && GUILayout.Button("Show interior + exterior"))
        {
            mode=Side.Both;
            Arrange();
            FocusNode(SceneView.lastActiveSceneView);
        }
        if(candidate!=null) ConnectionEditor(devices);
        search=EditorGUILayout.TextField("Find device",search);
        if(search.Length>0)
            for(int j=0;j<draft.Nodes.Count;j++)
            foreach(var p in draft.Nodes[j].Props)
            foreach(var d in p.devices)
            {
                if(d==null) continue;
                var title=$"N{j+1} {p.side} {d.kind} {d.label}";
                if(title.IndexOf(search,System.StringComparison.OrdinalIgnoreCase)>=0 && GUILayout.Button(title))
                {SelectNode(j);SelectProp(p);FocusNode(SceneView.lastActiveSceneView);GUIUtility.ExitGUI();}
            }
        related=EditorGUILayout.ToggleLeft("Selected prop only",related);
        foreach(var w in draft.wires)
        {
            if(related && Prop?.devices.Exists(d=>d.id==w.source || d.id==w.target)!=true) continue;
            if(GUILayout.Button((w.enabled?"":"OFF • ")+Name(w.source)+"."+w.output+" → "+Name(w.target)+"."+w.input))
                candidate=JsonUtility.FromJson<Wire>(JsonUtility.ToJson(w));
        }
        if(GUILayout.Button("+ Connection")) candidate=new Wire{source=Prop?.devices.FirstOrDefault()?.id};
        if(GUILayout.Button("Reset signal preview"))
        {
            samples.Clear();
            bench=new SignalGraph(devices.Values,draft.wires);
            foreach(var s in devices.Values)
            {
                samples[(s.id,Port.Active)]=s.active?Vector3.right:default;
                if(s is PanelSettings panel) samples[(s.id,Port.Value)]=Vector3.right*panel.initial;
            }
        }
        if(bench==null) return;
        foreach(var i in bench.inputs)
        {
            foreach(var r in i.routes)
            {
                var key=(r.wire.source,r.wire.output);
                var name=Name(key.source)+"."+key.output;
                float value=samples.GetValueOrDefault(key).x;
                if(LogicPorts.Type(key.output)==Signal.Vector3)
                    samples[key]=EditorGUILayout.Vector3Field(name,samples.GetValueOrDefault(key));
                else if(LogicPorts.Type(key.output)==Signal.Vector2)
                    samples[key]=EditorGUILayout.Vector2Field(name,samples.GetValueOrDefault(key));
                else
                {
                    if(key.output==Port.Pressed) {if(GUILayout.Button(name)) value++;}
                    else if(LogicPorts.Type(key.output)==Signal.Boolean) value=EditorGUILayout.Toggle(name,value>0)?1:0;
                    else value=EditorGUILayout.FloatField(name,value);
                    samples[key]=Vector3.right*value;
                }
                GUILayout.Label($"{r.raw:0.###} → {r.value:0.###}");
            }
            EditorGUILayout.LabelField($"{Name(i.target)}.{i.port} = {i.result:0.###}   pulses {i.pulses}",EditorStyles.boldLabel);
        }
        if(GUILayout.Button("Step 0.1 s"))
        {
            bench.Step(.1f,(id,port)=>samples.GetValueOrDefault((id,port)));
            foreach(var i in bench.inputs) samples[(i.target,i.port)]=LogicPorts.Type(i.port) is Signal.Vector2 or Signal.Vector3?i.vector:Vector3.right*i.result;
            SceneView.RepaintAll();
        }
    }

    void ConnectionEditor(Dictionary<string,DeviceSettings> devices)
    {
        var w=candidate;
        int index=draft.wires.FindIndex(x=>x.id==w.id);
        Port Pick(string id,Port old,bool output)
        {
            if(!devices.TryGetValue(id??"",out var d)) return old;
            var ports=LogicPorts.List(d.kind,output).ToList();
            int choice=EditorGUILayout.Popup(output?"Output":"Input",Mathf.Max(0,ports.IndexOf(old)),
                ports.Select(p=>p+" · "+LogicPorts.Type(p)).ToArray());
            return ports[choice];
        }
        w.enabled=EditorGUILayout.Toggle("Enabled",w.enabled);
        w.source=DevicePicker("From",w.source,null,false);
        if(GUILayout.Button("Pick source")) BeginPick(id=>w.source=id,w.source);
        w.output=Pick(w.source,w.output,true);
        w.target=DevicePicker("To",w.target,null,false);
        if(GUILayout.Button("Pick target")) BeginPick(id=>w.target=id,w.target);
        w.input=Pick(w.target,w.input,false);
        w.operation=(Operation)EditorGUILayout.EnumPopup("Operation",w.operation);
        if(w.operation==Operation.Set) w.combine=(Combine)EditorGUILayout.EnumPopup("Combine",w.combine);
        var type=LogicPorts.Type(w.output);
        if(type==Signal.Number || type==Signal.Boolean) w.invert=EditorGUILayout.Toggle("Invert",w.invert);
        if(type==Signal.Number || w.operation is Operation.Increment or Operation.Decrement)
            w.multiplier=EditorGUILayout.FloatField("Multiplier / step",w.multiplier);
        if(type==Signal.Number)
        {
            w.offset=EditorGUILayout.FloatField("Offset",w.offset);
            w.deadZone=EditorGUILayout.FloatField("Dead zone",w.deadZone);
            w.remap=EditorGUILayout.Toggle("Remap",w.remap);
            if(w.remap){w.from=EditorGUILayout.Vector2Field("From",w.from);w.to=EditorGUILayout.Vector2Field("To",w.to);}
            w.limit=EditorGUILayout.Toggle("Clamp",w.limit);
            if(w.limit) w.bounds=EditorGUILayout.Vector2Field("Limits",w.bounds);
            w.threshold=EditorGUILayout.Toggle("Threshold",w.threshold);
            if(w.threshold) w.cutoff=EditorGUILayout.FloatField("Cutoff",w.cutoff);
        }
        else w.threshold=w.remap=w.limit=false;
        string error=LogicPorts.Problem(w,devices,draft.wires);
        if(error!=null) EditorGUILayout.HelpBox(error,MessageType.Warning);
        using(new EditorGUI.DisabledScope(error!=null))
            if(GUILayout.Button("Confirm connection"))
            {
                Record(true);
                if(index<0) draft.wires.Add(w);else draft.wires[index]=w;
                candidate=null;bench=null;SceneView.RepaintAll();
            }
        if(index>=0 && GUILayout.Button("Delete connection"))
        {Record(true);draft.wires.RemoveAt(index);candidate=null;bench=null;}
        if(GUILayout.Button("Cancel connection")) candidate=null;
    }

    void DrawWires()
    {
        Transform Endpoint(string id)
        {
            foreach(var p in Node.Props)
                if(p.devices.Exists(d=>d?.id==id)) return (p.side==Side.Exterior?outside:inside).Prop(p.id);
            return null;
        }
        foreach(var w in draft.wires)
            if(w.id!=candidate?.id) Draw(w);
        if(candidate!=null) Draw(candidate);

        void Draw(Wire w)
        {
            if(string.IsNullOrEmpty(w.source) || string.IsNullOrEmpty(w.target)) return;
            var a=Endpoint(w.source);var b=Endpoint(w.target);
            if(!a || !b) return;
            bool selectedWire=Prop?.devices.Exists(d=>d.id==w.source || d.id==w.target)==true;
            if(related && !selectedWire && w!=candidate) return;
            var dir=b.position-a.position;
            if(dir.sqrMagnitude<.00001f) return;
            using var scope=new Handles.DrawingScope(!w.enabled?Color.gray:candidate?.id==w.id?Color.yellow:
                LogicPorts.Type(w.output)==Signal.Number?Color.cyan:Color.magenta);
            Handles.DrawAAPolyLine(selectedWire?5:2,a.position,b.position);
            Handles.ConeHandleCap(0,a.position+dir*.65f,Quaternion.LookRotation(dir),.13f,EventType.Repaint);
        }
    }
}
