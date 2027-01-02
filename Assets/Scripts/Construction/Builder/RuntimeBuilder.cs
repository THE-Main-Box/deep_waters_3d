using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using B=InternalExternalStructureBlueprint;

/// <summary>Modal sandbox workspace. Only Deploy replaces the current actors.</summary>
[DisallowMultipleComponent,RequireComponent(typeof(PlayerSpawnPoint),typeof(StructureSpawnPoint))]
public sealed partial class RuntimeBuilder : MonoBehaviour
{
    public PlayerSpawnPoint pilot;
    public StructureSpawnPoint dock;
    public B builderTemplate;
    WorldRun run;
    PlayerInputReader player;
    B draft,template;
    B.Node Node=>draft.Nodes[node];
    B.Part part,copyModule;
    B.Placement prop;
    string module,equipment;
    int floor,node,turns;
    float height,snap=.1f,zoom=44;
    Vector2 pan,catalogScroll,detailScroll;
    bool moving,stationary,inside;
    Vector3 feet;
    Side side;
    float timeScale;
    bool visible;
    CursorLockMode cursor;
    string message="",slot="Design";
    readonly List<Vector3Int> footprint=new();
    readonly List<ModelSet.PropType> catalog=new();
    public B Draft=>draft;
    public bool IsOpen {get;private set;}

    void OnEnable()
    {
        if(!pilot) pilot=GetComponent<PlayerSpawnPoint>();
        if(!dock) dock=GetComponent<StructureSpawnPoint>();
        run=GetComponent<WorldRun>();
        run.Stopping+=Close;
    }
    void OnDisable(){run.Stopping-=Close;Close();}

    /// <summary>Replace only the selected pair after both candidates validate.</summary>
    public string Deploy(B draft,bool stationary,bool inside,Vector3 feet)
    {
        if(!pilot.Player || !pilot.Player.IsLocal || pilot.Player.AtConsole) return "Leave the console first.";
        if(pilot.cabinSource!=dock || !dock.isActiveAndEnabled) return "Check the pilot cabin source.";
        foreach(var other in run.GetComponents<PlayerSpawnPoint>())
            if(other!=pilot && other.Actor) return "Deploy requires an individual test. Stop the other player first.";
        var problem=ConstructionCore.Validate(draft).Find(x=>!x.StartsWith("Warning"));
        if(problem!=null) return problem;
        var data=draft.Copy();
        StructureComponent next=null;
        PlayerIdentity actor;
        try
        {
            next=dock.Build(data,stationary,pilot.Player.transform);
            actor=pilot.Create(next,inside,feet);
        }
        catch(Exception ex)
        {
            StructureSpawnPoint.Retire(next);
            Destroy(data);
            return ex.Message;
        }
        dock.Commit(next,data,stationary);
        pilot.Commit(actor,inside,feet);
        return null;
    }
    void OnDestroy(){if(draft) Destroy(draft);}
    void Update()
    {
        var k=Keyboard.current;
        if(!run.isActiveAndEnabled || !pilot.Player || !pilot.Player.IsLocal){Close();return;}
        if(k==null) return;
        if(k.bKey.wasPressedThisFrame && (!IsOpen || GUIUtility.keyboardControl==0))
        {
            if(IsOpen) Close();else Open();
            return;
        }
        if(!IsOpen) return;
        if(k.escapeKey.wasPressedThisFrame){Close();return;}
        if(GUIUtility.keyboardControl!=0) return;
        if(k.rKey.wasPressedThisFrame) Rotate();
        if(k.deleteKey.wasPressedThisFrame) Delete();
        if(k.mKey.wasPressedThisFrame && (part!=null || prop!=null)){moving=true;copyProp=false;}
        if(k.dKey.wasPressedThisFrame && k.ctrlKey.isPressed) Duplicate();
    }

    public void Open()
    {
        if(IsOpen || !pilot.Player || !pilot.Player.IsLocal || pilot.Player.AtConsole || pilot.Player.PointerCaptured) return;
        foreach(var other in run.GetComponents<PlayerSpawnPoint>())
            if(other!=pilot && other.Actor){Debug.LogWarning("Builder pauses the world. Use an individual test.",this);return;}
        var source=dock.Source?dock.Source:builderTemplate;
        if(!source || !source.models){Debug.LogWarning("Assign a builder template or submarine.",this);return;}
        if(!draft || template!=source)
        {
            template=source;
            Load(source.Copy());
            stationary=dock.staticStructure;
            inside=pilot.startInside;
            feet=pilot.cabinPosition;
        }
        player=pilot.Player;
        if(player.TryGetComponent<PhysicsGrabComponent>(out var grip)) grip.Release();
        player.Actions.Disable();
        player.PointerCaptured=true;
        timeScale=Time.timeScale;
        Time.timeScale=0;
        cursor=Cursor.lockState;
        visible=Cursor.visible;
        Cursor.lockState=CursorLockMode.None;
        Cursor.visible=true;
        IsOpen=true;
    }

