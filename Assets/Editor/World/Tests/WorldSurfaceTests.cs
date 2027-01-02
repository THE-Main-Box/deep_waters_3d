using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class WorldSurfaceTests
{
    readonly List<Object> created=new();
    WorldProfile world;
    WorldLoader loader;
    SurfaceDefinition sand,rock;
    BiomeProfile low,high;
    T Own<T>(T item) where T:Object {created.Add(item);return item;}
    T Asset<T>() where T:ScriptableObject=>Own(ScriptableObject.CreateInstance<T>());

    [SetUp] public void Setup()
    {
        loader=new WorldLoader();
        world=Asset<WorldProfile>();
        world.dimensions=new(2,1);
        world.chunkSize=32;
        world.resolution=33;
        world.alphamapSize=16;
        world.algorithm=Asset<NoiseTerrainAlgorithm>();
        var library=Asset<SurfaceLibrary>();
        SurfaceDefinition Make(SurfacePattern pattern)
        {
            var s=Asset<SurfaceDefinition>();
            var texture=Own(new SurfaceTexture{resolution=32,pattern=pattern}.Generate());
            s.layer=Own(new TerrainLayer{diffuseTexture=texture,tileOffset=new(.3f,.7f)});
            s.metres=new(5,5);
            return s;
        }
        sand=Make(SurfacePattern.Sand);
        rock=Make(SurfacePattern.Rock);
        library.surfaces=new[]{sand,rock};
        BiomeProfile Biome(SurfaceDefinition s,float h)
        {
            var b=Asset<BiomeProfile>();
            var noise=Asset<NoiseTerrainAlgorithm>();
            noise.baseline=h;
            noise.elevation.amplitude=0;
            noise.detail=System.Array.Empty<NoiseTerrainAlgorithm.Layer>();
            b.terrain=noise;
            b.surfaces=Asset<SurfaceProfile>();
            b.surfaces.library=library;
            b.surfaces.rules=new[]{new SurfaceRule{surface=s}};
            return b;
        }
        low=Biome(sand,.2f);high=Biome(rock,.8f);
        world.biomes=new[]{low,high};
        world.overrides=new[]{new ChunkSettings{biome=low},new ChunkSettings{cell=Vector2Int.right,biome=high}};
    }
    [TearDown] public void Cleanup()
    {
        loader.Dispose();
        for(int i=created.Count-1;i>=0;i--) if(created[i]) Object.DestroyImmediate(created[i]);
        created.Clear();
    }
    void Load()=>loader.Load(new WorldGenerator(world),new(10,0,10),SceneManager.GetActiveScene());

    [TestCase(SurfacePattern.Sand)]
    [TestCase(SurfacePattern.Rock)]
    [TestCase(SurfacePattern.Sediment)]
    public void Repeatable(SurfacePattern pattern)
    {
        var recipe=new SurfaceTexture{pattern=pattern,resolution=32};
        var a=Own(recipe.Generate());var b=Own(recipe.Generate());
        CollectionAssert.AreEqual(a.GetPixels32(),b.GetPixels32());
        Assert.AreEqual(TextureWrapMode.Repeat,a.wrapMode);
        for(int i=0;i<16;i++)
        {
            float t=i/16f;
            Assert.AreEqual(recipe.Sample(13,0,t),recipe.Sample(13,1,t),.00001f);
            Assert.AreEqual(recipe.Sample(13,t,0),recipe.Sample(13,t,1),.00001f);
        }
    }

    [Test] public void NormalizedAndContinuousWithStableGeometry()
    {
        world.generateLiquids=true;
        low.liquids=new[]{new WaterVolume{liquid=Asset<Liquid>()}};
        Load();
        var water=loader.Regions[0];
        var a=loader.At(0,0).terrainData;var b=loader.At(1,0).terrainData;
        var map=a.GetAlphamaps(0,0,16,16);
        var next=b.GetAlphamaps(0,0,16,16);
        for(int z=0;z<16;z++)
        {
            Assert.AreEqual(map[z,15,0],next[z,0,0],.005f);
            Assert.AreEqual(.5f,map[z,15,0],.005f);
            for(int x=0;x<16;x++) Assert.AreEqual(1,map[z,x,0]+map[z,x,1],.005f);
        }
        var weights=new List<SurfaceWeight>();
        Assert.AreSame(sand,loader.SampleSurface(new(15,0,25),weights));
        Assert.AreSame(rock,loader.SampleSurface(new(60,0,25)));
        Assert.IsNull(loader.SampleSurface(Vector3.zero));
        var original=a.terrainLayers[0];
        loader.RegenerateSurfaces();
        Assert.False(original);
        Assert.AreSame(a,loader.At(0,0).terrainData);
        Assert.AreSame(water,loader.Regions[0]);
        CollectionAssert.AreEqual(map,a.GetAlphamaps(0,0,16,16));
        Assert.AreEqual(new Vector2(.3f,.7f),rock.layer.tileOffset);
        low.surfaces.rules[0].surface=rock;
        loader.RegenerateSurfaces();
        Assert.AreSame(rock,loader.SampleSurface(new(15,0,25)));
        var last=a.terrainLayers[0];
        loader.Dispose();
        Assert.False(last);
        Assert.True(rock.layer);
    }

    [Test] public void NativeSurfaceAssetsSurviveReimport()
    {
        string path=AssetDatabase.GenerateUniqueAssetPath("Assets/SurfaceFixture.asset");
        string image=AssetDatabase.GenerateUniqueAssetPath("Assets/SandFixture.asset");
        try
        {
            var s=ScriptableObject.CreateInstance<SurfaceDefinition>();
            string id=s.id;
            AssetDatabase.CreateAsset(s,path);
            WorldEditorWindow.CreateAppearance(s);
            var texture=new SurfaceTexture{resolution=32}.Generate();
            AssetDatabase.CreateAsset(texture,image);
            Assert.True(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(texture,out string guid,out long fileId));
            s.layer.diffuseTexture=texture;
            s.meshMaterial.SetTexture("_BaseMap",texture);
            EditorUtility.SetDirty(s.layer);
            EditorUtility.SetDirty(s.meshMaterial);
            AssetDatabase.SaveAssetIfDirty(s);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            var saved=AssetDatabase.LoadAssetAtPath<SurfaceDefinition>(path);
            Assert.AreEqual(id,saved.id);
            foreach(var reference in new Texture[]{saved.layer.diffuseTexture,saved.meshMaterial.GetTexture("_BaseMap")})
            {
                Assert.True(reference);
                Assert.True(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(reference,out string restored,out long local));
                Assert.AreEqual(guid,restored);
                Assert.AreEqual(fileId,local);
            }
        }
        finally {AssetDatabase.DeleteAsset(path);AssetDatabase.DeleteAsset(image);}
    }

    [Test] public void FourWayCornerAndSamplingOrder()
    {
        world.dimensions=new(2,2);
        world.surfaces=low.surfaces;
        world.overrides=new[]{new ChunkSettings{cell=Vector2Int.right,biome=high},
            new ChunkSettings{cell=Vector2Int.up,biome=high},new ChunkSettings{cell=Vector2Int.one,biome=low},
            new ChunkSettings{biome=low}};
        var source=new WorldGenerator(world);
        source.GenerateChunk(Vector2Int.one);
        loader.Load(source,Vector3.zero,SceneManager.GetActiveScene());
        for(int x=0;x<2;x++)
        for(int z=0;z<2;z++)
            Assert.AreEqual(.5f,loader.At(x,z).terrainData.GetAlphamaps((1-x)*15,(1-z)*15,1,1)[0,0,0],.005f);
    }

    [Test] public void NoiseAndPrebaked()
    {
        var source=Own(new TerrainData{heightmapResolution=33,size=new Vector3(32,100,32)});
        world.mode=TerrainMode.Prebaked;
        world.tiles=new[]{new TerrainTile{data=source}};
        low.surfaces.rules=new[]{new SurfaceRule{surface=sand},new SurfaceRule{surface=rock}};
        high.surfaces=low.surfaces;
        Load();
        Assert.Zero(source.terrainLayers.Length);
        var map=loader.At(0,0).terrainData.GetAlphamaps(0,0,16,16);
        loader.RegenerateSurfaces();
        CollectionAssert.AreEqual(map,loader.At(0,0).terrainData.GetAlphamaps(0,0,16,16));
        low.surfaces.rules[0].depth=new(0,1);
        loader.RegenerateSurfaces();
        Assert.AreSame(rock,loader.SampleSurface(new(13,0,13)));
    }

    [Test] public void CliffMaterialAndIndependentBlending()
    {
        low.transition=new TerrainTransition{factor=0};
        rock.meshMaterial=Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
        low.surfaces.cliff=rock;
        Load();
        var renderer=loader.At(0,0).GetComponentInChildren<MeshRenderer>();
        Assert.AreSame(rock.meshMaterial,renderer.sharedMaterial);
        var mesh=renderer.GetComponent<MeshCollider>().sharedMesh;
        world.surfaceBlendIntensity=0;
        loader.RegenerateSurfaces();
        Assert.AreSame(mesh,renderer.GetComponent<MeshCollider>().sharedMesh);
        Assert.AreSame(sand,loader.SampleSurface(new(41.99f,0,22)));
    }
}
