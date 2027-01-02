using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class CommandConsoleComponent
{
    readonly Dictionary<ControllerGroup,InputAction> custom=new();
    ControllerGroup listening;
    StructureDeviceComponent instrument;
    bool bindings;
    string conflict;
    static string Preference(ControllerGroup g)=>"DeepWaters.input."+g.id;

    void Bind(ControllerGroup g)
    {
        if(custom.Remove(g,out var old)) old.Dispose();
        var path=PlayerPrefs.GetString(Preference(g),g.binding??"");
        InputAction action=null;
        if(!string.IsNullOrWhiteSpace(path))
        {
            action=new InputAction(type:InputActionType.Value,binding:path);
            action.Enable();
            custom[g]=action;
        }
        else if(!string.IsNullOrWhiteSpace(g.actionName))
            action=Operator.Actions.FindActionMap("Structure").FindAction(g.actionName);
        keys[g]=action;
        captions[g]=g.label+(action!=null?"   ["+action.GetBindingDisplayString()+"]":"");
    }
    void ClearInputs()
    {
        foreach(var a in custom.Values) a.Dispose();
        custom.Clear();listening=null;instrument=null;conflict=null;
    }
    void ReadCommands()
    {
        if(listening!=null)
        {
            if(Keyboard.current==null) return;
            foreach(var button in Keyboard.current.allKeys)
            {
                if(!button.wasPressedThisFrame) continue;
                if(observe.controls.Contains(button) || leave.controls.Contains(button) || panelAction!=null && panelAction.controls.Contains(button)) {conflict="Reserved";return;}
                foreach(var pair in keys)
                    if(pair.Key!=listening && pair.Value!=null && pair.Value.controls.Contains(button))
                    {conflict="Used by "+pair.Key.label;return;}
                PlayerPrefs.SetString(Preference(listening),"<Keyboard>/"+button.name);
                Bind(listening);listening=null;conflict=null;return;
            }
            return;
        }
        controller??=new CommandController(Owner);
        foreach(var g in Config.groups)
        {
            var key=keys.GetValueOrDefault(g);
            bool down=buttons.Contains(g);
            float level=throttle;
            Vector2 axis=default;
            if(key!=null)
            {
                switch(g.trigger)
                {
                    case TriggerMode.Press:down|=key.WasPressedThisFrame();break;
                    case TriggerMode.Released:down|=key.WasReleasedThisFrame();break;
                    case TriggerMode.Toggle:down|=controller.Held(g)^key.WasPressedThisFrame();break;
                    case TriggerMode.Axis:
                        if(key.activeControl?.valueType==typeof(float)) {level*=key.ReadValue<float>();down|=level!=0;}
                        break;
                    case TriggerMode.Vector:
                        if(key.activeControl?.valueType==typeof(Vector2)) {axis=key.ReadValue<Vector2>();down|=axis!=default;}
                        break;
                    default:down|=key.IsPressed();break;
                }
            }
            controller.Drive(g,Time.frameCount>entered && down,level,axis,Time.deltaTime);
        }
    }
    void BindingMenu()
    {
        bindings=GUILayout.Toggle(bindings,"Keyboard bindings");
        if(!bindings) {listening=null;return;}
        if(listening!=null) GUILayout.Label(conflict??"Press a key");
        foreach(var g in Config.groups)
        {
            GUILayout.BeginHorizontal();
            if(g.trigger!=TriggerMode.Vector && GUILayout.Button(captions[g]))
            {StopPower();listening=g;conflict=null;}
            if(GUILayout.Button("Default",GUILayout.Width(62)))
            {StopPower();PlayerPrefs.DeleteKey(Preference(g));Bind(g);listening=null;}
            GUILayout.EndHorizontal();
            foreach(var link in g.links) if(link.resolved) GUILayout.Label("   "+link.resolved.Settings.label+" · "+link.command);
        }
    }
    void Instrument()
    {
        if(!instrument || Screen.width<450 || Screen.height<210) return;
        GUILayout.BeginArea(new Rect(330,12,Screen.width-342,Screen.height-24),GUI.skin.box);
        GUILayout.BeginHorizontal();
        GUILayout.Label(instrument.Settings.label);
        bool close=GUILayout.Button("Close");
        GUILayout.EndHorizontal();
        Texture frame=null;
        if(instrument is StructureCameraComponent camera)
        {
            frame=camera.Read();
            var a=camera.Target;
            var c=(CaptureSettings)camera.Settings;
            if(!c.lockY) a.y=GUILayout.HorizontalSlider(a.y,c.minimum.y,c.maximum.y);
            if(!c.lockX) a.x=GUILayout.HorizontalSlider(a.x,c.minimum.x,c.maximum.x);
            if(!c.lockZ) a.z=GUILayout.HorizontalSlider(a.z,c.minimum.z,c.maximum.z);
            if(a!=camera.Target) camera.Aim(a);
            if(GUILayout.Button($"Reset   {camera.Current:F0}°")) camera.ResetAim();
        }
        if(instrument is StructureSonarComponent sonar)
        {
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("2D")) sonar.spatial=false;
            if(GUILayout.Button("3D")) sonar.spatial=true;
            sonar.relative=GUILayout.Toggle(sonar.relative,"Relative");
            if(GUILayout.Button("Center")) {sonar.orbit=new(35,0);sonar.distance=1.45f;}
            GUILayout.EndHorizontal();
            GUILayout.Label($"Range {sonar.Sensor.DisplayRange:F0} m   •   {sonar.Sensor.StoredPoints} echoes   •   {((EchoSettings)sonar.Settings).display.RangeRingInterval:F0} m / ring");
            sonar.orbit.y=GUILayout.HorizontalSlider(sonar.orbit.y,-180,180);
            sonar.orbit.x=GUILayout.HorizontalSlider(sonar.orbit.x,-89,89);
            sonar.distance=GUILayout.HorizontalSlider(sonar.distance,1.05f,4);
            frame=sonar.Read();
        }
        if(frame) GUI.DrawTexture(new Rect(5,155,Screen.width-352,Mathf.Max(1,Screen.height-190)),frame,ScaleMode.ScaleToFit);
        else GUILayout.Label("NO SIGNAL");
        GUILayout.EndArea();
        if(close) instrument=null;
    }
}
