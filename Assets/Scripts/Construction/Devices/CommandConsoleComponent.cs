using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Routes local actions to the installed devices. Navigation uses the exterior pose.</summary>
public sealed partial class CommandConsoleComponent:StructureDeviceComponent,IInteractable
{
    public PlayerInputReader Operator {get;private set;}
    public string InteractionPrompt=>"Operate "+Settings.label;
    ConsoleSettings Config=>(ConsoleSettings)Settings;
    readonly List<StructureDeviceComponent> targets=new();
    readonly Dictionary<ControllerGroup,InputAction> keys=new();
    readonly HashSet<ControllerGroup> buttons=new();
    CommandController controller;
    InputAction leave,observe,panelAction;
    InteractionComponent interaction;
    CursorLockMode oldLock;
    bool oldVisible,engaged;
    Transform exterior,space;
    SpatialEntity entity;
    LiquidInteractionComponent liquid;
    int version;
    int entered;
    float throttle=1,nextRead;
    string telemetry,title,exitText;
    readonly Dictionary<ControllerGroup,string> captions=new();
    Vector2 scroll;

    public override void ResolveReferences()
    {
        StopPower();
        targets.Clear();
        exterior=Owner.ExteriorNode(Node);
        liquid=exterior.GetComponent<LiquidInteractionComponent>();
        foreach(var group in Config.groups)
        foreach(var link in group.links)
        {
            link.resolved=Owner.GetDeviceById(link.target);
            if(link.resolved && !targets.Contains(link.resolved)) targets.Add(link.resolved);
        }
        foreach(var d in Owner.GetDevices<StructureDeviceComponent>())
            if(d is BallastComponent or PropulsionComponent or StructureCameraComponent or StructureSonarComponent or StructureMonitorComponent && !targets.Contains(d))
                targets.Add(d);
        version=Owner.DeviceVersion;
    }

    public bool CanInteract(GameObject actor)=>Operational && !engaged && actor &&
        actor.TryGetComponent<PlayerInputReader>(out var reader) && reader.IsLocal && !reader.AtConsole &&
        !reader.PointerCaptured && reader.isActiveAndEnabled && InReach(actor.transform);
    bool InReach(Transform actor)=>(actor.position-transform.position).sqrMagnitude<=Config.reach*Config.reach;

    public void Interact(GameObject actor)
    {
        if(!CanInteract(actor)) return;
        ResolveReferences();
        Operator=actor.GetComponent<PlayerInputReader>();
        entity=actor.GetComponent<SpatialEntity>();
        space=entity?entity.space:null;
        if(actor.TryGetComponent<PhysicsGrabComponent>(out var grip)) grip.Release();
        oldVisible=Cursor.visible;oldLock=Cursor.lockState;
        Operator.ControlStructure(true);
        var map=Operator.Actions.FindActionMap("Structure",true);
        observe=map.FindAction("Observe",true);
        leave=map.FindAction("Leave",true);
        title=Settings.label+"   ·   Look ["+observe.GetBindingDisplayString()+"]";
        if(!string.IsNullOrWhiteSpace(Config.panelBinding) && actor.TryGetComponent(out interaction))
        {
            panelAction=new InputAction("Panel",InputActionType.Button,Config.panelBinding);
            panelAction.Enable();
            title+="  Panel ["+panelAction.GetBindingDisplayString()+"]";
        }
        exitText="Leave   ["+leave.GetBindingDisplayString()+"]";
        foreach(var group in Config.groups)
        {
            Bind(group);
        }
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        entered=Time.frameCount;engaged=true;
    }
    void StopPower()
    {
        controller?.Dispose();
        buttons.Clear();
    }
    /// <summary>Release only contributions owned by this console.</summary>
    public void Leave()
    {
        StopPower();
        if(!engaged) return;
        engaged=false;
        panelAction?.Dispose();
        panelAction=null;
        interaction=null;
        ClearInputs();keys.Clear();captions.Clear();
        if(Operator) Operator.ControlStructure(false);
        Operator=null;entity=null;
        Cursor.lockState=oldLock;Cursor.visible=oldVisible;
    }
    protected override void OnDisable(){Leave();base.OnDisable();}

