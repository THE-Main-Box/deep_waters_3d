using UnityEngine;
using B=InternalExternalStructureBlueprint;

public interface IStructureControl
{
    bool Operational {get;}
    bool Supports(DeviceCommand command);
    bool Execute(DeviceCommand command,string argument=null);
}

/// <summary>Each source may replace or withdraw its contribution without stopping other sources.</summary>
public interface IPowerControl:IStructureControl
{
    void SetPower(object source,float power);
}

/// <summary>Mounted once, on the owning prop. References never cross structure registries.</summary>
public abstract class StructureDeviceComponent:MonoBehaviour,IStructureControl
{
    public StructureComponent Owner {get;private set;}
    public B.Node Node {get;private set;}
    public B.Placement Prop {get;private set;}
    public Rigidbody Body {get;private set;}
    public DeviceSettings Settings {get;protected set;}
    public string Id=>Settings.id;
    public bool Operational=>isActiveAndEnabled && Settings!=null && Settings.active && !Settings.broken &&
        (Node==null || (Owner && Owner.isActiveAndEnabled && Owner.GetDeviceById(Id)==this));

    internal void Attach(StructureComponent owner,B.Node node,B.Placement prop,DeviceSettings settings)
    {
        Owner=owner;Node=node;Prop=prop;Settings=settings;
        Body=owner.ExteriorNode(node).GetComponent<Rigidbody>();
        if(isActiveAndEnabled) owner.RegisterDevice(this);
    }
    protected virtual void OnEnable()
    {
        if(Owner) Owner.RegisterDevice(this);
        else Body=GetComponentInParent<Rigidbody>();
    }
    protected virtual void OnDisable()
    {
        if(Owner) Owner.UnregisterDevice(this);
    }
    public virtual void ResolveReferences() {}
    public bool Supports(DeviceCommand command)=>Settings!=null && DeviceSettings.Supports(Settings.kind,command);

    /// <summary>Discrete commands only. Continuous power uses a contribution key.</summary>
    public virtual bool Execute(DeviceCommand command,string argument=null)
    {
        if(Settings==null || Settings.broken || !isActiveAndEnabled) return false;
        if(command==DeviceCommand.Activate) Settings.active=true;
        else if(command==DeviceCommand.Deactivate) Settings.active=false;
        else return false;
        return true;
    }

    internal static StructureDeviceComponent Install(GameObject go,DeviceKind kind)=>kind switch {
        DeviceKind.Thruster=>go.AddComponent<PropulsionComponent>(),
        DeviceKind.Camera=>go.AddComponent<StructureCameraComponent>(),
        DeviceKind.Sonar=>go.AddComponent<StructureSonarComponent>(),
        DeviceKind.CommandConsole=>go.AddComponent<CommandConsoleComponent>(),
        DeviceKind.Door=>go.AddComponent<StructureDoorComponent>(),
        DeviceKind.CommandInput=>go.AddComponent<CommandInput>(),
        DeviceKind.Ballast=>go.AddComponent<BallastComponent>(),
        DeviceKind.Button or DeviceKind.AnalogLever or DeviceKind.BinaryLever=>go.AddComponent<PanelControl>(),
        DeviceKind.Indicator=>go.AddComponent<SignalIndicator>(),
        _=>go.AddComponent<StructureMonitorComponent>()
    };
}