    public void Close()
    {
        if(!IsOpen) return;
        IsOpen=false;
        Time.timeScale=timeScale;
        Cursor.lockState=cursor;
        Cursor.visible=visible;
        if(player)
        {
            player.PointerCaptured=false;
            if(player.isActiveAndEnabled) player.ControlStructure(false);
        }
        player=null;
    }

    void Load(B next)
    {
        if(draft) Destroy(draft);
        draft=next;
        wire=null;source=null;
        if(draft.Nodes.Count==0) draft.AddNode();
        node=floor=0;
        catalog.Clear();
        catalog.AddRange(draft.models.props);
        catalog.AddRange(ModelSet.Devices.Where(d=>!catalog.Any(p=>p.id==d.id)));
        pan=Vector2.zero;
        ResetSelection();
        message="Choose a module or prop. Right-click cancels placement.";
    }

    void ResetSelection()
    {
        copyModule=null;part=null;prop=null;moving=copyProp=false;module=equipment=null;
        turns=function=0;
        detailScroll=default;
    }

    void File(string action)
    {
        try
        {
            if(action=="New")
            {
                var next=ScriptableObject.CreateInstance<B>();
                next.hideFlags=HideFlags.DontSave;
                next.models=template.models;
                next.cellSize=template.cellSize;
                next.wallThickness=template.wallThickness;
                next.structureName=slot;
                Load(next);
                stationary=true;inside=false;
                return;
            }
            if(action=="Revert")
            {
                Load(template.Copy());
                stationary=dock.staticStructure;inside=pilot.startInside;feet=pilot.cabinPosition;
                return;
            }
            if(action=="Load" || action=="Save copy")
            {
                string name=slot.Trim();
                if(name.Length==0 || name.Any(c=>!char.IsLetterOrDigit(c) && c!='-' && c!='_' && c!=' '))
                    throw new IOException("Use letters, digits, spaces, - or _.");
                var dir=Path.Combine(Application.persistentDataPath,"Blueprints");
                Directory.CreateDirectory(dir);
                var path=Path.Combine(dir,name+".json");
                if(action=="Load"){Load(BlueprintFile.Decode(System.IO.File.ReadAllText(path),dock.submarine?dock.submarine:template));return;}
                var errorText=ConstructionCore.Validate(draft).Find(s=>!s.StartsWith("Warning"));
                if(errorText!=null){message=errorText;return;}
                var json=BlueprintFile.Encode(draft);
                using var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write));
                writer.Write(json);
                message="Saved "+path;
                return;
            }
            if(action=="Validate")
            {
                var issues=ConstructionCore.Validate(draft);
                message=issues.Count==0?"Ready":string.Join(" • ",issues.Take(3));
                return;
            }
            var error=Deploy(draft,stationary,inside,feet);
            if(error!=null){message=error;return;}
            template=dock.Source;
            Close();
        }
        catch(Exception ex){message=ex.Message;}
    }

    void Rotate()
    {
        if(prop!=null && !moving) TransformProp(prop.position,prop.rotation*Quaternion.Euler(0,90,0),prop.scale);
        else if(part!=null && !moving)
        {
            if(!Node.MovePart(draft.models,part,part.anchor,part.turns+1)) message="Rotation blocked. Check footprint and openings.";
            turns=part.turns;
        }
        else turns=(turns+1)&3;
    }

    void Duplicate()
    {
        if(prop!=null)
        {
            if(prop.mount.lockToSurface){message="Use the editor to remount a locked prop.";return;}
            copyProp=true;
            moving=true;
        }
        else if(part!=null){copyModule=part;module=part.type;turns=part.turns;part=null;}
    }

    void Delete()
    {
        if(prop!=null)
        {
            if(prop.devices.Contains(source)){wire=null;source=null;}
            foreach(var d in prop.devices) ConstructionCore.Forget(draft,d.id);
            Node.RemoveProp(prop.id);
        }
        else if(part!=null)
        {
            if(part.cells.Any(c=>Node.AtPool(c)!=null || Directions.Any(d=>Node.Attached(Node.Face(c,d,Side.Interior).id))))
            {message="Protected opening. Edit its anchors in Construction.";return;}
            Node.RemovePart(part.anchor);
        }
        ResetSelection();
    }

    void TransformProp(Vector3 position,Quaternion rotation,Vector3 scale)
    {
        var m=prop.mount;
        if(m.lockToSurface){message="Surface locked. Remount in Construction.";return;}
        if(position!=prop.position) position=m.Resolve(prop.position,position,snap);
        if(rotation!=prop.rotation && m.angleStep>0)
            rotation=Quaternion.Euler(ConstructionCore.Snap(rotation.eulerAngles,m.angleStep));
        Node.SetPropTransform(prop.id,position,rotation,Vector3.Max(scale,Vector3.one*.01f));
    }
}
