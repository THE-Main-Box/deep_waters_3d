using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>One offscreen camera per requested feed. Monitors share the same frame.</summary>
public sealed class StructureCameraComponent:StructureDeviceComponent
{
    Camera view;
    public Vector3 Current {get;private set;}
    public Vector3 Target {get;private set;}
    public bool HasSignal=>Operational && image;
    bool initialized;
    CaptureSettings Config=>(CaptureSettings)Settings;
    public override void ResolveReferences()
    {
        if(initialized) return;
        initialized=true;
        Current=Target=Config.Limit(Config.initial);
    }
    public void Aim(Vector3 target)=>Target=Config.Limit(target);
    public void ResetAim()=>Aim(Config.initial);
    public override bool Execute(DeviceCommand command,string argument=null)
    {
        if(!Operational || command!=DeviceCommand.ResetAim) return base.Execute(command,argument);
        ResetAim();return true;
    }
    public void Rotate(Vector2 input,float dt)=>Aim(Target+new Vector3(-input.y,input.x,0)*(Config.degreesPerSecond*dt));
    void FixedUpdate()
    {
        if(Operational) Current=Vector3.MoveTowards(Current,Target,Config.degreesPerSecond*Time.fixedDeltaTime);
    }
    RenderTexture image;
    int request=-100;
    float next;
    public int Frames {get;private set;}

    /// <summary>Request capture from a visible monitor or console.</summary>
    public Texture Read()
    {
        if(!Operational) return null;
        request=Time.frameCount;
        return image;
    }

    void LateUpdate()
    {
        if(!Operational || Time.frameCount-request>2)
        {
            if(image) Release();
            return;
        }
        if(Time.unscaledTime<next) return;
        var s=(CaptureSettings)Settings;
        next=Time.unscaledTime+1f/Mathf.Clamp(s.refreshRate,1,60);
        if(!view)
        {
            var child=new GameObject("External view");
            child.transform.SetParent(transform,false);
            view=child.AddComponent<Camera>();
            view.enabled=false;
            view.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            child.AddComponent<LiquidCamera>().ExteriorFeed=true;
        }
        int w=Mathf.Clamp(s.resolution.x,64,2048),h=Mathf.Clamp(s.resolution.y,64,2048);
        if(!image || image.width!=w || image.height!=h)
        {
            Release();
            image=new RenderTexture(w,h,24){name=Settings.label};
            view.targetTexture=image;
        }
        view.fieldOfView=Mathf.Clamp(s.fieldOfView,10,155);
        view.nearClipPlane=Mathf.Max(.01f,s.near);
        view.farClipPlane=Mathf.Max(view.nearClipPlane+.1f,s.far);
        view.aspect=(float)w/h;
        view.cullingMask=s.mask & ~(1<<5); // UI, including all monitor canvases
        view.transform.localRotation=Quaternion.Euler(Current);
        view.Render();
        Frames++;
    }
    void Release()
    {
        if(view) view.targetTexture=null;
        if(image){image.Release();Destroy(image);image=null;}
    }
    void OnDestroy(){if(view) Destroy(view.gameObject);}
    protected override void OnDisable(){Release();base.OnDisable();}
}
