using System.Linq;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

public sealed partial class RuntimeBuilder
{
    int face;
    Wire wire;
    DeviceSettings source;
    bool listProps;
    static bool Button(string text)=>GUILayout.Button(text);
    static bool Toggle(string text,bool value)=>GUILayout.Toggle(value,text);
    static float Number(string title,float value,float step,float min=-10000000,float max=10000000)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(title,GUILayout.Width(105));
        if(Button("−")) value=Mathf.Clamp(value-step,min,max);
        GUILayout.Label(value.ToString("0.###"),GUILayout.Width(68));
        if(Button("+")) value=Mathf.Clamp(value+step,min,max);
        GUILayout.EndHorizontal();
        return value;
    }

    void Details()
    {
        GUILayout.BeginHorizontal();
        if(Button("Node ‹")){node=(node+draft.Nodes.Count-1)%draft.Nodes.Count;ResetSelection();}
        GUILayout.Label((node+1)+" / "+draft.Nodes.Count);
        if(Button("›")){node=(node+1)%draft.Nodes.Count;ResetSelection();}
        if(Button("Add node"))
        {
            draft.AddNode(Vector3.right*draft.cellSize.x*4*draft.Nodes.Count);
            node=draft.Nodes.Count-1;ResetSelection();
        }
        GUILayout.EndHorizontal();
        int level=(int)Number("Floor",floor,1,-100,100);
        if(level!=floor){floor=level;ResetSelection();}
        int view=GUILayout.Toolbar((int)side,new[]{"Interior","Exterior"});
        if(view!=(int)side){side=(Side)view;ResetSelection();}
        snap=Number("Snap · m",snap,.05f,0,2);
        float step=snap<.001f?.01f:snap;
        if(equipment!=null || moving && prop!=null) height=Number("Height · m",height,step);
        if(part!=null || prop!=null || module!=null || equipment!=null)
        {
            GUILayout.BeginHorizontal();
            if(Button("Rotate")) Rotate();
            if(part!=null || prop!=null)
            {
                if(Button("Move")){moving=true;copyProp=false;}
                if(Button("Copy")) Duplicate();
                if(Button("Delete")) Delete();
            }
            GUILayout.EndHorizontal();
        }
        if(part!=null) ModuleSettings();
        if(prop!=null) PropSettings(step);
        listProps=Toggle("List all props",listProps);
        if(listProps)
        {
            foreach(var p in Node.Props)
            {
                var label=p.devices.FirstOrDefault()?.label??p.type;
                if(!Button($"{label}   {p.side}   {p.position:F1}")) continue;
                ResetSelection();prop=p;
                side=p.side==Side.Both?side:p.side;
                floor=Mathf.RoundToInt(p.position.y/draft.cellSize.y);
                height=p.position.y-floor*draft.cellSize.y;
                pan=new Vector2(-p.position.x,p.position.z)*(zoom/Mathf.Max(draft.cellSize.x,draft.cellSize.z));
            }
        }
        GUILayout.Space(10);
        GUILayout.Label("DEPLOY   /   REPLACE IN SANDBOX");
        stationary=Toggle("Static structure",stationary);
        inside=Toggle("Spawn inside",inside);
        if(inside)
        {
            feet.x=Number("Cabin X",feet.x,step);
            feet.y=Number("Feet Y",feet.y,step);
            feet.z=Number("Cabin Z",feet.z,step);
            if(Button("Center on selected module") && part!=null && node==pilot.cabinNode)
                feet=Vector3.Scale(part.anchor,draft.cellSize)+Vector3.up*(.15f-draft.cellSize.y*.5f);
        }
    }

    void ModuleSettings()
    {
        GUILayout.Label(part.type+"   "+part.anchor);
        face=GUILayout.SelectionGrid(face,new[]{"N","E","S","W","Up","Down"},3);
        var dir=Directions[face];
        var c=part.anchor;
        if(Node.GetPart(c+dir)!=null)
        {
            if(Node.HasConnectionOverride(c,c+dir) && Button("Reset connection")) Node.ResetConnection(c,c+dir);
            bool open=Node.IsOpen(draft.models,c,c+dir);
            if(Button(open?"Close connection":"Open connection") && !Node.SetInternalConnection(draft.models,c,c+dir,!open))
                message="Incompatible ports or opening.";
        }
        else if(Button("Cut paired passage"))
        {
            var f=new FaceOpening{cell=c,side=side,normal=dir,partial=true,size=new Vector2(1.6f,2.3f)};
            if(dir.y==0) f.offset.y=(f.size.y-draft.cellSize.y)*.5f;
            message=Node.CreatePassage(draft,f)==null?"Unsupported or occupied opening.":"Paired passage created.";
        }
    }

    void PropSettings(float step)
    {
        GUILayout.Label(prop.type);
        var pos=prop.position;
        pos.x=Number("X",pos.x,step);pos.y=Number("Y",pos.y,step);pos.z=Number("Z",pos.z,step);
        var scale=prop.scale;
        scale.x=Number("Scale X",scale.x,.1f,.01f);
        scale.y=Number("Scale Y",scale.y,.1f,.01f);
        scale.z=Number("Scale Z",scale.z,.1f,.01f);
        var angles=prop.rotation.eulerAngles;
        var next=angles;
        next.x=Number("Pitch",angles.x,15);next.y=Number("Yaw",angles.y,15);next.z=Number("Roll",angles.z,15);
        if(pos!=prop.position || scale!=prop.scale || angles!=next)
        {
            TransformProp(pos,Quaternion.Euler(next),scale);
            height=prop.position.y-floor*draft.cellSize.y;
        }
        if(prop.devices.Count==0) return;
        if(prop.devices.Count>1 && Button("Next function")) function=(function+1)%prop.devices.Count;
        var device=prop.devices[function];
        GUILayout.Label(device.kind.ToString());
        device.label=GUILayout.TextField(device.label??"",50);
        device.active=Toggle("Enabled",device.active);
        switch(device)
        {
            case ThrustSettings t:
                t.maxForce=Number("Force · N",t.maxForce,10000,0);
                t.minPower=Number("Reverse",t.minPower,.1f,-1,0);
                t.maxPower=Number("Forward",t.maxPower,.1f,0,1);
                break;
            case CaptureSettings c:
                c.fieldOfView=Number("FOV",c.fieldOfView,5,10,155);
                c.lockX=Toggle("Lock pitch",c.lockX);
                c.lockY=Toggle("Lock yaw",c.lockY);
                c.refreshRate=Number("Hz",c.refreshRate,1,1,60);
                break;
            case EchoSettings s:
                s.detection.AutoPing=Toggle("Auto ping",s.detection.AutoPing);
                s.detection.DirectionalPing=Toggle("Directional",s.detection.DirectionalPing);
                s.detection.EmissionAngle=Number("Cone °",s.detection.EmissionAngle,5,.1f,360);
                s.detection.PingInterval=Number("Interval s",s.detection.PingInterval,.1f,.01f);
                s.detection.Range=Number("Range · m",s.detection.Range,5,1,1000);
                break;
            case BallastSettings b:
                b.capacity=Number("Capacity m³",b.capacity,.1f,.01f);
                b.target=Number("Target",b.target,.05f,0,1);
                break;
            case PanelSettings p:
                if(p.kind==DeviceKind.Button && Button("Mode · "+p.mode)) p.mode=(PushMode)(((int)p.mode+1)%5);
                p.initial=Number("Initial",p.initial,.1f,p.minimum,p.maximum);
                p.spring=Toggle("Spring",p.spring);
                break;
            case DoorSettings door:
                door.locked=Toggle("Locked",door.locked);
                door.open=Toggle("Initially open",door.open);
                break;
            case ConsoleSettings console:
                console.hideInstruments=Toggle("Hide instrument HUD",console.hideInstruments);
                GUILayout.Label("Panel binding");
                console.panelBinding=GUILayout.TextField(console.panelBinding??"",96);
                console.reach=Number("Reach · m",console.reach,.5f,1,10);
                break;
            case MonitorSettings screen:
                var kind=screen.kind==DeviceKind.CameraMonitor?DeviceKind.Camera:DeviceKind.Sonar;
                foreach(var other in ConstructionCore.AllDevices(draft))
                    if(other.kind==kind && Button((screen.source==other.id?"• ":"")+other.label)) screen.source=other.id;
                break;
        }
        Wiring(device);
    }

    void Wiring(DeviceSettings device)
    {
        GUILayout.Label("WIRING   /   Start with an output");
        foreach(var port in LogicPorts.List(device.kind,true))
            if(Button("From · "+port))
            {
                source=device;
                wire=new Wire{source=device.id,output=port};
            }
        if(wire!=null)
        {
            GUILayout.Label(source.label+" → "+wire.output);
            if(Button("Operation · "+wire.operation)) wire.operation=(Operation)(((int)wire.operation+1)%6);
            wire.multiplier=Number("Gain",wire.multiplier,.1f);
            if(source!=device)
            {
                bool compatible=false;
                var devices=ConstructionCore.AllDevices(draft).ToDictionary(s=>s.id);
                foreach(var port in LogicPorts.List(device.kind,false))
                {
                    wire.target=device.id;wire.input=port;
                    if(LogicPorts.Problem(wire,devices,draft.wires)!=null) continue;
                    compatible=true;
                    if(!Button("Connect → "+port)) continue;
                    draft.wires.Add(wire);wire=null;source=null;message="Connected.";break;
                }
                if(!compatible) GUILayout.Label("No compatible input. Change operation or target.");
            }
            if(Button("Cancel wire")){source=null;wire=null;}
        }
        foreach(var link in draft.wires)
            if((link.source==device.id || link.target==device.id) && Button($"Remove {link.output} → {link.input}"))
            {draft.wires.Remove(link);break;}
    }
}
