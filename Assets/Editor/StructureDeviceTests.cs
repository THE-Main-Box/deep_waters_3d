using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using B=InternalExternalStructureBlueprint;

public class StructureDeviceTests
{
    B data;
    GameObject root;
    [SetUp] public void Setup()
    {
        data=ScriptableObject.CreateInstance<B>();
        data.models=ScriptableObject.CreateInstance<ModelSet>();
        root=new GameObject("Device test");
    }
    [TearDown] public void Cleanup()
    {
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(data.models);
        Object.DestroyImmediate(data);
    }
    StructureComponent Build()
    {
        var go=new GameObject("Structure");
        go.transform.SetParent(root.transform);
        var s=go.AddComponent<StructureComponent>();
        s.blueprint=data;
        s.Generate();
        return s;
    }
    [Test] public void CrossNodeControlsAreLocalAndMixIndependently()
    {
        var cabin=data.AddNode();
        var engine=data.AddNode(Vector3.forward*8);
        var motor=engine.AddProp(data.models,"device/Thruster",Side.Exterior,default);
        var controls=(ConsoleSettings)cabin.AddProp(data.models,"device/CommandConsole",Side.Interior,default).devices[0];
        foreach(float value in new[]{1f,-.35f})
        {
            var g=new ControllerGroup();
            g.links.Add(new DeviceLink{target=motor.devices[0].id,power=value});
            controls.groups.Add(g);
        }
        var first=Build();
        var second=Build();
        var console=first.GetDevices<CommandConsoleComponent>().Single();
        var groups=((ConsoleSettings)console.Settings).groups;
        var thruster=first.GetDevices<PropulsionComponent>(first.Instance.Nodes[1]).Single();
        Assert.IsNull(thruster.Body);
        Assert.AreEqual(2,first.GetDevices<IStructureControl>().Count());
        console.Drive(groups[0],true);
        console.Drive(groups[1],true);
        Assert.AreEqual(.65f,thruster.TargetPower,.001f);
        Assert.Zero(second.GetDevices<PropulsionComponent>().Single().TargetPower);
        console.Drive(groups[0],false);
        Assert.AreEqual(-.35f,thruster.TargetPower);
        console.Leave();
        Assert.Zero(thruster.TargetPower);
        thruster.Config.maxForce=5;
        Assert.AreNotEqual(5,((ThrustSettings)motor.devices[0]).maxForce);
        first.RebuildNode(first.Instance.Nodes[1]);
        Assert.AreSame(thruster,first.GetDeviceById(thruster.Id));
        first.Instance.Nodes[1].RemoveProp(motor.id);
        first.RefreshProps(first.Instance.Nodes[1]);
        Assert.IsNull(first.GetDeviceById(motor.devices[0].id));
        Assert.DoesNotThrow(()=>console.Drive(groups[0],true));
    }

    [Test] public void SavedCatalogHasIndependentSettingsAndResolvableLinks()
    {
        var demo=AssetDatabase.LoadAssetAtPath<B>("Assets/Blueprints/Construction/NavigationDemo.asset");
        var props=demo.Nodes.SelectMany(n=>n.Props);
        var devices=props.SelectMany(p=>p.devices).ToDictionary(s=>s.id);
        var controls=devices.Values.OfType<GroupSettings>();
        Assert.AreEqual(7,devices.Values.OfType<ThrustSettings>().Count());
        foreach(var monitor in devices.Values.OfType<MonitorSettings>())
            Assert.AreEqual(monitor.kind==DeviceKind.CameraMonitor?DeviceKind.Camera:DeviceKind.Sonar,devices[monitor.source].kind);
        foreach(var group in controls.SelectMany(c=>c.groups))
        foreach(var link in group.links)
            Assert.True(devices.ContainsKey(link.target));
    }

