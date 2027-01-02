using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using B=InternalExternalStructureBlueprint;

public sealed partial class ConstructionWindow
{
    DeviceKind addition;
    string aiming;
    Vector3 testAngles;

    void EstimateGroup(ControllerGroup group,bool physical)
    {
        foreach(var node in draft.Nodes)
        {
            SubmarineComponent.Measure(draft,node,out float mass,out var moment,out _);
            var center=mass>0?moment/mass:default;
            Vector3 force=default,torque=default;
            foreach(var prop in node.Props)
            foreach(var s in prop.devices)
            {
                if(s is not ThrustSettings motor) continue;
                float power=0;
                foreach(var link in group.links)
                    if(link.target==motor.id && (physical?link.property==Port.TargetPower:link.command==DeviceCommand.Power)) power+=physical?link.high:link.power;
                if(power==0) continue;
                var f=prop.rotation*motor.direction.normalized*(motor.maxForce*Mathf.Clamp(power,motor.minPower,motor.maxPower));
                var at=prop.position+prop.rotation*Vector3.Scale(motor.applicationPoint,prop.scale);
                force+=f;torque+=Vector3.Cross(at-center,f);
                EditorGUILayout.LabelField($"{motor.label} × {power:F2}   {f:F0} N");
            }
            if(mass<=0) EditorGUILayout.HelpBox("No dry mass",MessageType.Warning);
            EditorGUILayout.HelpBox($"Exterior {Short(node.id)} · dry COM {center:F2} m\nEstimated {force:F0} N   {torque:F0} N·m",MessageType.Info);
        }
    }
    bool surfaceMount=true;
    static readonly string[] deviceSides={"Interior","Exterior"};
    Side deviceSide;

    void DeviceCatalog()
    {
        EditorGUILayout.LabelField("Devices",EditorStyles.boldLabel);
        var current=mode==Side.Both?deviceSide:mode;
        var chosen=(Side)GUILayout.Toolbar((int)current,deviceSides);
        if(chosen!=current)
        {
            Cancel();
            deviceSide=chosen;
            if(mode!=Side.Both){mode=chosen;Arrange();}
        }
        surfaceMount=EditorGUILayout.ToggleLeft("Snap device to panel",surfaceMount);
        foreach(var mount in ModelSet.Devices)
        {
            if(mount.displayName.IndexOf(filter,StringComparison.OrdinalIgnoreCase)<0) continue;
            var kind=Enum.Parse<DeviceKind>(mount.displayName);
            var side=DeviceSettings.MountSide(kind,chosen);
            if(!GUILayout.Button((propTool==mount.id?"● ":"")+mount.displayName+"   ·   "+side)) continue;
            bool clear=mount.id==propTool;
            Cancel();
            if(clear) continue;
            propTool=mount.id;target=side;deviceSide=side;
            if(mode!=Side.Both && mode!=side) {mode=side;Arrange();}
        }
    }

    FunctionForm form,defaults;
    string functionId;

    void ClearForms()
    {
        if(form) DestroyImmediate(form);
        if(defaults) DestroyImmediate(defaults);
    }

    void SettingsFields(B.Placement placement,int index)
    {
        var value=placement.devices[index];
        if(!form || !ReferenceEquals(form.settings,value))
        {
            ClearForms();
            form=FunctionForm.For(value);
            defaults=FunctionForm.For(PropConfiguration.Defaults(draft.models.Prop(placement.type),value));
        }
        using var current=new SerializedObject(form);
        using var baseline=new SerializedObject(defaults);
        var root=current.FindProperty("settings");
        int depth=root.depth;
        for(bool more=root.NextVisible(true);more && root.depth>depth;more=root.NextVisible(false))
        {
            var field=root.Copy();
            var initial=baseline.FindProperty(field.propertyPath);
            bool changed=initial!=null && !SerializedProperty.DataEquals(field,initial);
            if(value is EchoSettings && field.hasVisibleChildren && field.propertyType==SerializedPropertyType.Generic)
            {
                field.isExpanded=EditorGUILayout.Foldout(field.isExpanded,(changed?"● ":"")+field.displayName,true);
                if(field.isExpanded)
                {
                    EditorGUI.indentLevel++;
                    var child=field.Copy();
                    for(bool next=child.NextVisible(true);next && child.depth>field.depth;next=child.NextVisible(false))
                    {
                        string binding=child.name switch
                        {
                            "PingOrigin"=>"originPath","DirectionReference"=>"referencePath",
                            "TargetTransform"=>"targetPath",_=>null
                        };
                        if(binding==null) DrawSetting(current,baseline,child.Copy());
                        else DrawSensorReference(placement,current,baseline,child,binding);
                    }
                    EditorGUI.indentLevel--;
                }
            }
            else DrawSetting(current,baseline,field);
        }
        if(current.hasModifiedProperties)
        {
            Record(true);
            current.ApplyModifiedPropertiesWithoutUndo();
            placement.devices[index]=form.settings;
            bench=null;
            SceneView.RepaintAll();
        }
        if(GUILayout.Button("Reset function settings"))
        {
            Record(true);
            placement.devices[index]=PropConfiguration.Defaults(draft.models.Prop(placement.type),value);
            bench=null;
            GUIUtility.ExitGUI();
        }
    }

