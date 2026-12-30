using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using B=InternalExternalStructureBlueprint;

public class ConstructionTests
{
    B data;
    ModelSet set;
    B.Node node;
    [SetUp] public void Setup()
    {
        set=ScriptableObject.CreateInstance<ModelSet>();
        set.parts.Add(new ModelSet.PartType{id="a"});
        set.props.Add(new ModelSet.PropType{id="p"});
        data=ScriptableObject.CreateInstance<B>();
        data.models=set;
        node=data.AddNode();
    }
    [TearDown] public void Cleanup()
    {
        Object.DestroyImmediate(data);
        Object.DestroyImmediate(set);
    }
    [Test] public void Masks()
    {
        var dirs=new[]{Vector3Int.forward,Vector3Int.right,Vector3Int.back,Vector3Int.left};
        for(int mask=0;mask<16;mask++)
        {
            var n=data.AddNode();
            n.AddPart(set,"a",default);
            for(int i=0;i<4;i++) if((mask&1<<i)!=0) n.AddPart(set,"a",dirs[i]);
            Assert.AreEqual((Ports)mask,n.GetConnections(set,default));
        }
    }
    [Test] public void AtomicFootprint()
    {
        set.parts[0].footprint.Add(Vector3Int.right);
        var part=node.AddPart(set,"a",default,1);
        Assert.AreSame(part,node.GetPart(Vector3Int.back));
        Assert.IsNull(node.AddPart(set,"a",Vector3Int.left));
        Assert.IsNull(node.GetPart(Vector3Int.left));
        Assert.IsTrue(node.RemovePart(Vector3Int.back));
        Assert.IsNull(node.GetPart(default));
    }
    [Test] public void GeometryAndIsolation()
    {
        node.AddPart(set,"a",default);
        node.AddPart(set,"a",Vector3Int.right);
        var p=node.AddProp(set,"p",Side.Interior,Vector3.one);
        var view=new StructureComponent.Representation(null,Side.Interior);
        var hull=new StructureComponent.Representation(null,Side.Exterior);
        var copy=data.Copy();
        try
        {
            var n=copy.Nodes[0];
            view.Build(copy,n); hull.Build(copy,n);
            int Faces(StructureComponent.Representation r)=>r.root.GetComponent<MeshFilter>().sharedMesh.vertexCount/4;
            Assert.AreEqual(10,Faces(hull));
            Assert.AreEqual(10,Faces(view));
            var obj=view.Prop(p.id);
            n.SetInternalConnection(set,Vector3Int.right,default,false);
            view.Build(copy,n);
            Assert.AreEqual(12,Faces(view));
            n.AddPart(set,"a",Vector3Int.up);
            Assert.False(n.IsOpen(set,default,Vector3Int.up));
            n.AddVerticalConnection(set,default);
            Assert.True(n.IsOpen(set,Vector3Int.up,default));
            n.RemoveVerticalConnection(set,default);
            Assert.False(n.IsOpen(set,default,Vector3Int.up));
            n.SetPropTransform(p.id,Vector3.up,Quaternion.identity,Vector3.one*2);
            view.Build(copy,n);
            Assert.AreSame(obj,view.Prop(p.id));
            Assert.AreEqual(Vector3.up,obj.localPosition);
            Assert.AreEqual(Vector3.one,p.position);
            Assert.AreEqual(2,node.Parts.Count);
        }
        finally { view.Dispose(); hull.Dispose(); Object.DestroyImmediate(copy); }
    }
    [Test] public void DemoLoads()
    {
        var asset=AssetDatabase.LoadAssetAtPath<B>("Assets/Blueprints/Construction/AntiqueSubDemo.asset");
        Assert.NotNull(asset);
        Assert.NotNull(asset.models);
        foreach(var n in asset.Nodes)
            foreach(var p in n.Parts)
            {
                Assert.NotNull(asset.models.Part(p.type));
                Assert.AreSame(p,n.GetPart(p.anchor));
            }
    }

    [Test] public void UndoAndRedoRestoreIndex()
    {
        Undo.IncrementCurrentGroup();
        Undo.RegisterCompleteObjectUndo(data,"Add room");
        node.AddPart(set,"a",Vector3Int.up);
        Undo.IncrementCurrentGroup();
        Undo.PerformUndo();
        Assert.IsNull(data.Nodes[0].GetPart(Vector3Int.up));
        Undo.PerformRedo();
        Assert.NotNull(data.Nodes[0].GetPart(Vector3Int.up));
        Undo.ClearUndo(data);
    }

