using UnityEngine;
using UnityEngine.UI;

/// <summary>World-space panel, facing local -Z. Sensor association is local to this structure.</summary>
public sealed class StructureMonitorComponent:StructureDeviceComponent,IInteractable
{
    public StructureDeviceComponent Source {get;private set;}
    string selection;
    int version;
    RawImage screen;
    Text caption;
    Camera observer;
    SpatialEntity viewer;
    float next;
    bool radar=>Settings.kind==DeviceKind.SonarMonitor;
    public override void ResolveReferences()
    {
        selection??=((MonitorSettings)Settings).source;
        Source=Owner.GetDeviceById(selection);
        version=Owner.DeviceVersion;
        if(screen) return;
        Vector3 size=Owner.Instance.models.Prop(Prop.type).size;
        var canvas=new GameObject("Display",typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode=RenderMode.WorldSpace;
        canvas.gameObject.layer=5;
        var t=(RectTransform)canvas.transform;
        t.SetParent(transform,false);
        t.localPosition=Vector3.back*(size.z*.5f+.006f);
        t.sizeDelta=new Vector2(size.x,size.y)*500;
        t.localScale=Vector3.one*.002f;
        screen=Panel<RawImage>(t);
        caption=Panel<Text>(t);
        caption.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        caption.fontSize=18;
        caption.alignment=TextAnchor.LowerCenter;
        caption.gameObject.AddComponent<Outline>();
        caption.text="NO SIGNAL";
    }
    static T Panel<T>(Transform parent) where T:Graphic
    {
        var element=new GameObject(typeof(T).Name,typeof(RectTransform)).AddComponent<T>();
        element.gameObject.layer=5;
        var r=element.rectTransform;
        r.SetParent(parent,false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
        r.offsetMin=r.offsetMax=Vector2.zero;
        element.raycastTarget=false;
        return element;
    }
    public bool Select(string id)
    {
        var d=Owner.GetDeviceById(id);
        if(!d || d.Settings.kind!=(radar?DeviceKind.Sonar:DeviceKind.Camera)) return false;
        Source=d;selection=id;next=0;
        return true;
    }
    public bool Cycle(int step)
    {
        if(radar) return false;
        StructureCameraComponent first=null,last=null,choice=null;
        foreach(var camera in Owner.GetDevices<StructureCameraComponent>())
        {
            if(!camera.Operational) continue;
            if(!first) first=camera;
            if(step<0 && camera==Source) choice=last;
            if(step>=0 && last==Source) choice=camera;
            last=camera;
        }
        if(!choice) choice=step<0?last:first;
        return choice && Select(choice.Id);
    }
    public override bool Execute(DeviceCommand command,string argument=null)
    {
        if(!Operational) return base.Execute(command,argument);
        return command switch {
            DeviceCommand.NextCamera=>Cycle(1),DeviceCommand.PreviousCamera=>Cycle(-1),
            DeviceCommand.SelectCamera=>Select(argument),_=>base.Execute(command,argument)
        };
    }
    public string InteractionPrompt=>radar?"Ping":"Next camera";
    public bool CanInteract(GameObject actor)=>Operational;
    public void Interact(GameObject actor)
    {
        if(!Operational) return;
        if(!radar) Cycle(1);
        else if(Source) Source.Execute(DeviceCommand.Ping);
    }
    protected override void OnDisable()
    {
        if(screen) {screen.texture=null;screen.color=Color.black;caption.text="OFF";}
        base.OnDisable();
    }
    readonly Plane[] planes=new Plane[6];
    void Update()
    {
        if(!screen || !Owner) return;
        if(version!=Owner.DeviceVersion) ResolveReferences();
        if(!observer || !observer.isActiveAndEnabled)
        {
            observer=Camera.main;
            viewer=observer?observer.GetComponentInParent<SpatialEntity>():null;
        }
        if(viewer && viewer.space!=(Prop.side==Side.Exterior?null:Owner.InteriorNode(Node))) return;
        if(!observer || (transform.position-observer.transform.position).sqrMagnitude>900 ||
            Vector3.Dot(observer.transform.position-transform.position,transform.forward)>0) return;
        GeometryUtility.CalculateFrustumPlanes(observer,planes);
        if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(transform.position,Vector3.one*transform.lossyScale.magnitude))) return;
        Texture tex=null;
        if(Operational && Source && Source.Operational)
        {
            if(Source is StructureCameraComponent c) tex=c.Read();
            if(Source is StructureSonarComponent s) tex=s.Read();
        }
        if(screen.texture!=tex) screen.texture=tex;
        screen.color=tex?Color.white:Color.black;
        if(Time.unscaledTime<next) return;
        next=Time.unscaledTime+.25f;
        caption.text=!Operational?"OFF":!tex?"NO SIGNAL":Source is StructureSonarComponent echo?
            $"{Source.Settings.label}   {echo.Sensor.DisplayRange:0} m   {(echo.Sensor.IsPinging?"PING":"READY")}   {echo.Sensor.StoredPoints}":Source.Settings.label;
    }
}
