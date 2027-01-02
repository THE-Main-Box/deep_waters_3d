using UnityEngine;
using NUnit.Framework;
using Object=UnityEngine.Object;

public class PassageTests
{
    GameObject root;
    GameObject Make(string name,Vector3 position)
    {
        var go=new GameObject(name);
        go.transform.SetParent(root.transform,false);
        go.transform.localPosition=position;
        return go;
    }
    [SetUp] public void Setup()
    {
        root=new GameObject("Fixture");
        root.transform.position=Vector3.right*390;
    }
    [TearDown] public void TearDown()=>Object.DestroyImmediate(root);

    [TestCase(0f,.4f,true,true)]
    [TestCase(.9f,.4f,true,false)]
    [TestCase(1.05f,.4f,true,false)]
    [TestCase(0f,2.2f,true,false)]
    [TestCase(0f,.4f,false,false)]
    public void FastCrossingChecksBodyAndRim(float x,float width,bool open,bool accepted)
    {
        var a=Make("A",default).AddComponent<PortalComponent>();
        var b=Make("B",Vector3.right*15).AddComponent<PortalComponent>();
        b.sourceSpace=root.transform;
        var actor=Make("Box",new Vector3(x,0,2));
        actor.AddComponent<Rigidbody>();
        actor.AddComponent<BoxCollider>().size=new Vector3(width,.4f,.4f);
        var entity=actor.AddComponent<SpatialEntity>();
        void Call(Component c,string method)=>c.GetType().GetMethod(method,
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(c,null);
        try
        {
            Physics.SyncTransforms();
            Call(a,"OnEnable");Call(b,"OnEnable");Call(entity,"OnEnable");
            a.isOpen=open;
            a.Connect(b);
            actor.transform.localPosition=new Vector3(x,0,-2);
            Physics.SyncTransforms();
            Call(entity,"LateUpdate");
            Assert.AreEqual(accepted,entity.space==root.transform);
            if(!accepted) Assert.Greater(entity.Body.position.z,0);
        }
        finally {Call(entity,"OnDisable");Call(a,"OnDisable");Call(b,"OnDisable");}
    }

    [TestCase(false)]
    [TestCase(true)]
    public void PlayerCanRestOnRimSlideAndReverseWithoutLeavingBuffer(bool horizontal)
    {
        var a=Make("Entry",default).AddComponent<PortalComponent>();
        var b=Make("Exit",Vector3.right*15).AddComponent<PortalComponent>();
        a.transform.rotation=horizontal?Quaternion.Euler(-90,0,0):Quaternion.identity;
        b.transform.rotation=a.transform.rotation*Quaternion.Euler(0,180,0);
        b.sourceSpace=root.transform;
        a.size=b.size=new Vector2(2,2.4f);
        var actor=Make("Player",a.transform.forward*.08f);
        var cc=actor.AddComponent<CharacterController>();
        cc.height=1.8f;cc.radius=.35f;cc.skinWidth=.035f;
        var eye=new GameObject("Eye",typeof(Camera)).transform;
        eye.SetParent(actor.transform,false);
        eye.localPosition=horizontal?Vector3.zero:Vector3.up*.7f;
        var entity=actor.AddComponent<SpatialEntity>();
        void Call(Component c,string name)=>c.GetType().GetMethod(name,
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(c,null);
        void Step(Vector3 offset)
        {
            actor.transform.position+=offset;
            Physics.SyncTransforms();
            Call(entity,"LateUpdate");
        }
        try
        {
            Physics.SyncTransforms();
            Call(a,"OnEnable");Call(b,"OnEnable");Call(entity,"OnEnable");
            a.Connect(b);
            Step(-a.transform.forward*.09f);
            Assert.AreSame(b,entity.LastExit);
            var t=b.transform;
            Step(t.right*.7f);
            float edge=t.InverseTransformPoint(cc.bounds.center).x;
            Assert.AreEqual(1-cc.bounds.extents.x,edge,.001f);
            // Stay in contact for several seconds of simulated frames. A small
            // oscillation around the plane must not transfer or accumulate drift.
            Step(-t.forward*.01f);
            for(int i=0;i<360;i++)
            {
                Step(t.right*.003f+t.forward*(i%2==0?-.0005f:.0005f));
                Assert.AreSame(b.sourceSpace,entity.space);
                Assert.AreEqual(edge,t.InverseTransformPoint(cc.bounds.center).x,.001f);
            }
            Step(t.right*.01f+t.up*.04f+t.forward*.02f);
            var at=t.InverseTransformPoint(cc.bounds.center);
            Assert.AreEqual(.04f,at.y,.001f);
            Assert.AreEqual(.02f,at.z,.001f);
            Assert.AreSame(b,entity.LastExit);
            Step(-t.forward*.03f);
            Assert.AreSame(a,entity.LastExit,b.Failure);
            Assert.IsNull(entity.space);
            Assert.True(cc.enabled);
            if(horizontal)
            {
                // Emerged with the soles inside the normal skin allowance.
                actor.transform.position=a.transform.position+a.transform.forward*(cc.bounds.extents.y-.01f);
                Step(a.transform.right*.8f);
                Assert.Greater(a.transform.InverseTransformPoint(cc.bounds.center).x,.75f);
            }
        }
        finally {Call(entity,"OnDisable");Call(a,"OnDisable");Call(b,"OnDisable");}
    }

    [Test] public void GripUsesChildAndRestoresBody()
    {
        var hand=Make("Hand",default).AddComponent<PhysicsGrabComponent>();
        var box=Make("Cargo",Vector3.forward*2);
        var rb=box.AddComponent<Rigidbody>();
        var tag=box.AddComponent<Grabbable>();
        var child=Make("Handle",box.transform.localPosition);
        child.transform.SetParent(box.transform,true);
        child.AddComponent<BoxCollider>();
        var obstacle=Make("Wall",Vector3.forward).AddComponent<BoxCollider>();
        obstacle.size=new Vector3(1,1,.15f);
        Physics.SyncTransforms();
        Assert.False(hand.TryGrab());
        obstacle.enabled=false;
        rb.mass=1000;
        Assert.False(hand.TryGrab());
        rb.mass=2;
        tag.allowGrab=false;
        Assert.False(hand.TryGrab());
        tag.allowGrab=true;
        hand.preserveGravity=false;
        Assert.True(hand.TryGrab());
        Assert.AreSame(rb,hand.GrabbedRigidbody);
        Assert.False(rb.useGravity);
        hand.AdjustHoldDistance(500);
        Assert.AreEqual(hand.maximumHoldDistance,hand.CurrentHoldDistance);
        hand.SetRotationMode(true);
        hand.RotateGrabbedObject(Vector2.one*30);
        Assert.True(hand.IsRotationMode);
        hand.Release();
        Assert.True(rb.useGravity);
        Assert.AreEqual(2,rb.mass);
        Assert.False(hand.IsGrabbing);
    }

    [Test] public void CutLeavesOnlyRimAndSharesBoundary()
    {
        var data=ScriptableObject.CreateInstance<InternalExternalStructureBlueprint>();
        var set=ScriptableObject.CreateInstance<ModelSet>();
        data.models=set;
        set.parts.Add(new ModelSet.PartType{id="Room"});
        var n=data.AddNode();
        n.AddPart(set,"Room",default);
        n.AddPart(set,"Room",Vector3Int.up);
        var view=new StructureComponent.Representation(root.transform,Side.Exterior);
        try
        {
            var f=new FaceOpening{normal=Vector3Int.down,side=Side.Exterior,state=FaceState.Open,partial=true,size=new(2,2)};
            Assert.True(n.SetFace(data,f));
            view.Build(data,n);
            Physics.SyncTransforms();
            Assert.False(Physics.Raycast(root.transform.position,Vector3.down,2));
            Assert.True(Physics.Raycast(root.transform.position+Vector3.right*1.6f,Vector3.down,2));
            Assert.False(n.IsOpen(set,default,Vector3Int.up));
            f.normal=Vector3Int.up;f.side=Side.Interior;
            Assert.True(n.SetFace(data,f));
            Assert.True(n.IsOpen(set,Vector3Int.up,default));
            f.size=Vector2.one*6;
            Assert.False(n.SetFace(data,f));
        }
        finally {view.Dispose();Object.DestroyImmediate(data);Object.DestroyImmediate(set);}
    }
    [TestCase(0f)]
    [TestCase(90f)]
    [TestCase(32f)]
    public void ReversibleMapping(float pitch)
    {
        var a=Make("A",default).AddComponent<PortalComponent>();
        var b=Make("B",Vector3.right*18).AddComponent<PortalComponent>();
        a.transform.rotation=Quaternion.Euler(pitch,35,0);
        b.transform.rotation=Quaternion.Euler(-pitch,-145,0);
        a.Connect(b);
        var p=a.transform.TransformPoint(new Vector3(.3f,.2f,.7f));
        Assert.Less(Vector3.Distance(p,b.MapPoint(a.MapPoint(p))),.001f);
        Assert.Less(Vector3.Distance(a.Mapping*a.transform.forward,-b.transform.forward),.001f);
    }

    [TestCase(0f, 0f)]
    [TestCase(28f, 35f)]
    [TestCase(90f, 0f)]
    public void PlayerArrivesAtRenderedEyePose(float tilt,float roll)
    {
        var a=Make("A",default).AddComponent<PortalComponent>();
        var b=Make("B",Vector3.right*20).AddComponent<PortalComponent>();
        a.size=b.size=new Vector2(6,6);
        a.transform.rotation=Quaternion.Euler(tilt,180,roll);
        a.Connect(b);
        var actor=Make("Player",default);
        var controller=actor.AddComponent<CharacterController>();
        controller.height=1.8f;
        var eye=new GameObject("Eye",typeof(Camera)).transform;
        eye.SetParent(actor.transform,false);
        eye.localPosition=Vector3.up*.7f;
        eye.localRotation=Quaternion.Euler(-12,0,0);
        actor.transform.position=a.transform.position-a.transform.forward*.005f-eye.localPosition;
        var look=actor.AddComponent<PlayerLook>();
        const System.Reflection.BindingFlags instance=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        typeof(PlayerLook).GetMethod("Awake",instance).Invoke(look,null);
        var entity=actor.AddComponent<SpatialEntity>();
        typeof(SpatialEntity).GetMethod("OnEnable",instance).Invoke(entity,null);
        try
        {
            Physics.SyncTransforms();
            Vector3 expected=a.MapPoint(eye.position);
            Quaternion orientation=a.Mapping*eye.rotation;
            Assert.True(a.TryTransfer(entity),a.Failure);
            Assert.Less(Vector3.Distance(expected,eye.position),.001f);
            Assert.Less(Quaternion.Angle(orientation,eye.rotation),.1f);
        }
        finally { typeof(SpatialEntity).GetMethod("OnDisable",instance).Invoke(entity,null); }
    }

    [Test] public void TransferRejectsBlockerAndConvertsFrameMotion()
    {
        var a=Make("A",default).AddComponent<PortalComponent>();
        var b=Make("B",Vector3.right*15).AddComponent<PortalComponent>();
        b.transform.rotation=Quaternion.Euler(0,180,0);
        b.sourceSpace=b.transform.parent;
        b.referenceBody=b.gameObject.AddComponent<Rigidbody>();
        b.referenceBody.linearVelocity=Vector3.right*3;
        a.Connect(b);
        var cargo=Make("Cargo",Vector3.back*.1f);
        var rb=cargo.AddComponent<Rigidbody>();
        rb.linearVelocity=Vector3.back;
        cargo.AddComponent<BoxCollider>().size=Vector3.one*.4f;
        var e=cargo.AddComponent<SpatialEntity>();
        typeof(SpatialEntity).GetMethod("OnEnable",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(e,null);
        var wall=Make("Wall",Vector3.right*15).AddComponent<BoxCollider>();
        Physics.SyncTransforms();
        Assert.False(a.TryTransfer(e));
        Assert.IsNull(e.space);
        // The destination itself is empty, but the path crosses a thin divider.
        wall.transform.localPosition=Vector3.right*15+Vector3.back;
        wall.size=new Vector3(2,2,.02f);
        rb.position=a.transform.position+Vector3.back*2;
        Physics.SyncTransforms();
        Assert.False(a.TryTransfer(e));
        Assert.IsNull(e.space);
        wall.enabled=false;
        Assert.True(a.TryTransfer(e));
        Assert.AreEqual(b.sourceSpace,e.space);
        Assert.Less(Vector3.Distance(rb.linearVelocity,Vector3.right*3+Vector3.back),.001f);
        Assert.False(b.TryTransfer(e));
        typeof(SpatialEntity).GetMethod("OnDisable",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(e,null);
    }
    [TestCase(Side.Interior)]
    [TestCase(Side.Exterior)]
    public void FlushPoolSpansFourTilesWithoutSeams(Side side)
    {
        var data=ScriptableObject.CreateInstance<InternalExternalStructureBlueprint>();
        var water=ScriptableObject.CreateInstance<Liquid>();
        var set=ScriptableObject.CreateInstance<ModelSet>();
        var view=new StructureComponent.Representation(root.transform,side);
        try
        {
            set.parts.Add(new ModelSet.PartType{id="room"});
            data.models=set;
            var n=data.AddNode();
            var pool=new Moonpool{water=water,opening=new Vector2(2,2),deck=0,waterHeight=0};
            n.AddPart(set,"room",default);
            Assert.True(pool.Apply(data,n));
            var larger=JsonUtility.FromJson<Moonpool>(JsonUtility.ToJson(pool));
            larger.Resize(new Vector2Int(2,2),data.cellSize);
            Assert.False(larger.Apply(data,n));
            Assert.AreEqual(2,n.access.Count);
            n.AddPart(set,"room",Vector3Int.forward);
            n.AddPart(set,"room",Vector3Int.right);
            n.AddPart(set,"room",new Vector3Int(1,0,1));
            Assert.True(larger.Apply(data,n),larger.Problem(data,n));
            Assert.AreEqual(2,n.access.Count);
            Assert.AreEqual(new Vector3(2,-1.5f,2),n.access[0].position);
            Assert.AreEqual(n.access[0].position,n.access[1].position);
            Assert.AreEqual(new Vector2(6,6),n.access[0].dimensions);
            view.Build(data,n);
            Physics.SyncTransforms();
            var center=root.transform.position+new Vector3(2,0,2);
            Assert.False(Physics.Raycast(center,Vector3.down,2));
            Assert.False(Physics.Raycast(center+Vector3.forward*2,Vector3.down,2));
            Assert.True(Physics.Raycast(center+Vector3.right*3.5f,Vector3.down,2));
            var well=Make("Well",default).AddComponent<MoonpoolComponent>();
            well.Build(larger,data.cellSize);
            Physics.SyncTransforms();
            Assert.AreEqual(-1.5f,well.Region.SurfaceHeight,.001f);
            Assert.True(n.RemovePart(Vector3Int.right));
            Assert.IsEmpty(n.access);
            Assert.AreEqual(FaceState.Automatic,n.Face(default,Vector3Int.down,side).state);
        }
        finally {view.Dispose();Object.DestroyImmediate(data);Object.DestroyImmediate(set);Object.DestroyImmediate(water);}
    }

    [Test] public void MoonpoolPairsAndRemovesExactlyOneWell()
    {
        var data=ScriptableObject.CreateInstance<InternalExternalStructureBlueprint>();
        var water=ScriptableObject.CreateInstance<Liquid>();
        var set=ScriptableObject.CreateInstance<ModelSet>();
        try
        {
            set.parts.Add(new ModelSet.PartType{id="room"});
            data.models=set;
            var n=data.AddNode();
            n.AddPart(set,"room",default);
            var pool=new Moonpool{water=water,opening=new Vector2(10,10)};
            Assert.False(pool.Apply(data,n));
            Assert.IsEmpty(n.access);
            pool.opening=new Vector2(2,2);
            Assert.True(pool.Apply(data,n));
            var id=pool.innerId;
            n.access[0].open=false;
            Assert.False(n.RemoveAnchor(n.access[0]));
            Assert.True(pool.Apply(data,n));
            Assert.False(n.access[0].open);
            Assert.AreEqual(id,pool.innerId);
            Assert.AreEqual(2,n.access.Count);
            Assert.AreEqual(n.access[0].id,n.access[1].linkedId);
            Assert.AreEqual(n.access[1].id,n.access[0].linkedId);
            Assert.True(n.Face(default,Vector3Int.down,Side.Interior).partial);
            Assert.True(n.Face(default,Vector3Int.down,Side.Exterior).partial);
            pool.Remove(n);
            Assert.IsEmpty(n.access);
            Assert.AreEqual(FaceState.Automatic,n.Face(default,Vector3Int.down,Side.Exterior).state);
        }
        finally {Object.DestroyImmediate(data);Object.DestroyImmediate(water);Object.DestroyImmediate(set);}
    }
}
