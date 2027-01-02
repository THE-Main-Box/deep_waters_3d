using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

public sealed class ConstructionLogicTests
{
    readonly DeviceSettings lever=DeviceSettings.Create(DeviceKind.AnalogLever);
    readonly DeviceSettings second=DeviceSettings.Create(DeviceKind.AnalogLever);
    readonly DeviceSettings motor=DeviceSettings.Create(DeviceKind.Thruster);
    readonly DeviceSettings button=DeviceSettings.Create(DeviceKind.Button);
    readonly DeviceSettings tank=DeviceSettings.Create(DeviceKind.Ballast);

    Wire Power(DeviceSettings s,Combine mode)=>new(){source=s.id,output=Port.Value,target=motor.id,input=Port.TargetPower,combine=mode};
    SignalGraph Build(params Wire[] wires)=>new(new[]{lever,second,motor,button,tank},new List<Wire>(wires));

    [TestCase(Combine.Sum,.75f)]
    [TestCase(Combine.Minimum,.25f)]
    [TestCase(Combine.Maximum,.5f)]
    [TestCase(Combine.Average,.375f)]
    [TestCase(Combine.Last,.5f)]
    public void Mix(Combine mode,float expected)
    {
        var first=Power(lever,mode);
        first.multiplier=.5f;
        var graph=Build(first,Power(second,mode));
        graph.Step(.1f,(_,_)=>Vector3.right*.5f);
        Assert.AreEqual(expected,graph.inputs.Single().result);
    }
    [TestCase(Combine.And,0)]
    [TestCase(Combine.Or,1)]
    [TestCase(Combine.Xor,1)]
    public void BooleanInputs(Combine mode,int expected)
    {
        var a=Power(lever,mode);var b=Power(second,mode);
        a.threshold=b.threshold=true;
        a.input=b.input=Port.Active;
        var graph=Build(a,b);
        graph.Step(.1f,(id,_)=>id==lever.id?Vector3.right:default);
        Assert.AreEqual(expected,graph.inputs.Single().result);
    }
    [Test] public void EventsDoNotRepeat()
    {
        var graph=Build(new Wire{source=button.id,output=Port.Pressed,target=motor.id,input=Port.Active,operation=Operation.Toggle},
            new Wire{source=button.id,output=Port.Pressed,target=tank.id,input=Port.Fill,operation=Operation.Pulse},
            new Wire{source=button.id,output=Port.Pressed,target=tank.id,input=Port.TargetFill,operation=Operation.Increment,multiplier=.2f});
        graph.Step(.1f,(_,_)=>Vector3.right);
        Assert.AreEqual(1,graph.inputs[1].pulses);
        graph.Step(.1f,(_,_)=>Vector3.right);
        Assert.AreEqual(0,graph.inputs[0].result);
        Assert.AreEqual(0,graph.inputs[1].pulses);
        Assert.AreEqual(.2f,graph.inputs[2].result);
    }
    [TestCase(20)]
    [TestCase(120)]
    public void RateIsTimeBased(int steps)
    {
        var w=Power(lever,Combine.Last);
        w.operation=Operation.Rate;
        var graph=Build(w);
        for(int i=0;i<steps;i++) graph.Step(1f/steps,(_,_)=>Vector3.right*.4f);
        Assert.AreEqual(.4f,graph.inputs.Single().result,.00001f);
    }
    [Test] public void VectorCommandIsScopedAndReleased()
    {
        var bp=ScriptableObject.CreateInstance<B>();
        var root=new GameObject("Control rig");
        bp.models=ScriptableObject.CreateInstance<ModelSet>();
        try
        {
            var n=bp.AddNode();
            var input=n.AddProp(bp.models,"device/CommandInput",Side.Interior,default).devices.Single();
            var camera=(CaptureSettings)n.AddProp(bp.models,"device/Camera",Side.Exterior,default).devices.Single();
            camera.lockY=false;
            bp.wires.Add(new Wire{source=input.id,output=Port.RotateInput,target=camera.id,input=Port.RotateInput});
            var owner=root.AddComponent<StructureComponent>();
            owner.blueprint=bp;
            owner.Generate();
            owner.StepWiring(.02f);
            var group=new ControllerGroup{trigger=TriggerMode.Vector};
            group.links.Add(new DeviceLink{target=input.id,command=DeviceCommand.Signal});
            var sensor=owner.GetDevices<StructureCameraComponent>().Single();
            using(var controller=new CommandController(owner))
            {
                controller.Drive(group,true,1,Vector2.right);
                owner.StepWiring(.02f);
                Assert.Greater(sensor.Target.y,0);
            }
            var end=sensor.Target;
            owner.StepWiring(.02f);
            Assert.AreEqual(end,sensor.Target);
            Assert.IsEmpty(owner.Wiring.errors);
        }
        finally {Object.DestroyImmediate(root);Object.DestroyImmediate(bp.models);Object.DestroyImmediate(bp);}
    }

