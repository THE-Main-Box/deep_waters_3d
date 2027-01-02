using UnityEngine;
using System;
using System.Linq;

internal sealed class DeviceBus
{
    readonly StructureComponent owner;
    internal readonly SignalGraph graph;
    readonly Func<string,Port,Vector3> read;
    public DeviceBus(StructureComponent owner)
    {
        this.owner=owner;
        graph=new SignalGraph(owner.GetDevices<StructureDeviceComponent>().Select(d=>d.Settings),owner.Instance.wires);
        read=Read;
        graph.SynchronizeEvents(read);
    }
    Vector3 Read(string id,Port p)
    {
        var d=owner.GetDeviceById(id);
        if(d is CommandInput source) return source.Read(p);
        if(d is PanelControl button && p==Port.Pressed) return Vector3.right*button.Presses;
        if(!d || !d.Operational) return default;
        if(p==Port.Active) return Vector3.right;
        if(d is StructureCameraComponent cam && p==Port.Rotation) return cam.Current;
        float value=d switch {
            PanelControl control=>p==Port.State?(control.Value>0?1:0):control.Value,
            PropulsionComponent motor=>p==Port.TargetPower?motor.TargetPower:motor.CurrentPower,
            StructureDoorComponent door=>door.Open?1:0,
            StructureCameraComponent camera=>p==Port.HasSignal?(camera.HasSignal?1:0):camera.Current[Axis(p)],
            BallastComponent t=>p switch {Port.CurrentFill=>t.Fill,Port.TargetFill=>t.Config.target,
                Port.LiquidMass=>t.Mass,Port.Full=>t.Fill>=1?1:0,Port.Empty=>t.Fill<=0?1:0,
                Port.Filling=>t.Fill<t.Config.target?1:0,_=>t.Fill>t.Config.target?1:0},
            _=>0};
        return Vector3.right*value;
    }
    static int Axis(Port p)=>p==Port.Pitch?0:p==Port.Yaw?1:2;
    public void Disconnect()
    {
        foreach(var i in graph.inputs)
        {
            var d=owner.GetDeviceById(i.target);
            if(!d) continue;
            if(d is PropulsionComponent motor) motor.SetPower(i,0);
            if(!i.continuous) continue;
            if(i.port==Port.Permit && d is StructureDoorComponent door) door.Permitted=true;
            if(i.port==Port.Active) d.Settings.active=i.initial>0;
            if(i.port==Port.Value && d is SignalIndicator bar) bar.Value=((PanelSettings)d.Settings).initial;
            if(i.port==Port.TargetFill && d is BallastComponent tank) tank.Config.target=i.initial;
            if(i.port==Port.FillRate && d is BallastComponent pump) pump.Config.fillRate=i.initial;
        }
    }
    public void Tick(float dt)
    {
        // Toggle the actual device state, including changes made by other command sources.
        foreach(var i in graph.inputs)
        {
            if(i.continuous) continue;
            var d=owner.GetDeviceById(i.target);
            if(i.port==Port.Open && d is StructureDoorComponent door) i.result=door.Open?1:0;
            if(i.port==Port.Active && d) i.result=d.Settings.active?1:0;
            if(i.port==Port.TargetFill && d is BallastComponent tank) i.result=tank.Config.target;
        }
        graph.Step(dt,read);
        foreach(var input in graph.inputs)
        {
            if(input.port==Port.Permit && owner.GetDeviceById(input.target) is StructureDoorComponent gate)
                gate.Permitted=input.result>0;
            if(input.port==Port.Active && input.changed)
                owner.GetDeviceById(input.target)?.Execute(input.result>0?DeviceCommand.Activate:DeviceCommand.Deactivate);
        }
        foreach(var i in graph.inputs)
        {
            if(!i.changed) continue;
            var d=owner.GetDeviceById(i.target);
            if(!d) continue;
            var p=i.port;
            float x=i.result;
            if(p is Port.Active or Port.Permit) continue;
            Deliver(d,i,p,x,i.vector,i.pulses,dt);
        }
    }

    internal static void Deliver(StructureDeviceComponent d,object key,Port p,float x,Vector3 vector,int pulses,float dt)
    {
        if(!d.Operational && d is not PropulsionComponent) return;
        switch(d)
        {
            case PropulsionComponent motor:motor.SetPower(key,x);break;
            case SignalIndicator indicator:indicator.Value=x;break;
            case StructureDoorComponent door:
                if(door.Open!=(x>0)) door.Execute(x>0?DeviceCommand.Open:DeviceCommand.Close);
                break;
            case StructureSonarComponent sonar:
                for(int j=0;j<pulses;j++) sonar.Execute(DeviceCommand.Ping);
                break;
            case BallastComponent tank:
                if(p==Port.FillRate) tank.Config.fillRate=Mathf.Max(0,x);
                else tank.Config.target=p switch {Port.Fill=>1,Port.Drain=>0,Port.Stop=>tank.Fill,_=>x};
                break;
            case StructureCameraComponent camera:
                if(p==Port.Reset) camera.ResetAim();
                else if(p==Port.RotateInput) camera.Rotate(vector,dt);
                else if(p==Port.Rotation) camera.Aim(vector);
                else {var target=camera.Target;target[Axis(p)]=x;camera.Aim(target);}
                break;
        }
    }
}
