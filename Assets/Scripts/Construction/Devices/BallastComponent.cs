using UnityEngine;

[System.Serializable]
public sealed class BallastSettings:DeviceSettings
{
    [Min(.001f)] public float capacity=1,density=1000;
    [Min(0)] public float fillRate=.1f,emptyRate=.1f;
    [Range(0,1)] public float initial,target;
    public Vector3 center;
}

public sealed class BallastComponent:StructureDeviceComponent
{
    StructuralHull hull;
    bool initialized;
    public BallastSettings Config=>(BallastSettings)Settings;
    public float Fill {get;private set;}
    public float Mass=>Config.density*Config.capacity*Fill;
    public Vector3 Center=>Prop.position+Prop.rotation*Vector3.Scale(Prop.scale,Config.center);
    public override void ResolveReferences()
    {
        if(!initialized) Fill=Mathf.Clamp01(Config.initial);
        initialized=true;
        if(hull) hull.tanks.Remove(this);
        hull=Body?Body.GetComponent<StructuralHull>():null;
        if(hull) hull.tanks.Add(this);
    }
    protected override void OnDisable(){if(hull) hull.tanks.Remove(this);base.OnDisable();}
    public override bool Execute(DeviceCommand command,string argument=null)
    {
        if(!Operational || command is not (DeviceCommand.Fill or DeviceCommand.Drain or DeviceCommand.Stop))
            return base.Execute(command,argument);
        Config.target=command==DeviceCommand.Stop?Fill:command==DeviceCommand.Fill?1:0;
        return true;
    }
    void FixedUpdate()
    {
        if(!Operational || Config.capacity<=0) return;
        float rate=Config.target>Fill?Config.fillRate:Config.emptyRate;
        Fill=Mathf.MoveTowards(Fill,Mathf.Clamp01(Config.target),Mathf.Max(0,rate)*Time.fixedDeltaTime/Config.capacity);
    }
}