    [Test] public void SwitchesSeparatePowerFromEnabled()
    {
        var n=data.AddNode();
        var other=data.AddNode(Vector3.forward*8);
        var lever=(PanelSettings)n.AddProp(data.models,"device/BinaryLever",Side.Interior,default).devices[0];
        var button=(PanelSettings)n.AddProp(data.models,"device/Button",Side.Interior,default).devices[0];
        button.cooldown=lever.cooldown=0;
        var throttle=new ControllerGroup();
        var toggle=new ControllerGroup();
        lever.groups.Add(throttle);button.groups.Add(toggle);
        for(int i=0;i<2;i++)
        {
            var motor=other.AddProp(data.models,"device/Thruster",Side.Exterior,Vector3.right*i).devices[0];
            throttle.links.Add(new DeviceLink{target=motor.id,property=Port.TargetPower,low=-1,high=1});
            toggle.links.Add(new DeviceLink{target=motor.id,property=Port.Active,operation=Operation.Toggle});
        }
        var owner=Build();
        var motors=owner.GetDevices<PropulsionComponent>().ToArray();
        Assert.AreEqual(2,motors.Length);
        Assert.True(motors.All(m=>m.TargetPower==-1));
        var key=(PanelControl)owner.GetDeviceById(button.id);
        key.Interact(root);
        var tick=typeof(PropulsionComponent).GetMethod("FixedUpdate",System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance);
        foreach(var motor in motors) tick.Invoke(motor,null);
        Assert.True(motors.All(m=>!m.Operational && m.TargetPower==-1));
        ((PanelControl)owner.GetDeviceById(lever.id)).Interact(root);
        Assert.True(motors.All(m=>!m.Operational && m.TargetPower==1));
        key.Interact(root);
        Assert.True(motors.All(m=>m.Operational && m.TargetPower==1));
    }

    [TestCase(0f,-1f)]
    [TestCase(25f,-.5f)]
    [TestCase(100f,1f)]
    public void AnalogPropertiesAreIndependent(float position,float expected)
    {
        var n=data.AddNode();
        var lever=(PanelSettings)n.AddProp(data.models,"device/AnalogLever",Side.Interior,default).devices[0];
        lever.maximum=100;lever.initial=position;
        var tank=n.AddProp(data.models,"device/Ballast",Side.Exterior,default).devices[0];
        var motor=n.AddProp(data.models,"device/Thruster",Side.Exterior,default).devices[0];
        var group=new ControllerGroup();
        lever.groups.Add(group);
        group.links.Add(new DeviceLink{target=tank.id,property=Port.TargetFill,high=1});
        group.links.Add(new DeviceLink{target=tank.id,property=Port.FillRate,low=1,high=3});
        group.links.Add(new DeviceLink{target=motor.id,property=Port.TargetPower,low=-1,high=1});
        var owner=Build();
        var config=owner.GetDevices<BallastComponent>().Single().Config;
        Assert.AreEqual(position/100,config.target,.001f);
        Assert.AreEqual(2+expected,config.fillRate,.001f);
        Assert.AreEqual(expected,owner.GetDevices<PropulsionComponent>().Single().TargetPower,.001f);
    }

    [Test] public void InteriorButtonDrivesExteriorMotorAcrossNodes()
    {
        var key=data.AddNode().AddProp(data.models,"device/Button",Side.Interior,default);
        var motor=data.AddNode(Vector3.right*8).AddProp(data.models,"device/Thruster",Side.Exterior,default);
        data.wires.Add(new Wire{source=key.devices.Single().id,output=Port.Value,
            target=motor.devices.Single().id,input=Port.TargetPower,multiplier=-.6f});
        var owner=Build();
        Assert.IsEmpty(owner.Wiring.errors);
        owner.GetDevices<PanelControl>().Single().Interact(root);
        owner.StepWiring(.02f);
        Assert.AreEqual(-.6f,owner.GetDevices<PropulsionComponent>().Single().TargetPower);
    }