    void DrawSensorReference(B.Placement p,SerializedObject current,SerializedObject baseline,SerializedProperty field,string key)
    {
        var model=p.model.asset?p.model.asset:draft.models.Prop(p.type).prefab;
        var paths=new List<string>{""};
        if(model)
        foreach(var child in model.GetComponentsInChildren<Transform>(true))
        {
            var path=child==model.transform?".":AnimationUtility.CalculateTransformPath(child,model.transform);
            if(EchoSettings.Resolve(model.transform,path)==child) paths.Add(path);
        }
        var value=current.FindProperty("settings."+key);
        var initial=baseline.FindProperty(value.propertyPath);
        int index=paths.IndexOf(value.stringValue);
        paths[0]="Default";
        if(model) paths[1]="Prefab root";
        using(new EditorGUILayout.HorizontalScope())
        {
            int choice=EditorGUILayout.Popup(field.displayName,index,paths.ToArray());
            if(choice>=0 && choice!=index) value.stringValue=choice==0?"":choice==1?".":paths[choice];
            if(value.stringValue!=initial.stringValue && GUILayout.Button("↶",GUILayout.Width(26)))
                value.stringValue=initial.stringValue;
        }
        if(field.objectReferenceValue && GUILayout.Button("Clear external "+field.displayName)) field.objectReferenceValue=null;
    }

    static void DrawSetting(SerializedObject current,SerializedObject baseline,SerializedProperty field)
    {
        var initial=baseline.FindProperty(field.propertyPath);
        bool modified=initial!=null && !SerializedProperty.DataEquals(field,initial);
        using(new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.PropertyField(field,true);
            if(modified && GUILayout.Button(new GUIContent("↶","Restore default"),GUILayout.Width(26)))
                current.CopyFromSerializedProperty(initial);
        }
    }

