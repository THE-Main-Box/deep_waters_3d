using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class WorldEditorWindow
{
    static WorldEditorWindow sandboxWindow;
    void SandboxTools(VisualElement root,ObjectField selection,Vector3Field originField)
    {
        sandboxWindow=this;
        var bar=new Toolbar();
        root.Add(bar);
        WorldRun Session()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach(var rootObject in scene.GetRootGameObjects())
                if(rootObject.GetComponentInChildren<WorldRun>() is WorldRun run) return run;
            return null;
        }
        void Focus()
        {
            var session=Session();
            if(!session){ShowNotification(new GUIContent("Open Sandbox first"));return;}
            Selection.activeGameObject=session.gameObject;
            if(!profile) selection.value=session.World.profile;
            originField.value=session.transform.position;
            if(profile) SceneView.lastActiveSceneView?.Frame(session.Envelope(profile),false);
        }
        bar.Add(new ToolbarButton(()=>{
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Scenes/Sandbox.unity");
            Focus();
        }){text="Open Sandbox"});
        bar.Add(new ToolbarButton(Focus){text="Spawn & limits",tooltip="Edit session overrides in the Inspector"});
        bar.Add(new ToolbarButton(()=>{
            var session=Session();
            if(!session || !profile){ShowNotification(new GUIContent("Select a profile and open Sandbox"));return;}
            Undo.RecordObject(session.World,"Set sandbox profile");
            session.World.profile=profile;
            Focus();
        }){text="Assign profile"});
        bar.Add(new ToolbarButton(()=>{
            if(Session()) EditorApplication.isPlaying=true;
            else ShowNotification(new GUIContent("Open Sandbox first"));
        }){text="Play sandbox"});
    }

    [DrawGizmo(GizmoType.Selected)]
    static void ShowSandbox(WorldRun session,GizmoType type)
    {
        var world=session.World;
        if(!world || !world.profile) return;
        var bounds=session.Envelope(world.profile);
        Gizmos.color=Color.cyan;
        Gizmos.DrawWireCube(bounds.center,bounds.size);
        void Mark(WorldSpawn spawn,string label,Color color)
        {
            var p=spawn.position;
            bool estimate=spawn.terrainRelative;
            float ground=0;
            var window=sandboxWindow;
            var preview=window && window.profile==world.profile?window.preview:null;
            if(estimate && (world.LoadedChunks>0 || preview?.Count>0))
            {
                try
                {
                    ground=world.LoadedChunks>0?world.Seabed(p.x,p.z):preview.Seabed(p.x,p.z);
                    estimate=false;
                }
                catch(System.ArgumentOutOfRangeException){color=Color.red;}
            }
            if(estimate) ground=(world.profile.elevation.x+world.profile.elevation.y)*.5f;
            var point=spawn.Resolve(session.transform.position,ground);
            Gizmos.color=color;
            Gizmos.DrawWireSphere(point,1);
            Gizmos.DrawRay(point,Quaternion.Euler(0,spawn.yaw,0)*Vector3.forward*5);
            Handles.Label(point,label+(estimate?" (estimated Y)":""));
        }
        foreach(var vessel in session.GetComponents<StructureSpawnPoint>())
            if(vessel.submarine) Mark(vessel.vessel,"Submarine",Color.yellow);
        foreach(var pilot in session.GetComponents<PlayerSpawnPoint>())
            if(!pilot.cabinSource || !pilot.cabinSource.submarine || !pilot.startInside)
                Mark(pilot.swimmer,"Swimmer "+pilot.playerId,Color.green);
    }
}
