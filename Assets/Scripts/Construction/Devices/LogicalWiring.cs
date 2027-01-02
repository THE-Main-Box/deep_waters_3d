using System;
using System.Collections.Generic;
using UnityEngine;

public enum Operation { Set, Toggle, Pulse, Increment, Decrement, Rate }
public enum Combine { Last, Sum, Average, Minimum, Maximum, And, Or, Xor }
public enum Signal { Number, Boolean, Event, Vector2, Vector3 }
public enum Port { Value, Active, Pressed, CurrentPower, TargetPower, Ping, Open, CurrentFill, TargetFill,
    LiquidMass, Full, Empty, Filling, Emptying, Fill, Drain, Stop, FillRate, Yaw, Pitch, Roll, Reset, HasSignal, Rotation, RotateInput, State, Permit }

[Serializable]
public class Wire
{
    public string id=Guid.NewGuid().ToString("N"),source,target;
    public Port output,input;
    public bool enabled=true,invert,remap,limit,threshold;
    public Operation operation;
    public Combine combine;
    public float multiplier=1,offset,deadZone,cutoff=.5f;
    public Vector2 from=new(-1,1),to=new(-1,1),bounds=new(-1,1);

    public float Transform(float x)
    {
        if(LogicPorts.Type(output)==Signal.Boolean) return invert?1-x:x;
        if(Mathf.Abs(x)<=deadZone) x=0;
        if(remap) x=Mathf.LerpUnclamped(to.x,to.y,(x-from.x)/(from.y-from.x));
        x=(invert?-x:x)*multiplier+offset;
        if(limit) x=Mathf.Clamp(x,bounds.x,bounds.y);
        return threshold?(x>=cutoff?1:0):x;
    }
}

public static class LogicPorts
{
    public static Signal Type(Port port)=>port switch {
        Port.State or Port.Permit or Port.Active or Port.Open or Port.Full or Port.Empty or Port.Filling or Port.Emptying or Port.HasSignal=>Signal.Boolean,
        Port.Pressed or Port.Ping or Port.Fill or Port.Drain or Port.Stop or Port.Reset=>Signal.Event,
        Port.Rotation=>Signal.Vector3,Port.RotateInput=>Signal.Vector2,_=>Signal.Number};

    public static IEnumerable<Port> List(DeviceKind k,bool output)
    {
        yield return Port.Active;
        switch(k)
        {
            case DeviceKind.CommandInput:
                if(output){yield return Port.Value;yield return Port.Pressed;yield return Port.State;yield return Port.RotateInput;}
                break;
            case DeviceKind.Button: if(output) {yield return Port.Pressed;yield return Port.State;yield return Port.Value;}break;
            case DeviceKind.AnalogLever:case DeviceKind.BinaryLever: if(output) {yield return Port.Value;if(k==DeviceKind.BinaryLever) yield return Port.State;}break;
            case DeviceKind.Indicator: if(!output) yield return Port.Value;break;
            case DeviceKind.Thruster: yield return Port.TargetPower;if(output) yield return Port.CurrentPower;break;
            case DeviceKind.Sonar: if(!output) yield return Port.Ping;break;
            case DeviceKind.Door: yield return Port.Open;if(!output) yield return Port.Permit;break;
            case DeviceKind.Camera:
                yield return Port.Pitch;yield return Port.Yaw;yield return Port.Roll;
                yield return Port.Rotation;
                if(output) yield return Port.HasSignal;
                else {yield return Port.Reset;yield return Port.RotateInput;}
                break;
            case DeviceKind.Ballast:
                yield return Port.TargetFill;
                if(output)
                {
                    yield return Port.CurrentFill;yield return Port.LiquidMass;yield return Port.Full;
                    yield return Port.Empty;yield return Port.Filling;yield return Port.Emptying;
                }
                else {yield return Port.Fill;yield return Port.Drain;yield return Port.Stop;yield return Port.FillRate;}
                break;
        }
    }

    public static string Problem(Wire w,Dictionary<string,DeviceSettings> devices,List<Wire> all)
    {
        if(!devices.TryGetValue(w.source??"",out var a) || !devices.TryGetValue(w.target??"",out var b)) return "Missing endpoint";
        if(!System.Linq.Enumerable.Contains(List(a.kind,true),w.output) ||
           !System.Linq.Enumerable.Contains(List(b.kind,false),w.input)) return "Unsupported port";
        var x=Type(w.output);var y=Type(w.input);
        if(!float.IsFinite(w.multiplier) || !float.IsFinite(w.offset) || w.deadZone<0) return "Invalid transform";
        if(w.remap && w.from.x==w.from.y || w.limit && w.bounds.x>w.bounds.y) return "Invalid interval";
        if(w.threshold && x!=Signal.Number) return "Threshold requires number";
        if(w.threshold) x=Signal.Boolean;
        bool edge=x==Signal.Event || x==Signal.Boolean;
        bool ok=w.operation switch {
            Operation.Set=>x==y && y!=Signal.Event && (y==Signal.Boolean?w.combine==Combine.Last || (int)w.combine>=5:
                y==Signal.Number?(int)w.combine<=4:w.combine==Combine.Last),
            Operation.Toggle=>edge && y==Signal.Boolean,
            Operation.Pulse=>edge && y==Signal.Event,
            Operation.Rate=>x!=Signal.Event && (x==Signal.Number || edge) && y==Signal.Number,
            _=>edge && y==Signal.Number};
        if(y==Signal.Boolean && w.input==Port.Permit && w.operation!=Operation.Set) return "Permission requires Set";
        if(!ok) return "Incompatible types, operation or combination";
        var seen=new HashSet<string>();
        bool Reaches(string id)
        {
            if(id==w.source) return true;
            if(!seen.Add(id)) return false;
            foreach(var e in all) if(e.enabled && e.id!=w.id && e.source==id && Reaches(e.target)) return true;
            return false;
        }
        if(Reaches(w.target)) return "Feedback cycle";
        foreach(var e in all)
            if(e.enabled && e.id!=w.id && e.target==w.target && e.input==w.input &&
                e.operation==Operation.Set && w.operation==Operation.Set && e.combine!=w.combine)
                return "Use the same combination for this input";
        return null;
    }
}

