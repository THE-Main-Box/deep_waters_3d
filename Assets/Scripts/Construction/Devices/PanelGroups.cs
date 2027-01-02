using System.Collections.Generic;
using UnityEngine;

public sealed partial class PanelControl
{
    bool rates,online;

    public static IEnumerable<Port> Properties(DeviceKind control,DeviceKind target)
    {
        foreach(var p in LogicPorts.List(target,false))
        {
            var type=LogicPorts.Type(p);
            if(type==Signal.Number || type==Signal.Boolean && control!=DeviceKind.AnalogLever ||
               type==Signal.Event && control==DeviceKind.Button) yield return p;
        }
    }

    public static bool Compatible(DeviceKind sender,DeviceKind target,DeviceLink link)
    {
        if(!float.IsFinite(link.low) || !float.IsFinite(link.high)) return false;
        foreach(var p in Properties(sender,target))
        {
            if(p!=link.property) continue;
            return LogicPorts.Type(p) switch {
                Signal.Event=>link.operation==Operation.Pulse,
                Signal.Boolean=>link.operation==Operation.Set || sender==DeviceKind.Button && link.operation==Operation.Toggle,
                _=>link.operation==Operation.Set || sender==DeviceKind.AnalogLever && link.operation==Operation.Rate
            };
        }
        return false;
    }

    void ResolveGroups()
    {
        rates=false;
        foreach(var group in C.groups)
        foreach(var link in group.links)
        {
            var target=Owner.GetDeviceById(link.target);
            if(target && !Compatible(C.kind,target.Settings.kind,link)) target=null;
            if(link.resolved!=target && link.resolved is PropulsionComponent old && old) old.SetPower(link,0);
            link.resolved=target;
            rates|=link.operation==Operation.Rate;
        }
        if(handle) SendGroups(false,0);
    }

    protected override void OnDisable()
    {
        if(Settings is PanelSettings) ReleaseGroups();
        base.OnDisable();
    }
    void ReleaseGroups()
    {
        online=false;
        foreach(var group in C.groups)
        foreach(var link in group.links)
            if(link.resolved is PropulsionComponent motor && motor) motor.SetPower(link,0);
    }
    void FixedUpdate()
    {
        if(!Operational) {if(online) ReleaseGroups();return;}
        if(!online) SendGroups(false,0);
        if(rates) SendGroups(false,Time.fixedDeltaTime);
    }

    // Buttons commit once per press. Absolute levers write only on movement.
    void SendGroups(bool pressed,float dt)
    {
        if(!Operational) return;
        online=true;
        if(Button && !pressed) return;
        float fraction=Mathf.InverseLerp(C.minimum,C.maximum,Value);
        foreach(var group in C.groups)
        foreach(var link in group.links)
        {
            var target=link.resolved;
            if(!target || target.Settings.broken) continue;
            var port=link.property;
            float value=Button?link.high:Mathf.Lerp(link.low,link.high,fraction);
            if(link.operation==Operation.Rate)
            {
                if(dt<=0 || Value==C.neutral) continue;
                float next=link.accumulated+value*dt;
                if(target is PropulsionComponent motor) next=Mathf.Clamp(next,motor.Config.minPower,motor.Config.maxPower);
                if(port==Port.TargetFill) next=Mathf.Clamp01(next);
                link.accumulated=value=next;
            }
            else if(dt>0) continue;
            if(port==Port.Active || port==Port.Open || port==Port.Permit)
            {
                var door=target as StructureDoorComponent;
                if(port!=Port.Active && !door) continue;
                bool current=port==Port.Active?target.Settings.active:port==Port.Open?door.Open:door.Permitted;
                bool state=link.operation==Operation.Toggle?!current:value>=.5f;
                if(port==Port.Permit) door.Permitted=state;
                else if(state!=current) target.Execute(port==Port.Active?
                    (state?DeviceCommand.Activate:DeviceCommand.Deactivate):(state?DeviceCommand.Open:DeviceCommand.Close));
                continue;
            }
            DeviceBus.Deliver(target,link,port,value,default,1,dt);
        }
    }
}
