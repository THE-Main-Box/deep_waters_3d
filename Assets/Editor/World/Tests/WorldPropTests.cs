using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class WorldPropTests
{
    readonly List<Object> temporary=new();
    T Own<T>(T item) where T:Object {temporary.Add(item);return item;}
    T Asset<T>() where T:ScriptableObject=>Own(ScriptableObject.CreateInstance<T>());
    WorldProfile world;
    WorldGenerator generator;
    WorldLoader loader;
    AssetDefinition stone;
    GeologyGenerator geology;
    PropRule rule;
    [SetUp] public void Setup()
    {
        world=Asset<WorldProfile>();
        world.algorithm=Asset<NoiseTerrainAlgorithm>();
        world.dimensions=new(2,1);world.chunkSize=32;world.resolution=33;
        world.props=Asset<PropProfile>();
        world.props.library=Asset<AssetLibrary>();
        world.props.density=120;
        stone=Asset<AssetDefinition>();
        stone.tags=new[]{"stone"};
        stone.generator=geology=Asset<GeologyGenerator>();
        stone.variants=2;
        world.props.library.assets=new[]{stone};
        world.props.rules=new[]{rule=new PropRule{spacing=5,tag="stone"}};
        world.generateProps=true;
        loader=new WorldLoader();
    }
    void Load()
    {
        generator=new WorldGenerator(world);
        loader.Load(generator,new Vector3(-16,0,0),SceneManager.GetActiveScene());
    }
    [TearDown] public void Cleanup()
    {
        loader.Dispose();
        for(int i=temporary.Count-1;i>=0;i--) if(temporary[i]) Object.DestroyImmediate(temporary[i]);
        temporary.Clear();
    }

    [TestCase(GeologyShape.Rock)]
    [TestCase(GeologyShape.Formation)]
    [TestCase(GeologyShape.Column)]
    public void DeterministicGeometry(GeologyShape shape)
    {
        geology.shape=shape;
        var mesh=Own(new Mesh());
        stone.BuildVariant(mesh,0);
        var vertices=mesh.vertices;
        var normals=mesh.normals;
        var uv=mesh.uv;
        Assert.AreEqual(vertices.Length,uv.Length);
        Assert.AreEqual(vertices.Length,normals.Length);
        for(int i=0;i<vertices.Length;i+=3)
        {
            var normal=Vector3.Cross(vertices[i+1]-vertices[i],vertices[i+2]-vertices[i]);
            Assert.Greater(Vector3.Dot(normal,normals[i]),0);
            Assert.AreEqual(1,normals[i].magnitude,.001f);
            Assert.Greater(Mathf.Abs(Vector3.Cross(uv[i+1]-uv[i],uv[i+2]-uv[i]).z),0);
        }
        stone.BuildVariant(mesh,0);
        CollectionAssert.AreEqual(vertices,mesh.vertices);
        stone.BuildVariant(mesh,1);
        CollectionAssert.AreNotEqual(vertices,mesh.vertices);
    }

    [Test] public void OrderSpacingAndCacheLifetime()
    {
        world.props.clustering=.45f;
        Load();
        var positions=loader.Props.Select(p=>p.Position).ToArray();
        Assert.Greater(positions.Length,5);
        Assert.AreEqual(2,loader.Props.Select(p=>p.cell).Distinct().Count());
        var alternative=new PropDistribution(loader,generator);
        alternative.Collect(Vector2Int.right);
        alternative.Collect(default);
        alternative.Collect(default);
        CollectionAssert.AreEqual(positions,alternative.Resolve().Select(c=>c.position).ToArray());
        var meshes=new HashSet<Mesh>();
        var materials=new HashSet<Material>();
        foreach(var p in loader.Props)
        {
            Assert.True(p.HasTag("stone"));
            Assert.True(p.instance.GetComponent<BoxCollider>());
            Assert.True(p.instance.transform.IsChildOf(loader.At(p.cell.x,p.cell.y).transform));
            meshes.Add(p.instance.GetComponent<MeshFilter>().sharedMesh);
            materials.Add(p.instance.GetComponent<MeshRenderer>().sharedMaterial);
            foreach(var q in loader.Props)
            {
                if(p.id==q.id) continue;
                var delta=p.Position-q.Position;
                Assert.GreaterOrEqual(delta.x*delta.x+delta.z*delta.z,25);
            }
        }
        Assert.LessOrEqual(meshes.Count,2);
        Assert.AreEqual(1,materials.Count);
        var terrain=loader.At(0,0);
        loader.RegenerateProps();
        Assert.AreSame(terrain,loader.At(0,0));
        CollectionAssert.AreEqual(positions,loader.Props.Select(p=>p.Position).ToArray());
        Assert.True(meshes.All(m=>!m));
        Assert.True(materials.All(m=>!m));
        world.generateProps=false;
        loader.RegenerateProps();
        Assert.Zero(loader.Props.Count);
    }

    [Test] public void SurfaceSlopeAndWaterFilters()
    {
        var s=Asset<SurfaceDefinition>();
        var texture=Own(new SurfaceTexture{resolution=32}.Generate());
        s.layer=Own(new TerrainLayer{diffuseTexture=texture});
        world.surfaces=Asset<SurfaceProfile>();
        world.surfaces.library=Asset<SurfaceLibrary>();
        world.surfaces.library.surfaces=new[]{s};
        world.surfaces.rules=new[]{new SurfaceRule{surface=s}};
        world.generateLiquids=true;
        world.liquids=new[]{new WaterVolume{liquid=Asset<Liquid>()}};
        rule.water=WaterFilter.Submerged;
        rule.surfaces=new[]{s};
        Load();
        Assert.IsNotEmpty(loader.Props);
        var region=loader.Regions[0];
        var layer=loader.At(0,0).terrainData.terrainLayers[0];
        rule.water=WaterFilter.Dry;
        loader.RegenerateProps();
        Assert.IsEmpty(loader.Props);
        rule.water=WaterFilter.Any;
        rule.slope=new(90,90);
        loader.RegenerateProps();
        Assert.IsEmpty(loader.Props);
        rule.slope=new(0,90);
        rule.surfaces=new[]{Asset<SurfaceDefinition>()};
        loader.RegenerateProps();
        Assert.IsEmpty(loader.Props);
        Assert.AreSame(region,loader.Regions[0]);
        Assert.AreSame(layer,loader.At(0,0).terrainData.terrainLayers[0]);
    }

    [Test] public void PersistentMeshesAndPrefabSurviveClear()
    {
        string path=AssetDatabase.GenerateUniqueAssetPath("Assets/StoneFixture.asset");
        string prefab=AssetDatabase.GenerateUniqueAssetPath("Assets/StoneFixture.prefab");
        try
        {
            var mesh=new Mesh();
            stone.BuildVariant(mesh,0);
            AssetDatabase.CreateAsset(mesh,path);
            stone.source=AssetSource.SavedMeshes;
            stone.meshes=new[]{mesh};
            Load();
            Assert.AreSame(mesh,loader.Props[0].instance.GetComponent<MeshFilter>().sharedMesh);
            var cube=Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
            stone.source=AssetSource.Prefab;
            stone.prefabs=new[]{PrefabUtility.SaveAsPrefabAsset(cube,prefab)};
            loader.RegenerateProps();
            Assert.True(loader.Props[0].instance.GetComponent<BoxCollider>());
            loader.ClearProps();
            Assert.True(mesh && stone.prefabs[0]);
            Assert.True(AssetDatabase.LoadAssetAtPath<Mesh>(path));
        }
        finally {AssetDatabase.DeleteAsset(path);AssetDatabase.DeleteAsset(prefab);}
    }
}