    void DeviceInspector(B.Placement p)
    {
        if(p.side==Side.Both || draft.models.Prop(p.type).physical)
        {
            EditorGUILayout.HelpBox("Structural functions need a fixed prop on one side. Prefab components remain editable.",MessageType.Info);
            return;
        }
        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Devices   /   Node {active+1}   /   {p.side}",EditorStyles.boldLabel);
        if(p.devices.Count>0)
        {
            var names=p.devices.ConvertAll(d=>d==null?"Missing":d.kind+" · "+d.label);
            int choice=EditorGUILayout.Popup("Edit function",Math.Max(0,p.devices.FindIndex(d=>d?.id==functionId)),names.ToArray());
            functionId=p.devices[choice]?.id;
        }
        for(int i=0;i<p.devices.Count;i++)
        {
            var s=p.devices[i];
            if(s==null || s.id!=functionId) continue;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(s.kind+"   ·   "+Short(s.id),EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Wire from here")) StartWire(s,true);
            if(GUILayout.Button("Wire to here")) StartWire(s,false);
            EditorGUILayout.EndHorizontal();
            SettingsFields(p,i);
            if(s is ThrustSettings) EditorGUILayout.LabelField("Body • exterior "+Short(Node.id));
            if(s is CaptureSettings camera)
            {
                if(GUILayout.Button(aiming==s.id?"Reset preview":"Test articulation"))
                {aiming=aiming==s.id?null:s.id;testAngles=camera.initial;SceneView.RepaintAll();}
                if(aiming==s.id)
                {
                    EditorGUI.BeginChangeCheck();
                    testAngles=camera.Limit(EditorGUILayout.Vector3Field("Preview degrees",testAngles));
                    if(EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
                }
            }
            if(s is MonitorSettings screen)
            {
                var k=s.kind==DeviceKind.CameraMonitor?DeviceKind.Camera:DeviceKind.Sonar;
                screen.source=DevicePicker("Source",screen.source,k);
            }
            if(s is DoorSettings door)
            {
                var ids=new List<string>{null};
                var names=new List<string>{"Independent"};
                foreach(var a in Node.access)
                    if(a.portal && a.side==p.side && !Node.IsPoolAnchor(a))
                    {ids.Add(a.id);names.Add(AnchorLabel(Node,a));}
                int old=string.IsNullOrEmpty(door.anchor)?0:ids.IndexOf(door.anchor);
                if(old<0) EditorGUILayout.HelpBox("Missing portal",MessageType.Warning);
                int pick=EditorGUILayout.Popup("Portal",old,names.ToArray());
                if(pick>=0 && pick!=old){Record(true);door.anchor=ids[pick];}
            }
            if(s is GroupSettings controls && s.kind!=DeviceKind.Indicator) GroupInspector(controls);
            bool remove=GUILayout.Button("Remove function");
            EditorGUILayout.EndVertical();
            if(remove){Record(true);Forget(s.id);p.devices.RemoveAt(i);return;}
        }
        addition=(DeviceKind)EditorGUILayout.EnumPopup("Function",addition);
        bool allowed=DeviceSettings.MountSide(addition,p.side)==p.side;
        foreach(var s in p.devices)
            if(s!=null && (s.kind==addition || (s is MonitorSettings && addition is DeviceKind.CameraMonitor or DeviceKind.SonarMonitor))) allowed=false;
        using(new EditorGUI.DisabledScope(!allowed))
            if(GUILayout.Button("Add function to fixed prop")) {Record(true);p.devices.Add(DeviceSettings.Create(addition));functionId=p.devices[^1].id;}
    }

    string DevicePicker(string title,string id,DeviceKind? kind=null,bool record=true)
    {
        var ids=new List<string>{null};
        var labels=new List<string>{"Unassigned"};
        for(int i=0;i<draft.Nodes.Count;i++)
        foreach(var p in draft.Nodes[i].Props)
        foreach(var s in p.devices)
        {
            if(s==null || (kind.HasValue?s.kind!=kind:s.kind==DeviceKind.CommandConsole)) continue;
            ids.Add(s.id);labels.Add($"N{i+1} · {p.side} · {s.label} · {Short(s.id)}");
        }
        int old=string.IsNullOrEmpty(id)?0:ids.IndexOf(id);
        int choice=EditorGUILayout.Popup(title,old,labels.ToArray());
        if(choice!=old && choice>=0) {if(record) Record(true);return ids[choice];}
        if(old<=0) EditorGUILayout.HelpBox(old<0?"Missing device":"Select a device",MessageType.Warning);
        return id;
    }

    void GroupInspector(GroupSettings console)
    {
        EditorGUILayout.LabelField("Control groups",EditorStyles.boldLabel);
        foreach(var g in console.groups)
        {
            if(!Group(g.id,g.label)) continue;
            EditorGUI.BeginChangeCheck();
            var label=EditorGUILayout.TextField("Group",g.label);
            if(console is ConsoleSettings)
            {
            var input=EditorGUILayout.TextField("Structure action",g.actionName);
            var binding=EditorGUILayout.TextField(new GUIContent("Custom input","Input System path, e.g. <Keyboard>/f or <Gamepad>/rightStick"),g.binding);
            var trigger=(TriggerMode)EditorGUILayout.EnumPopup("Trigger",g.trigger);
            if(EditorGUI.EndChangeCheck()){Record(true);g.binding=binding;g.label=label;g.actionName=input;g.trigger=trigger;}
            }
            else if(EditorGUI.EndChangeCheck()) {Record(true);g.label=label;}
            foreach(var link in g.links)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                string next=DevicePicker("Device",link.target,null,false);
                void Assign(string id)
                {
                    Record(true);
                    link.target=id;
                    if(console is PanelSettings) DefaultProperty(console,link);
                }
                if(next!=link.target) Assign(next);
                if(GUILayout.Button("Pick target")) PickLink(console,g,link);
                for(int n=0;n<draft.Nodes.Count;n++)
                foreach(var prop in draft.Nodes[n].Props)
                foreach(var dev in prop.devices)
                {
                    if(dev==null || dev.id!=link.target) continue;
                    if(console is PanelSettings) PanelLink(console,dev,link);
                    else
                    {
                    var commands=new List<DeviceCommand>();
                    foreach(DeviceCommand command in Enum.GetValues(typeof(DeviceCommand)))
                        if(DeviceSettings.Supports(dev.kind,command) && (command!=DeviceCommand.Power || g.trigger is TriggerMode.Held or TriggerMode.Axis or TriggerMode.Toggle))
                            commands.Add(command);
                    int current=commands.IndexOf(link.command);
                    int selectedCommand=EditorGUILayout.Popup("Command",current,commands.ConvertAll(c=>c.ToString()).ToArray());
                    if(selectedCommand>=0 && current!=selectedCommand){Record(true);link.command=commands[selectedCommand];}
                    if(selectedCommand<0) EditorGUILayout.HelpBox("Select a supported command. Power requires Held, Axis or Toggle.",MessageType.Warning);
                    else if(link.command is DeviceCommand.Power or DeviceCommand.Signal)
                    {
                        var power=EditorGUILayout.Slider("Power",link.power,-1,1);
                        if(power!=link.power) {Record(true);link.power=power;}
                    }
                    else if(link.command==DeviceCommand.SelectCamera)
                        link.source=DevicePicker("Camera",link.source,DeviceKind.Camera);
                    }
                    if(GUILayout.Button("Locate "+dev.label))
                    {
                        SelectNode(n);SelectProp(prop);FocusNode(SceneView.lastActiveSceneView);GUIUtility.ExitGUI();
                    }
                }
                bool remove=GUILayout.Button("Remove link");
                EditorGUILayout.EndVertical();
                if(remove) {Record(true);g.links.Remove(link);break;}
            }
            if(GUILayout.Button("+ Device")) PickLink(console,g);
            if(Group("estimate"+g.id,"Estimate thrust")) EstimateGroup(g,console is PanelSettings);
            if(GUILayout.Button("Duplicate group"))
            {
                Record(true);
                var copy=JsonUtility.FromJson<ControllerGroup>(JsonUtility.ToJson(g));
                copy.id=Guid.NewGuid().ToString("N");copy.label+=" copy";
                console.groups.Add(copy);break;
            }
            if(GUILayout.Button("Delete group")) {Record(true);console.groups.Remove(g);break;}
        }
        if(GUILayout.Button("+ Control group"))
        {
            Record(true);
            var group=new ControllerGroup();
            console.groups.Add(group);expanded.Add(group.id);
        }
    }

    void DrawDevice(B.Placement prop)
    {
        var t=(prop.side==Side.Exterior?outside:inside).Prop(prop.id);
        if(!t) return;
        foreach(var s in prop.devices)
        {
            using var scope=new Handles.DrawingScope(Color.cyan,Matrix4x4.TRS(t.position,t.rotation,Vector3.one));
            if(s is ThrustSettings motor)
            {
                var at=Vector3.Scale(motor.applicationPoint,t.lossyScale);
                Handles.SphereHandleCap(0,at,Quaternion.identity,.09f,EventType.Repaint);
                if(motor.direction.sqrMagnitude<.00001f) continue;
                Handles.ArrowHandleCap(0,at,Quaternion.LookRotation(motor.direction),2,EventType.Repaint);
                if(motor.minPower<0) Handles.ArrowHandleCap(0,at,Quaternion.LookRotation(-motor.direction),1,EventType.Repaint);
            }
            if(s is CaptureSettings cam)
            {
                var mount=Handles.matrix;
                if(!cam.lockY) Handles.DrawWireArc(default,Vector3.up,Quaternion.AngleAxis(cam.minimum.y,Vector3.up)*Vector3.forward,cam.maximum.y-cam.minimum.y,.6f);
                if(!cam.lockX) Handles.DrawWireArc(default,Vector3.right,Quaternion.AngleAxis(cam.minimum.x,Vector3.right)*Vector3.forward,cam.maximum.x-cam.minimum.x,.5f);
                using var aim=new Handles.DrawingScope(mount*Matrix4x4.Rotate(Quaternion.Euler(cam.Limit(aiming==s.id?testAngles:cam.initial))));
                float h=Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f)*2;
                float w=h*cam.resolution.x/Mathf.Max(1,cam.resolution.y);
                Handles.DrawWireCube(Vector3.forward*2,new Vector3(w*2,h*2,0));
                for(int i=0;i<4;i++) Handles.DrawLine(Vector3.zero,new Vector3(i%2==0?w:-w,i<2?h:-h,2));
            }
            if(s is EchoSettings echo)
            {
                var d=echo.detection;
                Handles.DrawWireDisc(d.LocalOriginOffset,Vector3.up,d.Range);
                var axis=d.DirectionMode switch {
                    DirectionMode.LocalEulerAngles=>Quaternion.Euler(d.LocalEulerAngles)*Vector3.forward,
                    DirectionMode.WorldDirection=>t.InverseTransformDirection(d.WorldDirection),
                    DirectionMode.LocalDirection=>d.LocalDirection.normalized,_=>Vector3.forward};
                Handles.DrawLine(d.LocalOriginOffset,d.LocalOriginOffset+axis*d.Range);
            }
            if(s is MonitorSettings)
            {
                var size=Vector3.Scale(draft.models.Prop(prop.type).size,t.lossyScale);
                Handles.DrawWireCube(Vector3.back*size.z*.51f,new Vector3(size.x,size.y,0));
                Handles.ArrowHandleCap(0,Vector3.zero,Quaternion.Euler(0,180,0),.5f,EventType.Repaint);
            }
        }
    }
}
