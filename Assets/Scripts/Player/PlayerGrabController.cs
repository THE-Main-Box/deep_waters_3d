using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Local input adapter and optional compact grip readout.</summary>
[DefaultExecutionOrder(-50),RequireComponent(typeof(PlayerInputReader),typeof(PhysicsGrabComponent))]
public sealed class PlayerGrabController : MonoBehaviour
{
    public bool showReticle=true,showHints=true;
    [Min(0)] public float sensitivity=.25f;
    [Tooltip("Com as mãos livres, permite agarrar também com Primary Use.")]
    public bool primaryWhenEmpty=true;
    ItemHolderComponent holder;
    InputAction activeGrab;
    PhysicsGrabComponent grip;
    PlayerInputReader input;
    float next;
    string hint;
    void Awake()
    {
        holder=GetComponent<ItemHolderComponent>();
        input=GetComponent<PlayerInputReader>();grip=GetComponent<PhysicsGrabComponent>();
        if(!grip.grabOrigin && GetComponentInChildren<Camera>() is Camera c) grip.grabOrigin=c.transform;
    }
    void OnDisable()
    {
        activeGrab=null;
        if(input) input.RotatingGrip=false;
        if(grip) grip.Release();
    }
    void Update()
    {
        if(input.AtConsole) return;
        bool primaryAvailable=primaryWhenEmpty && (!holder || !holder.HasItem);
        if(activeGrab!=null && (!activeGrab.IsPressed() || input.PointerCaptured ||
            (activeGrab==input.PrimaryAction && !primaryAvailable)))
        {
            grip.Release();
            activeGrab=null;
        }
        if(!input.PointerCaptured && !grip.IsGrabbing)
        {
            var action=primaryAvailable && input.PrimaryAction.WasPressedThisFrame()
                ? input.PrimaryAction : input.GrabAction;
            if(action.WasPressedThisFrame() && action.IsPressed() && grip.TryGrab()) activeGrab=action;
        }
        if(!grip.IsGrabbing) activeGrab=null;
        grip.SetRotationMode(input.ItemModifierHeld);
        input.RotatingGrip=grip.IsRotationMode;
        if(grip.IsGrabbing)
        {
            float scroll=input.DistanceAction.ReadValue<float>();
            if(scroll!=0) grip.AdjustHoldDistance(Mathf.Sign(scroll));
            grip.RotateGrabbedObject(input.PointerDelta*sensitivity);
        }
        if(Time.unscaledTime<next || (!showHints && !showReticle)) return;
        next=Time.unscaledTime+.12f;
        if(!grip.IsGrabbing) grip.Probe();
        var rb=grip.IsGrabbing?grip.GrabbedRigidbody:grip.Target;
        if(!showHints || !rb || input.PointerCaptured) {hint=null;return;}
        string key=(activeGrab ?? (primaryAvailable ? input.PrimaryAction : input.GrabAction)).GetBindingDisplayString();
        if(!grip.IsGrabbing) hint=$"{rb.name}  {rb.mass:0.#} kg    "+(grip.Blocked??key+" · Grab");
        else hint=$"{rb.name}   {grip.CurrentHoldDistance:0.0} m    Release {key}"+
            (grip.allowDistanceAdjustment?"    "+input.DistanceAction.GetBindingDisplayString()+" · Distance":"")+
            (grip.allowRotation?"    "+input.ItemModifierAction.GetBindingDisplayString()+" · Rotate":"");
    }
    void OnGUI()
    {
        if(input.AtConsole) return;
        if(Event.current.type!=EventType.Repaint || input.PointerCaptured) return;
        if(showReticle)
        {
            var old=GUI.color;
            GUI.color=grip.IsGrabbing?Color.cyan:grip.CanGrab?Color.green:grip.HasTarget?Color.yellow:Color.white;
            GUI.DrawTexture(new Rect(Screen.width/2-2,Screen.height/2-2,4,4),Texture2D.whiteTexture);
            GUI.color=old;
        }
        if(showHints && !string.IsNullOrEmpty(hint))
            GUI.Box(new Rect(Screen.width/2-265,Screen.height/2-65,530,25),hint);
    }
}
