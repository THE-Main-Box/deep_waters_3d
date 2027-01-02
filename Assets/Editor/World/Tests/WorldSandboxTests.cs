using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;

public sealed class WorldSandboxTests
{
    sealed class Counts
    {
        public int enters,exits,starts,stops;
        public void Listen(PlayerLiquidInteraction swim)
        {
            swim.OnEnterLiquid.AddListener(()=>enters++);
            swim.OnExitLiquid.AddListener(()=>exits++);
            swim.OnSwimStarted.AddListener(()=>starts++);
            swim.OnSwimStopped.AddListener(()=>stops++);
        }
    }

    [UnityTest]
    public IEnumerator NavigateAndRestart()
    {
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Sandbox.unity",new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
        var session=Object.FindAnyObjectByType<WorldRun>();
        var pilot=session.GetComponent<PlayerSpawnPoint>();
        var dock=session.GetComponent<StructureSpawnPoint>();
        Assert.IsTrue(pilot.Player!=null);
        var grid=session.ActiveProfile.dimensions;
        Assert.AreEqual(grid.x*grid.y,session.World.LoadedChunks);
        var tiles=Terrain.activeTerrains;
        Assert.AreEqual(grid.x*grid.y,tiles.Length);
        foreach(var tile in tiles)
        {
            Assert.IsTrue(tile.materialTemplate);
            Assert.AreEqual(session.World.profile.terrainMaterial,tile.materialTemplate);
            Assert.IsTrue(tile.materialTemplate.shader.isSupported);
            var layers=tile.terrainData.terrainLayers;
            Assert.AreEqual(2,layers.Length);
            Assert.IsTrue(layers.All(layer=>layer && layer.diffuseTexture));
            Assert.IsTrue(session.World.SampleSurface(tile.transform.position+tile.terrainData.size*.5f));
        }
        Assert.False(pilot.Player.GetComponent<PlayerLiquidInteraction>().IsInLiquid);
        var structure=dock.Vessel.Structure;
        var console=structure.GetDevices<CommandConsoleComponent>().Single();
        var hull=structure.ExteriorNode(structure.Instance.Nodes[0]);
        var interaction=pilot.Player.GetComponent<InteractionComponent>();
        Debug.Log($"Cabin {pilot.Player.transform.position}, console {console.transform.position}, target {interaction.DetectTarget()}, vessel {hull.position}");
        Assert.IsTrue(interaction.TryInteract());
        Assert.AreEqual(pilot.Player,console.Operator);
        yield return null;
        console.Leave();
        var forward=((ConsoleSettings)console.Settings).groups.First(g=>g.actionName=="Forward");
        var from=hull.position;
        console.Drive(forward,true);
        double end=Time.fixedTimeAsDouble+.65;
        while(Time.fixedTimeAsDouble<end) yield return null;
        console.Drive(forward,false);
        var sensor=structure.GetDevices<StructureSonarComponent>().Single().Sensor;
        if(!sensor.Data.AutoPing) Assert.IsTrue(sensor.Ping());
        int frames=structure.GetDevices<StructureCameraComponent>().Sum(c=>c.Frames);
        Debug.Log($"Navigation {hull.position-from}, camera {frames}, sonar {sensor.StoredPoints}, terrain {sensor.TerrainEchoHits}");
        Assert.Greater(hull.position.z,from.z);
        Assert.Greater(frames,0);
        foreach(var action in new[]{"Up","Down","YawRight"})
        {
            var group=((ConsoleSettings)console.Settings).groups.Single(g=>g.actionName==action);
            var body=hull.GetComponent<Rigidbody>();
            float before=action=="YawRight"?body.angularVelocity.y:body.linearVelocity.y;
            console.Drive(group,true);
            end=Time.fixedTimeAsDouble+(action=="Down"?2.4:.8);
            while(Time.fixedTimeAsDouble<end) yield return null;
            console.Drive(group,false);
            float after=action=="YawRight"?body.angularVelocity.y:body.linearVelocity.y;
            Debug.Log($"Navigation {action} {before} -> {after}, sonar {sensor.StoredPoints}, terrain {sensor.TerrainEchoHits}");
            if(action=="Down") Assert.Less(after,0,"The submarine must actually descend.");
            Assert.Greater((after-before)*(action=="Down"?-1:1),0,action);
        }
        Assert.Greater(sensor.StoredPoints,0);
        if(sensor.Data.TerrainEcho) Assert.Greater(sensor.TerrainEchoHits,0);
        var bounds=session.Envelope(session.ActiveProfile);
        Assert.IsTrue(Physics.Raycast(bounds.center,Vector3.right,out var wall,bounds.extents.x+1,1<<2,QueryTriggerInteraction.Ignore));
        Assert.AreEqual("Navigation limit",wall.collider.name);
        var propCount=session.World.Props.Count;
        dock.submarine=null;
        session.Restart();
        yield return null;
        yield return null;
        Assert.IsTrue(pilot.Player!=null);
        Assert.AreEqual(propCount,session.World.Props.Count);
        var movement=pilot.Player.GetComponent<PlayerMovement>();
        Assert.IsTrue(movement.IsSwimming);
        var swim=pilot.Player.GetComponent<PlayerLiquidInteraction>();
        Assert.True(swim.IsInLiquid);
        var counts=new Counts();
        counts.Listen(swim);
        var controller=pilot.Player.GetComponent<CharacterController>();
        // Cross the seam between the first two terrain tiles in open water.
        controller.enabled=false;
        controller.transform.position=new Vector3(95,-4,144);
        controller.enabled=true;
        Physics.SyncTransforms();
        yield return null;
        controller.Move(Vector3.right*2);
        yield return null;
        Assert.Greater(controller.transform.position.x,96);
        Assert.IsTrue(movement.IsSwimming);
        Assert.AreEqual(0,counts.enters+counts.exits);
        var previous=InputSystem.settings;
        var settings=previous.hideFlags==HideFlags.HideAndDontSave?previous:Object.Instantiate(previous);
        var saved=(settings.updateMode,settings.backgroundBehavior,settings.editorInputBehaviorInPlayMode);
        settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
        settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings=settings;
        var keyboard=InputSystem.AddDevice<Keyboard>();
        try
        {
            InputSystem.EnableDevice(keyboard);
            InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.W,Key.Space));
            InputSystem.Update();
            Assert.Greater(pilot.Player.Move.y,0);
            yield return null;
            yield return null;
            Assert.True(swim.IsSwimming);
            Assert.Greater(pilot.Player.GetComponent<MovementComponent>().TargetVelocity.y,0);
            swim.CanSwim=false;
            yield return null;
            yield return null;
            Assert.True(swim.IsInLiquid);
            Assert.False(swim.IsSwimming);
            Assert.AreEqual(1,counts.starts);
            Assert.AreEqual(1,counts.stops);
            swim.CanSwim=true;
            yield return null;
            yield return null;
            Assert.AreEqual(2,counts.starts);
            controller.enabled=false;
            controller.transform.position+=Vector3.up*15;
            controller.enabled=true;
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.AreEqual(1,counts.exits);
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            if(previous==settings)
                (settings.updateMode,settings.backgroundBehavior,settings.editorInputBehaviorInPlayMode)=saved;
            else if(previous){InputSystem.settings=previous;if(settings) Object.Destroy(settings);}
        }
        session.StopSession();
        yield return null;
        Assert.AreEqual(0,session.World.LoadedChunks);
        yield return new ExitPlayMode();
    }
}