    [Test] public void ClosedDoorCoversBothSidesWithoutExtraCollision()
    {
        var data=ScriptableObject.CreateInstance<B>();
        var root=new GameObject("Linked door");
        data.models=ScriptableObject.CreateInstance<ModelSet>();
        try
        {
            data.models.parts.Add(new ModelSet.PartType{id="room"});
            var n=data.AddNode();
            n.AddPart(data.models,"room",default);
            var face=n.Face(default,Vector3Int.back,Side.Interior);
            face.partial=true;face.size=new Vector2(1,2);
            var entry=n.CreatePassage(data,face);
            var prop=n.AddProp(data.models,"device/Door",Side.Interior,entry.position);
            var doorSettings=(DoorSettings)prop.devices.Single();
            doorSettings.anchor=entry.id;
            foreach(var side in new[]{Side.Interior,Side.Exterior})
            {
                var button=n.AddProp(data.models,"device/Button",side,entry.position+Vector3.right);
                Assert.AreEqual(side,button.side);
                data.wires.Add(new Wire{source=button.devices.Single().id,output=Port.Pressed,
                    target=doorSettings.id,input=Port.Open,operation=Operation.Toggle});
            }
            var owner=root.AddComponent<StructureComponent>();
            owner.blueprint=data;
            owner.Generate();
            var node=owner.Instance.Nodes.Single();
            var door=owner.GetDevices<StructureDoorComponent>().Single();
            var exit=owner.Endpoint(node,Side.Exterior,entry.linkedId);
            var panel=exit.GetComponentInChildren<MeshRenderer>();
            Assert.True(panel.enabled);
            Assert.AreEqual(1,exit.GetComponentsInChildren<Collider>().Length);
            var buttons=owner.GetDevices<PanelControl>().ToArray();
            var outside=buttons.Single(c=>c.Prop.side==Side.Exterior);
            Assert.True(outside.transform.IsChildOf(owner.ExteriorNode(node)));
            Assert.IsEmpty(owner.Wiring.errors);
            outside.Interact(root);
            owner.StepWiring(.02f);
            Assert.True(door.Open);
            Assert.False(panel.enabled);
            Assert.True(exit.isOpen);
            owner.RefreshAnchors(node);
            exit=owner.Endpoint(node,Side.Exterior,entry.linkedId);
            Assert.True(exit.isOpen);
            Assert.False(exit.GetComponentInChildren<MeshRenderer>().enabled);
            buttons.Single(c=>c.Prop.side==Side.Interior).Interact(root);
            owner.StepWiring(.02f);
            Assert.False(door.Open);
            Assert.True(exit.GetComponentInChildren<MeshRenderer>().enabled);
            Assert.False(exit.isOpen);
        }
        finally {Object.DestroyImmediate(root);Object.DestroyImmediate(data.models);Object.DestroyImmediate(data);}
    }

