using NUnit.Framework;
using UnityEditor.UIElements;
using UnityEngine.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;

public class WorldGenerationTests
{
    WorldProfile profile;
    [SetUp] public void Setup()
    {
        profile=ScriptableObject.CreateInstance<WorldProfile>();
        profile.algorithm=ScriptableObject.CreateInstance<NoiseTerrainAlgorithm>();
        profile.dimensions=new(2,2);
        profile.resolution=33;
    }
    [TearDown] public void Cleanup()
    {
        Object.DestroyImmediate(profile.algorithm);
        Object.DestroyImmediate(profile);
    }

    [Test] public void OrderIndependentWithSharedEdges()
    {
        var a=new WorldGenerator(profile);
        var first=a.GenerateChunk(default);
        var right=a.GenerateChunk(Vector2Int.right);
        var top=a.GenerateChunk(Vector2Int.up);
        var b=new WorldGenerator(profile);
        CollectionAssert.AreEqual(top,b.GenerateChunk(Vector2Int.up));
        CollectionAssert.AreEqual(right,b.GenerateChunk(Vector2Int.right));
        CollectionAssert.AreEqual(first,b.GenerateChunk(default));
        for(int i=0;i<33;i++)
        {
            Assert.AreEqual(first[i,32],right[i,0]);
            Assert.AreEqual(first[32,i],top[0,i]);
        }
        profile.seed="other";
        CollectionAssert.AreNotEqual(first,new WorldGenerator(profile).GenerateChunk(default));
        Assert.AreEqual(SeedProvider.Parse("003"),SeedProvider.Parse("3"));
        Assert.AreNotEqual(SeedProvider.Derive(4,"a",1,2,0),SeedProvider.Derive(4,"a",1,2,1));
        Assert.AreNotEqual(SeedProvider.Derive(4,"a",1,2),SeedProvider.Derive(4,"b",1,2));
    }

    [Test] public void RejectInvalidGridAndOutside()
    {
        var generator=new WorldGenerator(profile);
        foreach(var cell in new[]{Vector2Int.left,Vector2Int.down,new Vector2Int(2,0),new Vector2Int(0,2)})
            Assert.Throws<System.ArgumentOutOfRangeException>(()=>generator.GenerateChunk(cell));
        profile.resolution=128;
        Assert.NotNull(profile.Problem());
        profile.resolution=4097;
        Assert.NotNull(profile.Problem());
        profile.dimensions=Vector2Int.zero;
        Assert.NotNull(profile.Problem());
    }

    [Test] public void LoaderReleasesOnlyItsOwnTerrain()
    {
        var other=new GameObject("World Terrain [0, 0]");
        using var loader=new WorldLoader();
        try
        {
            for(int i=0;i<2;i++)
            {
                loader.Load(new WorldGenerator(profile),Vector3.one,SceneManager.GetActiveScene());
                var tile=loader.At(0,0);
                var data=tile.terrainData;
                Assert.AreEqual(4,loader.Count);
                Assert.AreEqual(new Vector3(257,-219,257),loader.At(1,1).transform.position);
                Assert.AreSame(loader.At(1,0),tile.rightNeighbor);
                Assert.AreSame(loader.At(0,1),tile.topNeighbor);
                Assert.AreSame(data,tile.GetComponent<TerrainCollider>().terrainData);
                Assert.AreEqual(data.GetHeights(32,0,1,33),loader.At(1,0).terrainData.GetHeights(0,0,1,33));
                loader.Dispose();
                Assert.False(tile);
                Assert.False(data);
                Assert.True(other);
                Assert.Zero(loader.Count);
            }
        }
        finally {Object.DestroyImmediate(other);}
    }

    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator EditorBuildsItsControls()
    {
        var window=ScriptableObject.CreateInstance<WorldEditorWindow>();
        try
        {
            window.ShowUtility();
            yield return null;
            var root=window.rootVisualElement;
            root.Q<ObjectField>().value=profile;
            yield return null;
            Assert.AreEqual(2,root.Query<InspectorElement>().ToList().Count);
            var folds=root.Query<Foldout>().ToList();
            Assert.True(folds.Exists(f=>f.text=="Assets"));
            Assert.True(folds.Exists(f=>f.text=="Props"));
            root.Q<ObjectField>().value=null;
            yield return null;
            Assert.Zero(root.Query<InspectorElement>().ToList().Count);
        }
        finally {window.Close();}
    }
}