    [Test] public void ScenePickerResolvesBothSidesAndRestoresOrigin()
    {
        var n=data.AddNode();
        data.models.parts.Add(new ModelSet.PartType{id="room"});
        n.AddPart(data.models,"room",default);
        var source=n.AddProp(data.models,"device/Button",Side.Interior,default);
        var target=n.AddProp(data.models,"device/Thruster",Side.Exterior,Vector3.right*3);
        var window=ScriptableObject.CreateInstance<ConstructionWindow>();
        try
        {
            window.Load(data);
            window.SelectProp(window.Draft.Nodes[0].GetProp(source.id));
            string picked=null;
            foreach(var p in new[]{target,source})
            {
                window.BeginPick(id=>picked=id,null);
                var view=p.side==Side.Interior?window.Interior:window.Exterior;
                var child=new GameObject("nested mesh");
                child.transform.SetParent(view.Prop(p.id),false);
                Assert.True(window.PickProp(child,default));
                window.FinishPick(true);
                Assert.AreEqual(p.devices[0].id,picked);
                Assert.AreEqual(source.id,window.Prop.id);
            }
            window.BeginPick(id=>Assert.Fail(),target.devices[0].id);
            window.FinishPick(false);
            Assert.AreEqual(source.id,window.Prop.id);
        }
        finally {Object.DestroyImmediate(window);}
    }

    [Test] public void CatalogAndDuplicateSurviveSave()
    {
        var path=AssetDatabase.GenerateUniqueAssetPath("Assets/DeviceFixture.asset");
        var modelPath=AssetDatabase.GenerateUniqueAssetPath("Assets/DeviceCatalog.asset");
        var models=Object.Instantiate(data.models);
        AssetDatabase.CreateAsset(models,modelPath);
        var bp=ScriptableObject.CreateInstance<B>();
        bp.models=models;
        var node=bp.AddNode();
        foreach(var type in ModelSet.Devices) node.AddProp(models,type.id,Side.Interior,default);
        var control=node.Props.SelectMany(p=>p.devices).OfType<PanelSettings>().First(s=>s.kind==DeviceKind.BinaryLever);
        var direct=new ControllerGroup();
        direct.links.Add(new DeviceLink{target=node.Props[0].devices[0].id,low=-.75f});
        control.groups.Add(direct);
        AssetDatabase.CreateAsset(bp,path);
        var window=ScriptableObject.CreateInstance<ConstructionWindow>();
        try
        {
            window.Load(bp);
            Assert.False(window.Draft.hideFlags.HasFlag(HideFlags.NotEditable));
            using(var so=new SerializedObject(window.Draft))
            {
                var props=so.FindProperty("nodes.Array.data[0].props");
                for(int i=0;i<props.arraySize;i++)
                {
                    var device=props.GetArrayElementAtIndex(i).FindPropertyRelative("devices.Array.data[0]");
                    string field=device.managedReferenceValue switch {
                        EchoSettings=>"detection.Range",CaptureSettings=>"fieldOfView",ThrustSettings=>"maxForce",_=>null};
                    if(field==null) continue;
                    var setting=device.FindPropertyRelative(field);
                    Assert.True(setting.editable,field);
                    setting.floatValue=79;
                }
                Assert.True(so.ApplyModifiedPropertiesWithoutUndo());
            }
            var motor=window.Draft.Nodes[0].Props[0];
            Assert.IsNotNull(motor);
            window.SelectProp(motor);
            Assert.True(window.Shortcut(new Event{type=EventType.KeyDown,keyCode=KeyCode.D,control=true}));
            Assert.AreNotEqual(motor.devices[0].id,window.Prop.devices[0].id);
            window.SaveChanges();
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            var loaded=AssetDatabase.LoadAssetAtPath<B>(path);
            var settings=loaded.Nodes[0].Props.SelectMany(p=>p.devices);
            var saved=settings.OfType<PanelSettings>().Single(s=>s.kind==DeviceKind.BinaryLever).groups.Single().links.Single();
            Assert.AreEqual(-.75f,saved.low);
            Assert.AreEqual(loaded.Nodes[0].Props[0].devices[0].id,saved.target);
            Assert.AreEqual(79,settings.OfType<EchoSettings>().Single().detection.Range);
            Assert.AreEqual(79,settings.OfType<CaptureSettings>().Single().fieldOfView);
            Assert.AreEqual(79,settings.OfType<ThrustSettings>().First().maxForce);
            Assert.AreEqual(ModelSet.Devices.Count+1,loaded.Nodes[0].Props.SelectMany(p=>p.devices).Select(s=>s.id).Distinct().Count());
        }
        finally
        {
            Object.DestroyImmediate(window);
            AssetDatabase.DeleteAsset(path);AssetDatabase.DeleteAsset(modelPath);
        }
    }
}