    /// <summary>Power is continuously mixed. Discrete commands fire once on the rising edge.</summary>
    public void Drive(ControllerGroup group,bool pressed,float level=1)
    {
        if(!Operational || !Config.groups.Contains(group)) return;
        if(version!=Owner.DeviceVersion) ResolveReferences();
        controller??=new CommandController(Owner);
        controller.Drive(group,pressed,level);
    }
    void Update()
    {
        if(!engaged) return;
        if(!Operational || !Operator || !Operator.AtConsole || !InReach(Operator.transform) ||
            (entity && entity.space!=space) || leave.WasPressedThisFrame()) {Leave();return;}
        if(version!=Owner.DeviceVersion) ResolveReferences();
        if(Operator.Observing)
        {
            buttons.Clear();
            if(panelAction!=null && panelAction.WasPressedThisFrame() && interaction &&
                interaction.DetectTarget() is PanelControl panel) panel.Press(Operator.gameObject,panelAction);
        }
        var cursor=Operator.Observing?CursorLockMode.Locked:CursorLockMode.None;
        if(Cursor.lockState!=cursor){Cursor.lockState=cursor;Cursor.visible=!Operator.Observing;}
        ReadCommands();
        if(Time.unscaledTime<nextRead) return;
        nextRead=Time.unscaledTime+.2f;
        var p=exterior.position;
        var angles=exterior.eulerAngles;
        var v=Body?Body.linearVelocity:Vector3.zero;
        var water=liquid?liquid.CurrentRegion:null;
        string depth=water && water.HasSurface?Mathf.Max(0,water.SurfaceHeightAt(p)-p.y).ToString("F1")+" m":"—";
        telemetry=$"XYZ {p:F1}   Depth {depth}\nSpeed {v.magnitude:F1} m/s   Vertical {v.y:+0.0;-0.0;0} m/s\nHDG {angles.y:000}°   Pitch {-Mathf.DeltaAngle(0,angles.x):F0}°   Roll {Mathf.DeltaAngle(0,angles.z):F0}°";
    }

    void OnGUI()
    {
        if(!engaged || !Operator || Operator.Observing || Config.hideInstruments) return;
        Instrument();
        GUILayout.BeginArea(new Rect(10,12,Mathf.Min(315,Screen.width-20),Screen.height-24),GUI.skin.box);
        GUILayout.Label(title);
        GUILayout.Label(telemetry??"Connecting…");
        if(Body) GUILayout.Label($"Mass {Body.mass:F0} kg   •   Volume {(liquid?liquid.Volume:0):F1} m³");
        GUILayout.Label($"Power {throttle:P0}");
        throttle=GUILayout.HorizontalSlider(throttle,0,1);
        scroll=GUILayout.BeginScrollView(scroll);
        BindingMenu();
        foreach(var g in Config.groups)
        {
            string caption=(controller?.Held(g)==true?"● ":"")+captions[g];
            if(g.trigger is TriggerMode.Press or TriggerMode.Released)
            {
                if(GUILayout.Button(caption)) {Drive(g,true);Drive(g,false);}
            }
            else
            {
                bool down=GUILayout.RepeatButton(caption);
                if(Event.current.type==EventType.Repaint)
                {
                    if(down) buttons.Add(g);else buttons.Remove(g);
                }
            }
        }
        foreach(var device in targets)
        {
            if(!device) continue;
            GUILayout.BeginHorizontal();
            GUILayout.Label(device.Settings.label);
            if(!device.Operational) GUILayout.Label(device.Settings.broken?"FAULT":"OFF");
            else if(device is PropulsionComponent motor) GUILayout.Label($"{motor.TargetPower:P0} → {motor.CurrentPower:P0}");
            else if(device is BallastComponent tank)
            {
                var state=tank.Fill<tank.Config.target?"Filling":tank.Fill>tank.Config.target?"Draining":"Idle";
                GUILayout.Label($"{tank.Fill:P0} → {tank.Config.target:P0}  {tank.Mass:F0} kg · {state}");
            }
            else if(device is StructureCameraComponent && GUILayout.Button("View")) instrument=device;
            else if(device is StructureMonitorComponent monitor && device.Settings.kind==DeviceKind.CameraMonitor)
            {
                if(GUILayout.Button("◀")) monitor.Cycle(-1);
                if(GUILayout.Button("▶")) monitor.Cycle(1);
            }
            else if(device is StructureSonarComponent sensor)
            {
                if(GUILayout.Button("View")) instrument=device;
                if(GUILayout.Button(sensor.Sensor.IsPinging?"Scanning":"Ping")) sensor.Execute(DeviceCommand.Ping);
            }
            else if(device is StructureDoorComponent door) GUILayout.Label(door.Open?"Open":"Closed");
            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();
        if(GUILayout.Button(exitText)) Leave();
        GUILayout.EndArea();
    }
}
