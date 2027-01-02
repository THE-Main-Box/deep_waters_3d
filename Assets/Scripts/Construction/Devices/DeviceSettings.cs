using System;
using System.Collections.Generic;
using UnityEngine;

public enum DeviceKind { Thruster, Camera, CameraMonitor, Sonar, SonarMonitor, CommandConsole, Door, Button, BinaryLever, AnalogLever, Indicator, Ballast, CommandInput }
public enum DeviceCommand { Power, Ping, NextCamera, PreviousCamera, SelectCamera, Open, Close, Toggle, Activate, Deactivate, Fill, Drain, Stop, ResetAim, Rotate, Signal }

public enum TriggerMode { Held, Press, Released, Toggle, Axis, Vector }

/// <summary>Serialized on a fixed placement. Each installed capability has its own identity.</summary>
[Serializable]
public class DeviceSettings
{
    [HideInInspector] public string id=Guid.NewGuid().ToString("N");
    [HideInInspector] public DeviceKind kind;
    public string label;
    public bool active=true,broken;
    [Tooltip("Fixed mass in kg. Adds no displaced volume."),Min(0)] public float mass;

    public static DeviceSettings Create(DeviceKind kind)
    {
        DeviceSettings s=kind switch {
            DeviceKind.Thruster=>new ThrustSettings(),
            DeviceKind.Camera=>new CaptureSettings(),
            DeviceKind.Sonar=>new EchoSettings(),
            DeviceKind.CommandConsole=>new ConsoleSettings(),
            DeviceKind.Door=>new DoorSettings(),
            DeviceKind.Ballast=>new BallastSettings(),
            DeviceKind.CommandInput=>new DeviceSettings(),
            DeviceKind.Button or DeviceKind.BinaryLever or DeviceKind.AnalogLever or DeviceKind.Indicator=>new PanelSettings(),
            _=>new MonitorSettings()
        };
        s.kind=kind;s.label=kind.ToString();
        return s;
    }

    public static bool Exterior(DeviceKind k)=>k is DeviceKind.Camera or DeviceKind.Sonar or DeviceKind.Thruster;
    // A fixed function has one runtime identity. Only hull-space devices
    // require the exterior frame for physics or world sampling.
    public static Side MountSide(DeviceKind kind,Side requested)=>
        Exterior(kind) || requested==Side.Exterior ? Side.Exterior : Side.Interior;

    public static bool Supports(DeviceKind k,DeviceCommand c)=>c switch {
        DeviceCommand.Activate or DeviceCommand.Deactivate=>true,
        DeviceCommand.Power=>k==DeviceKind.Thruster,
        DeviceCommand.Fill or DeviceCommand.Drain or DeviceCommand.Stop=>k==DeviceKind.Ballast,
        DeviceCommand.ResetAim or DeviceCommand.Rotate=>k==DeviceKind.Camera,
        DeviceCommand.Signal=>k==DeviceKind.CommandInput,
        DeviceCommand.Ping=>k==DeviceKind.Sonar,
        DeviceCommand.Open or DeviceCommand.Close or DeviceCommand.Toggle=>k==DeviceKind.Door,
        _=>k==DeviceKind.CameraMonitor
    };
}

[Serializable] public sealed class ThrustSettings:DeviceSettings
{
    [Min(0),Tooltip("Newtons at unit power.")] public float maxForce=120000;
    [Tooltip("Positive force axis in device space.")] public Vector3 direction=Vector3.forward;
    public Vector3 applicationPoint;
    [Range(-1,0)] public float minPower=-1;
    [Range(0,1)] public float maxPower=1;
    [Min(0)] public float accelerationRate=2,decelerationRate=3;
}
[Serializable] public sealed class CaptureSettings:DeviceSettings
{
    [Range(10,155)] public float fieldOfView=70;
    public bool lockX=true,lockY=true,lockZ=true;
    public Vector3 minimum=new(-80,-150,-45),maximum=new(80,150,45),initial;
    [Min(0)] public float degreesPerSecond=60;
    public Vector3 Limit(Vector3 value)
    {
        for(int i=0;i<3;i++)
            value[i]=Mathf.Clamp((i==0?lockX:i==1?lockY:lockZ)?initial[i]:value[i],minimum[i],maximum[i]);
        return value;
    }
    [Min(.01f)] public float near=.05f,far=500;
    public Vector2Int resolution=new(512,288);
    [Range(1,60)] public float refreshRate=15;
    public LayerMask mask=~0;
}
[Serializable] public sealed class EchoSettings:DeviceSettings
{
    public SonarData detection=new();
    [HideInInspector] public string originPath,referencePath,targetPath;

    public static Transform Resolve(Transform model,string path) =>
        !model || string.IsNullOrEmpty(path)?null:path=="."?model:model.Find(path);
    public SonarClassifier classifier=new();
    public SonarRenderData display=new();
    public bool expanded;
    [Range(64,1024)] public int resolution=256;
}
[Serializable] public sealed class MonitorSettings:DeviceSettings
{
    [HideInInspector] public string source;
}
[Serializable] public sealed class DoorSettings:DeviceSettings
{
    public bool locked,open;
    [HideInInspector] public string anchor;
}
[Serializable] public abstract class GroupSettings:DeviceSettings
{
    [HideInInspector] public List<ControllerGroup> groups=new();
}
[Serializable] public sealed class ConsoleSettings:GroupSettings
{
    [Min(1)] public float reach=4;
    [Tooltip("Operate a physical panel while observing. Empty disables the extra binding.")]
    public string panelBinding="<Keyboard>/f";
    public bool hideInstruments;
}
[Serializable] public sealed class ControllerGroup : ISerializationCallbackReceiver
{
    public string id=Guid.NewGuid().ToString("N"),label="Group";
    public string actionName;
    // Only deserialize the old ordinal. Runtime commands have no direction vocabulary.
    [SerializeField,HideInInspector,UnityEngine.Serialization.FormerlySerializedAs("input")] int legacyInput;
    public void OnBeforeSerialize(){}
    public void OnAfterDeserialize()
    {
        if(legacyInput>0 && string.IsNullOrEmpty(actionName))
            actionName=legacyInput switch {
                1=>"Forward",2=>"Backward",3=>"Left",4=>"Right",5=>"Up",6=>"Down",
                7=>"YawLeft",8=>"YawRight",9=>"PitchUp",10=>"PitchDown",11=>"RollLeft",12=>"RollRight",_=>null};
        legacyInput=0;
    }
    public string binding;
    public TriggerMode trigger;
    public List<DeviceLink> links=new();
}
[Serializable] public sealed class DeviceLink
{
    public string target,source;
    public DeviceCommand command;
    public Port property=Port.TargetPower;
    public Operation operation;
    public float low,high=1;
    [NonSerialized] internal float accumulated;
    [Range(-1,1)] public float power=1;
    [NonSerialized] internal StructureDeviceComponent resolved;
}
