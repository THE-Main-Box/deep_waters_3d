using UnityEngine;

/// <summary>Uses the existing exterior sensor, world-space memory and map renderer.</summary>
public sealed class StructureSonarComponent:StructureDeviceComponent
{
    public SonarComponent Sensor {get;private set;}
    SonarRenderer display;
    Texture frame;
    float next;
    public Vector2 orbit=new(35,0);
    public float distance=1.45f;
    public bool relative=true;
    public bool? spatial;
    public override void ResolveReferences()
    {
        if(!Sensor)
        {
            Sensor=gameObject.AddComponent<SonarComponent>();
            display=gameObject.AddComponent<SonarRenderer>();
        }
        var s=(EchoSettings)Settings;
        Sensor.SelfRoot=Owner.ExteriorNode(Node);
        var model=transform.childCount>0?transform.GetChild(0):null;
        // Bind only the sensor copy. Blueprint JSON must never capture scene references.
        var data=JsonUtility.FromJson<SonarData>(JsonUtility.ToJson(s.detection));
        if(!string.IsNullOrEmpty(s.originPath)) data.PingOrigin=EchoSettings.Resolve(model,s.originPath);
        if(!string.IsNullOrEmpty(s.referencePath)) data.DirectionReference=EchoSettings.Resolve(model,s.referencePath);
        if(!string.IsNullOrEmpty(s.targetPath)) data.TargetTransform=EchoSettings.Resolve(model,s.targetPath);
        Sensor.Data=data;
        Sensor.Classifier=s.classifier;
        display.Visual=s.display;
        Sensor.enabled=Operational;
    }
    void Update(){if(Sensor && Sensor.enabled!=Operational) Sensor.enabled=Operational;}
    protected override void OnDisable(){if(Sensor) Sensor.enabled=false;base.OnDisable();}
    public override bool Execute(DeviceCommand command,string argument=null)=>
        command==DeviceCommand.Ping ? Operational && Sensor && Sensor.Ping() : base.Execute(command,argument);
    public Texture Read()
    {
        if(!Operational || !display) return null;
        if(!frame || Time.unscaledTime>=next)
        {
            var s=(EchoSettings)Settings;
            var compact=s.display.CompactView;
            var expanded=s.display.ExpandedView;
            if(spatial.HasValue)
            {
                s.display.CompactView=MapViewMode.Radar;
                s.display.ExpandedView=MapViewMode.Spatial;
            }
            try {frame=display.Render(s.resolution,spatial??s.expanded,relative,orbit,distance);}
            finally {s.display.CompactView=compact;s.display.ExpandedView=expanded;}
            next=Time.unscaledTime+.05f;
        }
        return frame;
    }
}