public class WorldGenerationTestsRuntime
{
    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator PropsRegenerateAndReleaseDuringPlay()
    {
        yield return new UnityEngine.TestTools.EnterPlayMode();
        var root=new GameObject("Prop lifecycle");
        var world=ScriptableObject.CreateInstance<WorldProfile>();
        world.dimensions=Vector2Int.one;
        world.resolution=33;
        world.chunkSize=32;
        world.algorithm=ScriptableObject.CreateInstance<NoiseTerrainAlgorithm>();
        world.generateProps=true;
        world.props=ScriptableObject.CreateInstance<PropProfile>();
        world.props.density=22;
        world.props.library=ScriptableObject.CreateInstance<AssetLibrary>();
        var asset=ScriptableObject.CreateInstance<AssetDefinition>();
        asset.generator=ScriptableObject.CreateInstance<GeologyGenerator>();
        world.props.library.assets=new[]{asset};
        world.props.rules=new[]{new PropRule{asset=asset}};
        var manager=root.AddComponent<WorldManager>();
        try
        {
            manager.Generate(world);
            Assert.IsNotEmpty(manager.Props);
            var first=manager.Props[0];
            var mesh=first.instance.GetComponent<MeshFilter>().sharedMesh;
            var point=first.Position;
            manager.RegenerateProps();
            Assert.False(first.instance.activeInHierarchy);
            yield return null;
            Assert.False(first.instance);
            Assert.False(mesh);
            Assert.AreEqual(first.id,manager.Props[0].id);
            Assert.AreEqual(point,manager.Props[0].Position);
            var next=manager.Props[0].instance;
            manager.ClearProps();
            yield return null;
            Assert.False(next);
            Assert.AreEqual(1,manager.LoadedChunks);
        }
        finally
        {
            manager.Clear();
            foreach(var obj in new Object[]{root,asset.generator,asset,world.props.library,world.props,world.algorithm,world})
                Object.Destroy(obj);
        }
        yield return new UnityEngine.TestTools.ExitPlayMode();
    }

    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator ConnectedWaterStaysWetAtOpticalBoundary()
    {
        yield return new UnityEngine.TestTools.EnterPlayMode();
        var data=ScriptableObject.CreateInstance<WorldProfile>();
        data.algorithm=ScriptableObject.CreateInstance<NoiseTerrainAlgorithm>();
        data.resolution=33;
        data.dimensions=new(2,1);
        data.chunkSize=32;
        data.generateLiquids=true;
        var water=ScriptableObject.CreateInstance<Liquid>();
        var visual=ScriptableObject.CreateInstance<Liquid>();
        visual.waterTint=Color.red;
        data.liquids=new[]{new WaterVolume{liquid=water}};
        data.overrides=new[]{new ChunkSettings{cell=Vector2Int.right,replaceLiquids=true,
            liquids=new[]{new WaterVolume{liquid=water,visualOverride=visual}}}};
        var origin=new Vector3(3000,1000,3000);
        var loader=new WorldLoader();
        var probe=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        try
        {
            loader.Load(new WorldGenerator(data),origin,SceneManager.GetActiveScene());
            Assert.AreEqual(2,loader.Regions.Count);
            Assert.AreEqual(probe.scene,loader.Regions[0].gameObject.scene);
            Assert.AreEqual(probe.scene,loader.At(0,0).gameObject.scene);
            var rb=probe.AddComponent<Rigidbody>();
            rb.constraints=RigidbodyConstraints.FreezeAll;
            var item=probe.AddComponent<LiquidInteractionComponent>();
            item.SetVolume(1);
            int entered=0,exited=0;
            item.EnteredLiquid+=()=>entered++;
            item.ExitedLiquid+=()=>exited++;
            foreach(float x in new[]{30f,32f,34f})
            {
                probe.transform.position=origin+new Vector3(x,-2,16);
                Physics.SyncTransforms();
                double before=Time.fixedTimeAsDouble;
                while(Time.fixedTimeAsDouble-before<Time.fixedDeltaTime*1.5) yield return null;
                var region=loader.Regions[x<=32?0:1];
                Assert.AreSame(water,region.Owner.liquid);
                Assert.AreSame(water,item.CurrentLiquid,$"x={x} body={rb.position} region={region.Bounds} contact={item.ContactCount(region)} fraction={item.CachedSubmersionFraction}");
                Assert.AreEqual(1,item.CachedSubmersionFraction,.001f);
                Assert.AreEqual(water.density*Physics.gravity.magnitude,item.BuoyancyForce.magnitude,1);
            }
            Assert.AreEqual(1,entered);
            Assert.Zero(exited);
            loader.Dispose();
            float clearedAt=Time.fixedTime;
            while(Time.fixedTime==clearedAt) yield return null;
            Assert.AreEqual(1,exited);
        }
        finally
        {
            loader.Dispose();
            Object.Destroy(probe);
            Object.Destroy(water);Object.Destroy(visual);
            Object.Destroy(data.algorithm);Object.Destroy(data);
        }
        yield return new UnityEngine.TestTools.ExitPlayMode();
    }

    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator ManagerCreatesCollidableTerrainAndReleasesOnDisable()
    {
        yield return new UnityEngine.TestTools.EnterPlayMode();
        var go=new GameObject("World test");
        var data=ScriptableObject.CreateInstance<WorldProfile>();
        data.algorithm=ScriptableObject.CreateInstance<NoiseTerrainAlgorithm>();
        data.resolution=33;
        data.dimensions=Vector2Int.one;
        go.SetActive(false);
        go.transform.position=new Vector3(3000,1000,3000);
        var manager=go.AddComponent<WorldManager>();
        manager.profile=data;
        var start=go.transform.position+new Vector3(64,10,64);
        try
        {
            go.SetActive(true);
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(1,manager.LoadedChunks);
            Assert.True(Physics.Raycast(start,Vector3.down,out var hit,240));
            Assert.IsInstanceOf<TerrainCollider>(hit.collider);
            manager.Generate(data);
            yield return null;
            Assert.AreEqual(1,manager.LoadedChunks);
            go.SetActive(false);
            yield return null;
            Assert.Zero(manager.LoadedChunks);
            Assert.False(Physics.Raycast(start,Vector3.down,240));
        }
        finally
        {
            Object.Destroy(go);
            Object.Destroy(data.algorithm);
            Object.Destroy(data);
        }
        yield return new UnityEngine.TestTools.ExitPlayMode();
    }
}