    [Test] public void SeparateFramesAndInstances()
    {
        node.AddPart(set,"a",default);
        var go=new GameObject();
        var other=new GameObject();
        var origin=new GameObject();
        try
        {
            origin.transform.position=Vector3.forward*100;
            var a=go.AddComponent<StructureComponent>();
            var b=other.AddComponent<StructureComponent>();
            a.blueprint=b.blueprint=data;
            a.exteriorOrigin=origin.transform;
            a.Generate();
            b.Generate();
            var n=a.Instance.Nodes[0];
            Assert.AreEqual(Vector3.zero,a.InteriorNode(n).position);
            Assert.AreEqual(origin.transform.position,a.ExteriorNode(n).position);
            n.RemovePart(default);
            a.RebuildNode(n);
            Assert.NotNull(b.Instance.Nodes[0].GetPart(default));
            Assert.NotNull(node.GetPart(default));
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(other);
            Object.DestroyImmediate(origin);
        }
    }

    [Test] public void CompoundPropOwnershipAndRemoval()
    {
        var prefab=new GameObject("Equipment");
        var a=GameObject.CreatePrimitive(PrimitiveType.Cube);
        a.transform.SetParent(prefab.transform);
        var b=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        b.transform.SetParent(a.transform);
        b.transform.localPosition=Vector3.right*2;
        set.props[0].prefab=prefab;
        var p=node.AddProp(set,"p",Side.Both,Vector3.zero);
        var view=new StructureComponent.Representation(null,Side.Exterior);
        try
        {
            view.Build(data,node);
            var root=view.Prop(p.id);
            var children=root.GetComponentsInChildren<Collider>();
            Assert.AreEqual(2,children.Length);
            foreach(var c in children) Assert.AreEqual(p.id,view.OwnerOf(c.transform));
            Assert.IsNull(view.OwnerOf(prefab.transform));
            view.RemoveVisual(p.id);
            Assert.IsTrue(root==null);
            Assert.IsNull(view.Prop(p.id));
        }
        finally {view.Dispose();Object.DestroyImmediate(prefab);}
    }

    [TestCase(0,0,1)]
    [TestCase(1,0,0)]
    [TestCase(0,-1,0)]
    public void PairedOpeningMatchesLocalPosition(int x,int y,int z)
    {
        node.AddPart(set,"a",default);
        var face=new FaceOpening{normal=new Vector3Int(x,y,z),state=FaceState.Open,
            partial=true,size=Vector2.one,offset=new Vector2(.2f,-.2f)};
        var a=node.CreatePassage(data,face);
        Assert.NotNull(a);
        var b=node.Peer(a);
        Assert.True(node.PositionsLinked(a));
        Assert.AreEqual(face.Point(data.cellSize),b.position);
        Assert.True(node.Face(default,face.normal,Side.Exterior).partial);
        Assert.Less(Vector3.Dot(a.rotation*Vector3.forward,b.rotation*Vector3.forward),-.999f);
        Assert.Null(node.CreatePassage(data,face));
        node.MoveAnchor(b,Vector3.left);
        Assert.AreEqual(Vector3.left,a.position);
        a.matchPosition=false;
        node.MoveAnchor(a,Vector3.right);
        Assert.AreEqual(Vector3.left,b.position);
        a.matchPosition=true;
        Assert.False(node.PositionsLinked(a));
    }

