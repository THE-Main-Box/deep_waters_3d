using UnityEngine;

public enum PushMode { Momentary, Toggle, Pulse, SetTrue, SetFalse }
[System.Serializable]
public sealed class PanelSettings:GroupSettings
{
    public PushMode mode;
    public float minimum,maximum=1,initial,neutral;
    [Min(0)] public float speed=1,step,deadZone,cooldown=.15f;
    public bool spring;
    public Vector3 axis=Vector3.right;
    public Vector2 angles=new(-35,35);
    public Color color=Color.cyan;
}

public sealed partial class PanelControl:StructureDeviceComponent,IInteractable
{
    PanelSettings C=>(PanelSettings)Settings;
    public float Value {get;private set;}
    public int Presses {get;private set;}
    public string InteractionPrompt=>Settings.label+" "+Value.ToString("0.##");
    PlayerInputReader actor;
    UnityEngine.InputSystem.InputAction consoleAction;
    public UnityEngine.Events.UnityEvent<float> onValueChanged=new();
    float next,direction=-1,position;
    Transform handle;
    bool Button=>Settings.kind==DeviceKind.Button;
    public override void ResolveReferences()
    {
        ResolveGroups();
        if(handle) return;
        position=Value=C.initial;
        SendGroups(false,0);
        handle=SignalIndicator.Make(transform,C.color);
        handle.localScale=Button?new(.1f,.1f,.04f):new(.035f,.14f,.04f);
    }
    public bool CanInteract(GameObject user)=>Operational && Time.time>=next;
    public void Interact(GameObject user)=>Press(user,null);
    internal void Press(GameObject user,UnityEngine.InputSystem.InputAction action)
    {
        if(!CanInteract(user)) return;
        actor=user.GetComponent<PlayerInputReader>();
        consoleAction=action;
        next=Time.time+C.cooldown;
        if(Button)
        {
            Presses++;
            Value=C.mode switch {PushMode.Toggle=>1-Value,PushMode.SetFalse or PushMode.Pulse=>0,_=>1};
        }
        else if(Settings.kind==DeviceKind.BinaryLever) Value=Value==C.maximum?C.minimum:C.maximum;
        else direction=position>=C.maximum?-1:position<=C.minimum?1:-direction;
        if(Button || Settings.kind==DeviceKind.BinaryLever)
        {
            SendGroups(Button,0);
            onValueChanged.Invoke(Value);
        }
    }
    void Update()
    {
        if(!handle) return;
        bool held=Operational && actor && (consoleAction==null?actor.InteractAction.IsPressed():
            actor.Observing && consoleAction.enabled && consoleAction.IsPressed()) && (actor.transform.position-transform.position).sqrMagnitude<16;
        if(!held){actor=null;consoleAction=null;}
        if(Button)
        {
            if(C.mode==PushMode.Momentary && !held && Time.time>=next && Value!=0){Value=0;onValueChanged.Invoke(0);}
            handle.localPosition=Vector3.back*(held || Time.time<next?.042f:.06f);
            return;
        }
        float previous=Value;
        if(Settings.kind==DeviceKind.BinaryLever && C.spring && !held) Value=C.neutral;
        if(Settings.kind==DeviceKind.AnalogLever)
        {
            float goal=held?(direction>0?C.maximum:C.minimum):C.spring?C.neutral:position;
            position=Mathf.MoveTowards(position,goal,C.speed*Time.deltaTime);
            Value=C.step>0?Mathf.Round(position/C.step)*C.step:position;
            Value=Mathf.Clamp(Mathf.Abs(Value-C.neutral)<C.deadZone?C.neutral:Value,C.minimum,C.maximum);
        }
        if(previous!=Value){SendGroups(false,0);onValueChanged.Invoke(Value);}
        handle.localRotation=Quaternion.AngleAxis(Mathf.Lerp(C.angles.x,C.angles.y,Mathf.InverseLerp(C.minimum,C.maximum,Value)),C.axis);
        handle.localPosition=Vector3.back*.09f+handle.localRotation*Vector3.up*.06f;
    }
}
