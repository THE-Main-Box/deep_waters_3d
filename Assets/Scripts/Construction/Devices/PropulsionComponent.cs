using System.Collections.Generic;
using UnityEngine;

/// <summary>Force at a local point. Standalone installations use the nearest parent body.</summary>
public sealed class PropulsionComponent:StructureDeviceComponent,IPowerControl
{
    [Tooltip("Used when this device is not installed by a blueprint.")]
    public ThrustSettings standalone=new(){kind=DeviceKind.Thruster};
    public ThrustSettings Config=>Settings as ThrustSettings ?? standalone;
    public float CurrentPower {get;private set;}
    public float TargetPower {get;private set;}
    readonly Dictionary<object,float> inputs=new();
    protected override void OnEnable()
    {
        if(Node==null) Settings=standalone;
        base.OnEnable();
    }
    protected override void OnDisable(){Stop();base.OnDisable();}
    void Stop(){inputs.Clear();CurrentPower=TargetPower=0;}

    /// <summary>Replace a single control contribution. Zero removes only this source.</summary>
    public void SetPower(object source,float power)
    {
        if(source==null) return;
        if(Settings==null || Settings.broken || !isActiveAndEnabled || !float.IsFinite(power) || power==0) inputs.Remove(source);
        else inputs[source]=Mathf.Clamp(power,-1,1);
        double sum=0;
        foreach(var value in inputs.Values) sum+=value;
        TargetPower=Mathf.Clamp((float)sum,Mathf.Clamp(Config.minPower,-1,0),Mathf.Clamp01(Config.maxPower));
    }
    void FixedUpdate()
    {
        // An enabled switch gates force without erasing independent throttle settings.
        if(Settings!=null && !Settings.active && !Settings.broken) {CurrentPower=0;return;}
        if(!Operational || !Body || Body.isKinematic) {Stop();return;}
        var c=Config;
        bool braking=CurrentPower*TargetPower<0 || Mathf.Abs(TargetPower)<Mathf.Abs(CurrentPower);
        float rate=Mathf.Max(0,braking?c.decelerationRate:c.accelerationRate);
        CurrentPower=Mathf.MoveTowards(CurrentPower,CurrentPower*TargetPower<0?0:TargetPower,rate*Time.fixedDeltaTime);
        if(CurrentPower==0 || !(c.maxForce>0) || !float.IsFinite(c.maxForce)) return;
        Body.AddForceAtPosition(transform.TransformDirection(c.direction.normalized)*(CurrentPower*c.maxForce),
            transform.TransformPoint(c.applicationPoint),ForceMode.Force);
    }
    void OnDrawGizmosSelected()
    {
        Vector3 p=transform.TransformPoint(Config.applicationPoint),d=transform.TransformDirection(Config.direction.normalized);
        Gizmos.color=Color.cyan;Gizmos.DrawSphere(p,.045f);Gizmos.DrawRay(p,d);
        if(Config.minPower<0){Gizmos.color=Color.yellow;Gizmos.DrawRay(p,-d*.5f);}
        if(Body) {Gizmos.color=Color.gray;Gizmos.DrawLine(p,Body.worldCenterOfMass);}
    }
}