public class StandaloneDriveTests
{
    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator ThrustAtOffsetAndSafeStop()
    {
        yield return new UnityEngine.TestTools.EnterPlayMode();
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.transform.position=new Vector3(2700,1300,500);
        var rb=cube.AddComponent<Rigidbody>();
        rb.useGravity=false;
        var motor=cube.AddComponent<PropulsionComponent>();
        motor.Config.applicationPoint=Vector3.right*.4f;
        motor.Config.maxForce=10;
        motor.SetPower(this,-1);
        // Headless rendering can produce hundreds of frames before one physics step.
        float until=Time.realtimeSinceStartup+3;
        while(rb.linearVelocity.z==0 && Time.realtimeSinceStartup<until) yield return null;
        Assert.Less(rb.linearVelocity.z,0);
        Assert.Greater(rb.angularVelocity.y,0);
        Assert.Less(motor.CurrentPower,0);
        Assert.Greater(motor.CurrentPower,-1);
        motor.Config.broken=true;
        motor.SendMessage("FixedUpdate");
        Assert.Zero(motor.CurrentPower);
        Assert.Zero(motor.TargetPower);
        motor.Config.broken=false;
        motor.SetPower(this,1);
        motor.enabled=false;
        Assert.Zero(motor.TargetPower);
        Object.Destroy(cube);

        var vessel=new GameObject("Test rig");
        vessel.transform.position=Vector3.up*2200;
        var data=ScriptableObject.CreateInstance<B>();
        data.models=ScriptableObject.CreateInstance<ModelSet>();
        var node=data.AddNode();
        node.AddProp(data.models,"device/Door",Side.Interior,default);
        node.AddProp(data.models,"device/Camera",Side.Exterior,Vector3.forward*8);
        node.AddProp(data.models,"device/Camera",Side.Exterior,Vector3.back*8);
        var owner=vessel.AddComponent<StructureComponent>();
        owner.blueprint=data;
        owner.Generate();
        var door=owner.GetDevices<StructureDoorComponent>().Single();
        Assert.True(door.Execute(DeviceCommand.Open));
        var cargo=GameObject.CreatePrimitive(PrimitiveType.Cube);
        cargo.transform.position=door.transform.position;
        cargo.AddComponent<Rigidbody>().isKinematic=true;
        Physics.SyncTransforms();
        Assert.False(door.Execute(DeviceCommand.Close));
        cargo.transform.position+=Vector3.right*3;
        Physics.SyncTransforms();
        Assert.True(door.Execute(DeviceCommand.Close));
        var feeds=owner.GetDevices<StructureCameraComponent>().ToArray();
        var feed=feeds[0];
        Assert.Zero(feed.Frames);
        feed.Read();
        feed.SendMessage("LateUpdate");
        var frame=feed.Read();
        Assert.NotNull(frame);
        Assert.AreSame(frame,feed.Read());
        Assert.Zero(feeds[1].Frames);
        feed.enabled=false;
        Assert.IsNull(owner.GetDeviceById(feed.Id));
        feed.enabled=true;
        Assert.AreSame(feed,owner.GetDeviceById(feed.Id));
        string id=feed.Id;
        Object.DestroyImmediate(feed);
        Assert.IsNull(owner.GetDeviceById(id));
        Object.Destroy(cargo);Object.Destroy(vessel);
        Object.Destroy(data.models);Object.Destroy(data);
        yield return new UnityEngine.TestTools.ExitPlayMode();
    }
}