/// <summary>Snapshot all sources before delivery. One fixed step of latency per hop.</summary>
public sealed class SignalGraph
{
    public sealed class Route
    {
        public Wire wire;
        public float raw,value;
        internal int previous;
        internal bool high;
    }
    public sealed class Input
    {
        public string target;
        public Port port;
        public readonly List<Route> routes=new();
        public float result;
        public Vector3 vector;
        public int pulses;
        public bool continuous,changed;
        public float initial;
        internal CaptureSettings camera;
    }
    public readonly List<Input> inputs=new();
    public readonly List<string> errors=new();
    public SignalGraph(IEnumerable<DeviceSettings> devices,List<Wire> wires)
    {
        var map=new Dictionary<string,DeviceSettings>();
        foreach(var s in devices)
            if(s==null || string.IsNullOrEmpty(s.id) || !map.TryAdd(s.id,s)) errors.Add("Invalid device ID "+s?.id);
        var ids=new HashSet<string>();
        foreach(var w in wires)
        {
            if(string.IsNullOrEmpty(w.id) || !ids.Add(w.id)){errors.Add("Invalid wire ID "+w.id);continue;}
            if(!w.enabled) continue;
            var problem=LogicPorts.Problem(w,map,wires);
            if(problem!=null){errors.Add(w.id+" "+problem);continue;}
            var input=inputs.Find(i=>i.target==w.target && i.port==w.input);
            if(input==null)
            {
                input=new Input{target=w.target,port=w.input};
                inputs.Add(input);
                var s=map[w.target];
                input.result=w.input switch {Port.Active=>s.active?1:0,Port.Open=>((DoorSettings)s).open?1:0,
                    Port.TargetFill=>((BallastSettings)s).target,Port.FillRate=>((BallastSettings)s).fillRate,
                    Port.Pitch=>((CaptureSettings)s).initial.x,Port.Yaw=>((CaptureSettings)s).initial.y,
                    Port.Roll=>((CaptureSettings)s).initial.z,_=>0};
                input.initial=input.result;
                input.camera=s as CaptureSettings;
            }
            input.routes.Add(new Route{wire=w});
            input.continuous|=w.operation==Operation.Set;
        }
    }

    public void SynchronizeEvents(Func<string,Port,Vector3> read)
    {
        foreach(var i in inputs)
        foreach(var r in i.routes)
            if(r.wire.output==Port.Pressed) r.previous=(int)read(r.wire.source,Port.Pressed).x;
    }

    public void Step(float dt,Func<string,Port,Vector3> read)
    {
        foreach(var i in inputs)
        {
            float before=i.result;
            int n=0;
            float sum=0,delta=0;
            int toggles=0;
            i.pulses=0;
            Combine mode=Combine.Last;
            foreach(var r in i.routes)
            {
                var w=r.wire;
                var v=read(w.source,w.output);
                r.raw=v.x;
                bool pulse=LogicPorts.Type(w.output)==Signal.Event;
                r.value=pulse?1:w.Transform(r.raw);
                int count=pulse?Math.Max(0,(int)r.raw-r.previous):r.value>0 && !r.high?1:0;
                r.previous=(int)r.raw;r.high=r.value>0;
                switch(w.operation)
                {
                    case Operation.Set:
                        mode=w.combine;
                        i.vector=v;
                        sum=n++==0?r.value:mode switch {
                            Combine.Minimum or Combine.And=>Mathf.Min(sum,r.value),
                            Combine.Maximum or Combine.Or=>Mathf.Max(sum,r.value),
                            Combine.Xor=>sum==r.value?0:1,Combine.Last=>r.value,_=>sum+r.value};
                        break;
                    case Operation.Toggle:toggles+=count;break;
                    case Operation.Pulse:i.pulses+=count;break;
                    case Operation.Rate: delta+=r.value*dt;break;
                    default:delta+=count*w.multiplier*(w.operation==Operation.Increment?1:-1);break;
                }
            }
            if(n>0) i.result=mode==Combine.Average?sum/n:sum;
            if(toggles%2==1) i.result=1-i.result;
            i.result+=delta;
            if(i.port==Port.TargetPower) i.result=Mathf.Clamp(i.result,-1,1);
            if(i.port==Port.TargetFill) i.result=Mathf.Clamp01(i.result);
            if(i.port==Port.FillRate) i.result=Mathf.Max(0,i.result);
            if(i.camera!=null && i.port is Port.Pitch or Port.Yaw or Port.Roll)
            {
                int axis=i.port==Port.Pitch?0:i.port==Port.Yaw?1:2;
                i.result=i.camera.Limit(Vector3.one*i.result)[axis];
            }
            i.changed=i.continuous || i.result!=before || i.pulses>0;
        }
    }
}
