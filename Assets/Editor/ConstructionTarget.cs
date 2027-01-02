using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

public sealed partial class ConstructionWindow
{
    Action<string> pickDevice;
    int returnNode;
    Side returnMode;
    string returnProp,chosen;
    B.Placement pickedProp;
    Vector2 pickScroll;

    PanelSettings pickPanel;
    DeviceLink pendingLink;

    void PickLink(GroupSettings sender,ControllerGroup group,DeviceLink current=null)
    {
        var copy=current==null?new DeviceLink():JsonUtility.FromJson<DeviceLink>(JsonUtility.ToJson(current));
        BeginPick(id=>{
            Record(true);
            copy.target=id;
            if(current==null) group.links.Add(copy);
            else group.links[group.links.IndexOf(current)]=copy;
        },current?.target,sender as PanelSettings,copy);
    }

    internal void BeginPick(Action<string> accept,string current,PanelSettings sender=null,DeviceLink link=null)
    {
        pickPanel=sender;
        pendingLink=link;
        pickDevice=accept;
        returnNode=active;
        returnMode=mode;
        returnProp=selected;
        chosen=current;
        selected=null;
        pickedProp=null;
        mode=Side.Both;
        for(int i=0;i<draft.Nodes.Count;i++)
        foreach(var p in draft.Nodes[i].Props)
            if(p.devices.Exists(d=>d!=null && d.id==current))
            {
                SelectNode(i);
                pickedProp=p;
            }
        Arrange();
        FocusNode(SceneView.lastActiveSceneView);
        if(Event.current!=null) GUIUtility.ExitGUI();
    }

    void PickPlacement(B.Placement p)
    {
        if(p==null || !p.devices.Any(d=>d!=null)) return;
        pickedProp=p;
        var devices=p.devices.Where(d=>d!=null).ToArray();
        chosen=devices.Length==1?devices[0].id:null;
        Repaint();
        SceneView.RepaintAll();
    }

    internal void FinishPick(bool confirm)
    {
        var accept=pickDevice;
        pickDevice=null;pickPanel=null;pendingLink=null;
        mode=returnMode;
        SelectNode(returnNode);
        selected=returnProp;
        pickedProp=null;
        Arrange();
        if(confirm) accept(chosen);
        Repaint();
        if(Event.current!=null) GUIUtility.ExitGUI();
    }

    void DevicePickGUI()
    {
        if(Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Escape) FinishPick(false);
        EditorGUILayout.LabelField("Pick a device in Scene or below",EditorStyles.boldLabel);
        int node=EditorGUILayout.IntSlider("Preview node",active+1,1,draft.Nodes.Count)-1;
        if(node!=active)
        {
            SelectNode(node);
            pickedProp=null;chosen=null;
            FocusNode(SceneView.lastActiveSceneView);
        }
        if(pickedProp!=null)
        {
            var options=pickedProp.devices.Where(d=>d!=null).ToArray();
            int i=EditorGUILayout.Popup("Function",Array.FindIndex(options,d=>d.id==chosen),
                options.Select(d=>d.kind+" · "+d.label).ToArray());
            if(i>=0) chosen=options[i].id;
        }
        bool valid=!string.IsNullOrEmpty(chosen);
        if(valid && pickPanel!=null)
        {
            var device=pickedProp.devices.First(d=>d?.id==chosen);
            if(pendingLink.target!=chosen)
            {
                pendingLink.target=chosen;
                DefaultProperty(pickPanel,pendingLink);
            }
            PanelLink(pickPanel,device,pendingLink);
            valid=PanelControl.Compatible(pickPanel.kind,device.kind,pendingLink);
        }
        using(new EditorGUI.DisabledScope(!valid))
            if(GUILayout.Button("Confirm device")) FinishPick(true);
        if(GUILayout.Button("Cancel")) FinishPick(false);
        pickScroll=EditorGUILayout.BeginScrollView(pickScroll);
        for(int i=0;i<draft.Nodes.Count;i++)
        {
            EditorGUILayout.LabelField("Node "+(i+1),EditorStyles.boldLabel);
            foreach(var p in draft.Nodes[i].Props)
            {
                if(!p.devices.Any(d=>d!=null)) continue;
                string title=p.side+" · "+string.Join(", ",p.devices.Where(d=>d!=null).Select(d=>d.label));
                if(!GUILayout.Button((pickedProp==p?"✓ ":"")+title)) continue;
                SelectNode(i);
                PickPlacement(p);
                FocusNode(SceneView.lastActiveSceneView);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    void PickScene(Event e,int control)
    {
        if(e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape || e.type==EventType.MouseDown && e.button==1)
        {e.Use();FinishPick(false);}
        if(e.type==EventType.MouseDown && e.button==0 && HandleUtility.nearestControl==control)
        {
            PickProp(HandleUtility.PickGameObject(e.mousePosition,false),HandleUtility.GUIPointToWorldRay(e.mousePosition));
            e.Use();
        }
        if(e.type!=EventType.Repaint) return;
        foreach(var p in Node.Props)
        {
            if(p.devices.Count==0) continue;
            var t=(p.side==Side.Exterior?outside:inside).Prop(p.id);
            if(!t || !t.gameObject.activeInHierarchy) continue;
            var bounds=SelectionBounds(t);
            using var scope=new Handles.DrawingScope(p==pickedProp?Color.yellow:Color.cyan);
            Handles.DrawWireCube(bounds.center,bounds.size);
        }
    }

    void DefaultProperty(GroupSettings sender,DeviceLink link)
    {
        var target=Devices().FirstOrDefault(d=>d.id==link.target);
        if(target==null) return;
        var ports=PanelControl.Properties(sender.kind,target.kind).ToArray();
        link.property=ports.Contains(Port.TargetPower)?Port.TargetPower:ports.FirstOrDefault();
        link.operation=LogicPorts.Type(link.property)==Signal.Event?Operation.Pulse:Operation.Set;
    }

    void PanelLink(GroupSettings sender,DeviceSettings target,DeviceLink link)
    {
        var ports=PanelControl.Properties(sender.kind,target.kind).ToArray();
        if(ports.Length==0){EditorGUILayout.HelpBox("No compatible property",MessageType.Warning);return;}
        int index=EditorGUILayout.Popup("Property",Array.IndexOf(ports,link.property),
            ports.Select(p=>p==Port.Active?"Enabled":p.ToString()).ToArray());
        if(index<0) return;
        var property=ports[index];
        var type=LogicPorts.Type(property);
        bool button=sender.kind==DeviceKind.Button;
        bool analog=sender.kind==DeviceKind.AnalogLever;
        var op=Operation.Set;
        if(type==Signal.Event) {op=Operation.Pulse;EditorGUILayout.LabelField("Operation","Pulse");}
        else if(button && type==Signal.Boolean || analog)
        {
            var alternate=analog?Operation.Rate:Operation.Toggle;
            if(EditorGUILayout.Popup("Operation",link.operation==alternate?1:0,new[]{"Set",alternate.ToString()})==1)
                op=alternate;
        }
        float low=link.low,high=link.high;
        float Field(string label,float x)=>type==Signal.Boolean?(EditorGUILayout.Toggle(label,x>=.5f)?1:0):EditorGUILayout.FloatField(label,x);
        if(op is Operation.Set or Operation.Rate)
        {
            if(!button) low=Field(analog?"Minimum":"OFF",low);
            high=Field(button?"Set":analog?"Maximum":"ON",high);
        }
        if(property==link.property && op==link.operation && low==link.low && high==link.high) return;
        if(link!=pendingLink) Record(true);
        link.property=property;link.operation=op;link.low=low;link.high=high;
    }
}
