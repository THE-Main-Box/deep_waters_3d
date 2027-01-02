using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using B=InternalExternalStructureBlueprint;

public class BuilderTests
{
    B template=>AssetDatabase.LoadAssetAtPath<B>("Assets/Blueprints/Sandbox/Nereida.asset");
    [Test] public void RoundTripCatalogAndIndependentFunctions()
    {
        var draft=template.Copy();
        B loaded=null;
        try
        {
            var n=draft.Nodes[0];
            var lever=n.AddProp(draft.models,"device/AnalogLever",Side.Interior,Vector3.one);
            var motor=n.Props.First(p=>p.devices.FirstOrDefault() is ThrustSettings);
            draft.wires.Add(new Wire{source=lever.devices[0].id,target=motor.devices[0].id,output=Port.Value,input=Port.TargetPower});
            var copy=ConstructionCore.Duplicate(draft,n,motor,true);
            Assert.AreNotEqual(motor.devices[0].id,copy.devices[0].id);
            ((ThrustSettings)copy.devices[0]).maxForce=513;
            loaded=BlueprintFile.Decode(BlueprintFile.Encode(draft),template);
            var node=loaded.Nodes[0];
            Assert.AreSame(template.models,loaded.models);
            Assert.AreSame(n.pools[0].water,node.pools[0].water);
            Assert.AreEqual(n.access.Count,node.access.Count);
            Assert.AreEqual(n.Parts.Count,node.Parts.Count);
            Assert.AreEqual(513,((ThrustSettings)node.GetProp(copy.id).devices[0]).maxForce);
            Assert.AreNotEqual(513,((ThrustSettings)motor.devices[0]).maxForce);
            Assert.AreEqual(draft.wires.Count,loaded.wires.Count);
            ConstructionCore.Forget(loaded,copy.devices[0].id);
            Assert.AreEqual(draft.wires.Count-1,loaded.wires.Count);
        }
        finally{Object.DestroyImmediate(draft);if(loaded) Object.DestroyImmediate(loaded);}
    }

    [Test] public void AtomicMoveAndGuards()
    {
        var data=template.Copy();
        var go=new GameObject();
        var view=new StructureComponent.Representation(go.transform,Side.Interior);
        try
        {
            var node=data.AddNode();
            var part=node.AddPart(data.models,"room",default);
            node.AddPart(data.models,"room",Vector3Int.left);
            Assert.False(node.MovePart(data.models,part,Vector3Int.left,1));
            Assert.AreSame(part,node.GetPart(default));
            Assert.True(node.MovePart(data.models,part,Vector3Int.forward,1));
            Assert.AreEqual(1,part.turns);
            var f=new FaceOpening{cell=part.anchor,normal=Vector3Int.forward,side=Side.Interior,partial=true,size=new(2,2)};
            Assert.NotNull(node.CreatePassage(data,f));
            Assert.False(node.MovePart(data.models,part,default,0));
            view.Build(data,node);
            var boxes=view.root.GetComponentsInChildren<BoxCollider>();
            Assert.IsTrue(boxes.Any(b=>!b.sharedMaterial));
            var guards=boxes.Where(b=>b.sharedMaterial).ToArray();
            Assert.AreEqual(4,guards.Length);
            var mat=guards[0].sharedMaterial;
            Assert.AreEqual(0,mat.dynamicFriction+mat.staticFriction+mat.bounciness);
            Assert.AreEqual(PhysicsMaterialCombine.Minimum,mat.frictionCombine);
            Assert.AreEqual(PhysicsMaterialCombine.Minimum,mat.bounceCombine);
        }
        finally{view.Dispose();Object.DestroyImmediate(go);Object.DestroyImmediate(data);}
    }

    [Test] public void ControllerSlidesBetweenRimPanels()
    {
        var blueprint=template.Copy();
        var root=new GameObject("Narrow opening");
        root.transform.position=Vector3.right*850;
        var view=new StructureComponent.Representation(root.transform,Side.Interior);
        var actor=new GameObject("Capsule");
        try
        {
            var node=blueprint.AddNode();
            node.AddPart(blueprint.models,"room",default);
            var face=new FaceOpening{cell=default,normal=Vector3Int.forward,side=Side.Interior,partial=true,size=new(.95f,2.5f)};
            Assert.NotNull(node.CreatePassage(blueprint,face));
            view.Build(blueprint,node);
            var controller=actor.AddComponent<CharacterController>();
            controller.radius=.35f;
            controller.height=1.8f;
            controller.skinWidth=.035f;
            float z=blueprint.cellSize.z*.5f;
            actor.transform.position=root.transform.position+new Vector3(-1.9f,0,z-.4f);
            Physics.SyncTransforms();
            for(int i=0;i<30;i++) controller.Move(new Vector3(.05f,0,.03f));
            var delta=actor.transform.position-root.transform.position;
            Assert.Greater(delta.x,-.65f);
            Assert.Less(delta.z,z);
            controller.Move(Vector3.right*(-delta.x));
            for(int i=0;i<25;i++) controller.Move(Vector3.forward*.05f);
            Assert.Greater(actor.transform.position.z,z+.3f);
            Assert.IsNull(controller.sharedMaterial);
        }
        finally
        {
            view.Dispose();
            Object.DestroyImmediate(root);Object.DestroyImmediate(actor);Object.DestroyImmediate(blueprint);
        }
    }