    [Test] public void WindowPropLifecycle()
    {
        if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.Ignore("Opening Scene View requires a graphics device.");
        var source=AssetDatabase.LoadAssetAtPath<B>("Assets/Blueprints/Construction/AntiqueSubDemo.asset");
        var path=AssetDatabase.GenerateUniqueAssetPath("Assets/ConstructionEditTest.asset");
        var asset=Object.Instantiate(source);
        // Build the test layout independently of the user's editable construction.
        var testNode=asset.AddNode();
        while(asset.Nodes[0]!=testNode) asset.RemoveNode(asset.Nodes[0]);
        var lower=new Vector3Int(4,0,0);
        testNode.AddPart(asset.models,"room",lower);
        testNode.AddPart(asset.models,"room",lower+Vector3Int.up);
        testNode.AddVerticalConnection(asset.models,lower);
        var entrance=new B.Access{portal=true};
        var exit=new B.Access{portal=true,side=Side.Exterior,linkedId=entrance.id};
        entrance.linkedId=exit.id;
        testNode.access.Add(entrance);
        testNode.access.Add(exit);
        testNode.AddProp(asset.models,"crate",Side.Interior,Vector3.zero);
        var p=testNode.AddProp(asset.models,"crate",Side.Both,new Vector3(2,3,4));
        string id=p.id;
        AssetDatabase.CreateAsset(asset,path);
        var w=ScriptableObject.CreateInstance<ConstructionWindow>();
        bool editing=EditorGUIUtility.editingTextField;
        bool Key(KeyCode code,bool ctrl=false)
        {
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            return w.Shortcut(new Event{type=EventType.KeyDown,keyCode=code,control=ctrl});
        }
        try
        {
            w.Load(asset);
            EditorGUIUtility.editingTextField=false;
            var n=w.Draft.Nodes[0];
            var root=w.Interior.Prop(id);
            var panel=w.Interior.root.GetComponentInChildren<BoxCollider>();
            var child=root.GetChild(0);
            Assert.True(w.PickProp(child.gameObject,default));
            Assert.AreEqual(id,w.Prop.id);
            Assert.True(Key(KeyCode.Escape));
            Assert.Null(w.Prop);
            w.SelectProp(n.GetProp(id));
            w.ChangeProp(Vector3.right,Quaternion.Euler(10,20,30),Vector3.one*2);
            Assert.AreEqual(Vector3.right,root.localPosition);
            Assert.AreEqual(Vector3.one*2,w.Exterior.Prop(id).localScale);
            Assert.Less(Quaternion.Angle(root.localRotation,Quaternion.Euler(10,20,30)),.1f);
            Assert.True(Key(KeyCode.D,true));
            string duplicate=w.Prop.id;
            Assert.AreNotEqual(id,duplicate);
            Assert.AreEqual(Vector3.right,w.Prop.position);
            EditorGUIUtility.editingTextField=true;
            Assert.False(Key(KeyCode.Delete));
            EditorGUIUtility.editingTextField=false;
            Assert.True(Key(KeyCode.Backspace));
            Assert.IsNull(w.Prop);
            Assert.IsNull(w.Draft.Nodes[0].GetProp(duplicate));
            Assert.IsNull(w.Interior.Prop(duplicate));
            Assert.IsNull(w.Exterior.Prop(duplicate));
            Undo.IncrementCurrentGroup();
            Undo.PerformUndo();
            Assert.NotNull(w.Interior.Prop(duplicate));
            Assert.NotNull(w.Exterior.Prop(duplicate));
            Undo.PerformRedo();
            Assert.IsNull(w.Exterior.Prop(duplicate));
            Assert.IsTrue(panel && panel==w.Interior.root.GetComponentInChildren<BoxCollider>());
            Assert.AreSame(root,w.Interior.Prop(id));
            w.SelectProp(w.Draft.Nodes[0].GetProp(id));
            Assert.True(Key(KeyCode.Delete));
            Assert.IsNull(w.Interior.Prop(id));
            Assert.IsNull(w.Exterior.Prop(id));
            w.SelectProp(w.Draft.Nodes[0].Props[0]);
            string buttonId=w.Prop.id;
            w.DeleteSelection();
            Assert.IsNull(w.Prop);
            w.Interior.Build(w.Draft,w.Draft.Nodes[0]);
            Assert.IsNull(w.Interior.Prop(id));
            w.SelectAnchor(w.Draft.Nodes[0].access[0]);
            Assert.True(Key(KeyCode.Delete));
            Assert.AreEqual(1,w.Draft.Nodes[0].access.Count);
            Assert.IsTrue(string.IsNullOrEmpty(w.Draft.Nodes[0].access[0].linkedId));
            Undo.IncrementCurrentGroup();
            Undo.PerformUndo();
            Assert.AreEqual(2,w.Draft.Nodes[0].access.Count);
            Undo.PerformRedo();
            Assert.AreEqual(1,w.Draft.Nodes[0].access.Count);
            w.SelectAnchor(w.Draft.Nodes[0].access[0]);
            Assert.True(Key(KeyCode.Backspace));
            w.SaveChanges();
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            var saved=AssetDatabase.LoadAssetAtPath<B>(path);
            Assert.IsEmpty(saved.Nodes[0].access);
            Assert.True(saved.Nodes[0].IsOpen(saved.models,lower,lower+Vector3Int.up));
            foreach(var removed in new[]{id,duplicate,buttonId})
                Assert.IsNull(saved.Nodes[0].GetProp(removed));
        }
        finally
        {
            EditorGUIUtility.editingTextField=editing;
            Object.DestroyImmediate(w);
            AssetDatabase.DeleteAsset(path);
        }
    }
}