    [Test] public void CameraLimitsAreLocal()
    {
        var c=new CaptureSettings{initial=new Vector3(20,10,0)};
        Assert.AreEqual(c.initial,c.Limit(new Vector3(-120,220,540)));
        c.lockY=false;
        Assert.AreEqual(new Vector3(20,150,0),c.Limit(new Vector3(-120,220,540)));
        c.lockX=false;
        Assert.AreEqual(new Vector3(-80,150,0),c.Limit(new Vector3(-120,220,540)));
    }
    [Test] public void CyclesRejected()
    {
        Wire Link(DeviceSettings a,DeviceSettings b)=>new(){source=a.id,target=b.id,input=Port.Active,output=Port.Active};
        var graph=Build(Link(lever,motor),Link(motor,lever));
        Assert.AreEqual(2,graph.errors.Count);
        Assert.IsEmpty(graph.inputs);
    }
    [Test] public void MigrateAndRemoveOnlyOwnedCuts()
    {
        var bp=AssetDatabase.LoadAssetAtPath<B>("Assets/Blueprints/Construction/NavigationDemo.asset").Copy();
        try
        {
            // Build the legacy case independently of the number of wells in the editable demo.
            var n=bp.AddNode();
            n.AddPart(bp.models,"room",default);
            var legacy=new Moonpool{water=AssetDatabase.LoadAssetAtPath<Liquid>("Assets/Blueprints/Liquids/Water.asset")};
            Assert.True(legacy.Apply(bp,n),legacy.Problem(bp,n));
            n.pools.Clear();
            var cut=n.Face(default,Vector3Int.down,Side.Interior);
            cut.id="";
            n.SetFace(bp,cut);
            typeof(B.Node).GetField("legacyPool",System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).SetValue(n,legacy);
            n.OnAfterDeserialize();
            var first=n.pools.Single();
            Assert.True(n.Face(first.cell,Vector3Int.down,Side.Interior).partial);
            n.AddPart(bp.models,n.Parts[0].type,Vector3Int.right);
            var other=new Moonpool{water=first.water,cell=Vector3Int.right};
            Assert.True(other.Apply(bp,n),other.Problem(bp,n));
            Assert.False(new Moonpool{water=first.water}.Apply(bp,n));
            Assert.AreEqual(4,n.access.Count);
            first.Remove(n);
            Assert.False(n.Face(first.cell,Vector3Int.down,Side.Interior).partial);
            Assert.True(n.Face(other.cell,Vector3Int.down,Side.Interior).partial);
            Assert.AreEqual(other.outerId,n.Peer(n.access.Single(a=>a.id==other.innerId)).id);
        }
        finally{Object.DestroyImmediate(bp);}
    }
    [Test] public void LocalMountAndClamp()
    {
        var m=new MountRules{customGrid=true,grid=Vector3.one,lockY=true,clampX=true,maximum=Vector3.one*.75f};
        Assert.AreEqual(new Vector3(.75f,0,2),m.Resolve(default,new Vector3(.9f,.8f,2.2f),0));
        var bp=AssetDatabase.LoadAssetAtPath<B>("Assets/Blueprints/Construction/NavigationDemo.asset").Copy();
        try
        {
            var n=bp.Nodes[0];
            var a=n.AddProp(bp.models,"device/Button",Side.Interior,default);
            var b=n.AddProp(bp.models,"device/Button",Side.Interior,Vector3.forward);
            b.mount.parent=a.id;
            Assert.False(n.CanMount(a,b));
            n.SetPropTransform(a.id,Vector3.up,Quaternion.identity,Vector3.one);
            Assert.AreEqual(Vector3.up+Vector3.forward,b.position);
            n.RemoveProp(a.id);
            Assert.IsTrue(string.IsNullOrEmpty(b.mount.parent));
        }
        finally{Object.DestroyImmediate(bp);}
    }
    // Keep the instrument regression independent of optional demo assets.
    static B InstrumentFixture()
    {
        var bp=ScriptableObject.CreateInstance<B>();
        bp.models=ScriptableObject.CreateInstance<ModelSet>();
        bp.models.parts.Add(new ModelSet.PartType{id="room",volume=79});
        var n=bp.AddNode();
        foreach(var cell in new[]{Vector3Int.zero,Vector3Int.right})
        {
            n.AddPart(bp.models,"room",cell);
            var well=new Moonpool{cell=cell,water=AssetDatabase.LoadAssetAtPath<Liquid>("Assets/Blueprints/Liquids/Water.asset")};
            Assert.True(well.Apply(bp,n),well.Problem(bp,n));
        }
        DeviceSettings Add(DeviceKind k)=>n.AddProp(bp.models,"device/"+k,Side.Interior,default).devices[0];
        var thrust=Add(DeviceKind.Thruster);
        var console=(ConsoleSettings)Add(DeviceKind.CommandConsole);
        var group=new ControllerGroup{actionName="Forward"};
        group.links.Add(new DeviceLink{target=thrust.id});
        console.groups.Add(group);
        Add(DeviceKind.Ballast);
        Add(DeviceKind.Camera);
        ((CaptureSettings)Add(DeviceKind.Camera)).lockY=false;
        Add(DeviceKind.Sonar);
        var key=Add(DeviceKind.Button);
        bp.wires.Add(new Wire{source=key.id,output=Port.Pressed,target=thrust.id,input=Port.Active,operation=Operation.Toggle});
        return bp;
    }
    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator DemoMassAndLocalCommand()
    {
        yield return new UnityEngine.TestTools.EnterPlayMode();
        var root=new GameObject("Rig");
        var fixture=InstrumentFixture();
        try
        {
            var owner=root.AddComponent<StructureComponent>();
            root.AddComponent<SubmarineComponent>();
            owner.blueprint=fixture;
            owner.Generate();
            var n=owner.Instance.Nodes.Single();
            Assert.AreEqual(2,n.pools.Count);
            Assert.AreEqual(2,owner.InteriorNode(n).GetComponentsInChildren<MoonpoolComponent>().Length);
            var t=owner.GetDevices<BallastComponent>().First();
            var hull=t.Body.GetComponent<StructuralHull>();
            var liquid=t.Body.GetComponent<LiquidInteractionComponent>();
            var volume=liquid.Volume;
            var mass=liquid.EffectiveMass;
            var center=t.Body.centerOfMass;
            t.Config.target=1;
            t.SendMessage("FixedUpdate");
            hull.SendMessage("FixedUpdate");
            Assert.Greater(t.Fill,0);
            Assert.AreEqual(mass+t.Mass,liquid.EffectiveMass,.05f);
            Assert.AreNotEqual(center,t.Body.centerOfMass);
            Assert.AreEqual(volume,liquid.Volume);
            owner.StepWiring(.02f);
            Assert.IsEmpty(owner.Wiring.errors);
            var motor=owner.GetDevices<PropulsionComponent>().First();
            var group=new ControllerGroup();
            group.links.Add(new DeviceLink{target=motor.Id,power=-.3f});
            using(var source=new CommandController(owner))
            {
                source.Drive(group,true);
                Assert.AreEqual(-.3f,motor.TargetPower);
            }
            Assert.Zero(motor.TargetPower);
            var console=owner.GetDevices<CommandConsoleComponent>().Single();
            var user=new GameObject("Operator");
            user.transform.SetParent(root.transform);
            user.transform.position=console.transform.position;
            var reader=user.AddComponent<PlayerInputReader>();
            var cursor=Cursor.lockState;
            console.Interact(user);
            Assert.True(reader.AtConsole);
            var forward=((ConsoleSettings)console.Settings).groups.First(g=>g.actionName=="Forward");
            console.Drive(forward,true);
            Assert.Greater(motor.TargetPower,0);
            console.Leave();
            Assert.Zero(motor.TargetPower);
            Assert.False(reader.AtConsole);
            Assert.AreEqual(cursor,Cursor.lockState);
            var sonar=owner.GetDevices<StructureSonarComponent>().Single();
            var echo=(EchoSettings)sonar.Settings;
            var mode=echo.display.ExpandedView;
            int points=sonar.Sensor.StoredPoints;
            sonar.spatial=false;
            var frame=sonar.Read();
            sonar.spatial=true;
            yield return new WaitForSecondsRealtime(.06f);
            Assert.AreSame(frame,sonar.Read());
            Assert.AreEqual(mode,echo.display.ExpandedView);
            Assert.AreEqual(points,sonar.Sensor.StoredPoints);
            Assert.False(sonar.Sensor.IsPinging);
            var button=owner.GetDevices<PanelControl>().Single(d=>d.Settings.kind==DeviceKind.Button);
            button.Interact(root);
            owner.StepWiring(.02f);
            Assert.False(motor.Operational);
            owner.StepWiring(.02f);
            Assert.False(motor.Operational);
            owner.InvalidateWiring();
            owner.StepWiring(.02f);
            Assert.False(motor.Operational);
            var cameras=owner.GetDevices<StructureCameraComponent>().ToArray();
            foreach(var camera in cameras) camera.Aim(Vector3.one*360);
            Assert.IsTrue(cameras.Any(c=>c.Target==Vector3.zero));
            Assert.IsTrue(cameras.Any(c=>c.Target.y==150));
            Assert.AreEqual(148,volume,.01f);
        }
        finally {Object.DestroyImmediate(root);Object.DestroyImmediate(fixture.models);Object.DestroyImmediate(fixture);}
        yield return new UnityEngine.TestTools.ExitPlayMode();
    }
}