    [Test] public void BlockedObliqueApproachKeepsTangent()
    {
        var gateObject=new GameObject("Closed");
        var actor=new GameObject("Slider");
        gateObject.transform.position=Vector3.right*892;
        actor.transform.position=gateObject.transform.position+Vector3.forward;
        var gate=gateObject.AddComponent<PortalComponent>();
        gate.isOpen=false;
        void Call(Component component,string method)=>component.GetType().GetMethod(method,
            System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(component,null);
        actor.AddComponent<Rigidbody>().useGravity=false;
        actor.AddComponent<BoxCollider>().size=Vector3.one*.25f;
        var entity=actor.AddComponent<SpatialEntity>();
        try
        {
            Physics.SyncTransforms();
            Call(gate,"OnEnable");
            Call(entity,"OnEnable");
            actor.transform.position+=new Vector3(.45f,0,-2);
            Physics.SyncTransforms();
            Call(entity,"LateUpdate");
            Assert.AreEqual(.45f,entity.Body.position.x-gate.transform.position.x,.001f);
            Assert.Greater(entity.Body.position.z,0);
        }
        finally
        {
            Call(gate,"OnDisable");Call(entity,"OnDisable");
            Object.DestroyImmediate(gateObject);Object.DestroyImmediate(actor);
        }
    }

    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator SandboxBuilderDeploysWithoutReloadingWorld()
    {
        yield return new UnityEngine.TestTools.EnterPlayMode();
        yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Sandbox.unity",
            new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
        yield return null;
        yield return null;
        var session=Object.FindAnyObjectByType<PlayerSpawnPoint>();
        var builder=session.GetComponent<RuntimeBuilder>();
        var player=session.Player;
        var terrain=Terrain.activeTerrains[0];
        var outside=builder.dock.Structure.ExteriorNode(builder.dock.Structure.Instance.Nodes[0]);
        builder.Open();
        yield return null;
        Assert.IsTrue(builder.IsOpen);
        Assert.IsFalse(player.InteractAction.enabled);
        Assert.AreEqual(0,Time.timeScale);
        var draft=builder.Draft;
        Assert.AreNotSame(builder.dock.Source,draft);
        var n=draft.Nodes[0];
        var button=n.AddProp(draft.models,"device/Button",Side.Interior,new Vector3(0,0,4.25f));
        button.scale=new Vector3(1,4,1);
        ((PanelSettings)button.devices[0]).cooldown=0;
        var motor=n.Props.First(p=>p.devices.FirstOrDefault() is ThrustSettings).devices[0];
        draft.wires.Add(new Wire{source=button.devices[0].id,target=motor.id,output=Port.Pressed,input=Port.Active,operation=Operation.Toggle});
        Assert.NotNull(builder.Deploy(draft,false,true,Vector3.one*123));
        Assert.AreSame(player,session.Player);
        Assert.IsTrue(outside.gameObject.activeInHierarchy);
        Assert.IsNull(builder.Deploy(draft,false,true,session.cabinPosition));
        builder.Close();
        yield return null;
        yield return null;
        Assert.IsTrue(session.Player.InteractAction.enabled);
        var control=builder.dock.Structure.GetDeviceById(button.devices[0].id) as PanelControl;
        var engine=builder.dock.Structure.GetDeviceById(motor.id);
        bool initial=engine.Settings.active;
        Assert.AreSame(control,session.Player.GetComponent<InteractionComponent>().DetectTarget());
        Assert.IsTrue(session.Player.GetComponent<InteractionComponent>().TryInteract());
        builder.dock.Structure.StepWiring(.02f);
        Assert.AreNotEqual(initial,engine.Settings.active);
        Assert.AreEqual(initial,motor.active);
        ExercisePanel(session,control);
        builder.dock.Structure.StepWiring(.02f);
        Assert.AreEqual(initial,engine.Settings.active);

        var data=ScriptableObject.CreateInstance<B>();
        data.models=draft.models;
        data.cellSize=draft.cellSize;
        data.AddNode().AddPart(data.models,"room",default);
        Assert.IsNull(builder.Deploy(data,true,false,default));
        Object.Destroy(data);
        yield return null;
        Assert.IsNull(builder.dock.Vessel);
        Assert.IsTrue(builder.dock.Structure);
        Assert.IsFalse(builder.dock.Structure.ExteriorNode(builder.dock.Structure.Instance.Nodes[0]).GetComponent<Rigidbody>());
        Assert.Contains(terrain,Terrain.activeTerrains);
        Assert.AreEqual(1,Time.timeScale);
        yield return new UnityEngine.TestTools.ExitPlayMode();
    }

    static void ExercisePanel(PlayerSpawnPoint session,PanelControl control)
    {
        var original=InputSystem.settings;
        var settings=original.hideFlags==HideFlags.HideAndDontSave?original:Object.Instantiate(original);
        var saved=(settings.updateMode,settings.backgroundBehavior,settings.editorInputBehaviorInPlayMode);
        settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
        settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings=settings;
        var keyboard=InputSystem.AddDevice<Keyboard>();
        var mouse=InputSystem.AddDevice<Mouse>();
        var console=session.cabinSource.Structure.GetDevices<CommandConsoleComponent>().Single();
        try
        {
            InputSystem.EnableDevice(keyboard);
            InputSystem.EnableDevice(mouse);
            console.Interact(session.Player.gameObject);
            Assert.IsTrue(session.Player.AtConsole);
            int presses=control.Presses;
            InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right));
            InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.F));
            InputSystem.Update();
            Assert.IsTrue(session.Player.Observing);
            console.SendMessage("Update");
            Assert.AreEqual(presses+1,control.Presses);
        }
        finally
        {
            console.Leave();
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            if(settings==original)
                (settings.updateMode,settings.backgroundBehavior,settings.editorInputBehaviorInPlayMode)=saved;
            else
            {
                InputSystem.settings=original;
                if(settings) Object.Destroy(settings);
            }
        }
        Assert.IsFalse(session.Player.AtConsole);
    }
}
