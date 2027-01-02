using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class WorldBiomeTests
{
    WorldProfile world;
    BiomeProfile low,high;
    Liquid a,b;
    TerrainData tile;
    WorldLoader loader;

    [SetUp] public void Setup()
    {
        world=ScriptableObject.CreateInstance<WorldProfile>();
        world.algorithm=ScriptableObject.CreateInstance<NoiseTerrainAlgorithm>();
        world.dimensions=new(2,1);
        world.resolution=33;
        world.chunkSize=32;
        world.elevation=new(-100,0);
        BiomeProfile Make(float h)
        {
            var biome=ScriptableObject.CreateInstance<BiomeProfile>();
            var algorithm=ScriptableObject.CreateInstance<NoiseTerrainAlgorithm>();
            algorithm.baseline=h;
            algorithm.elevation.amplitude=0;
            algorithm.detail=System.Array.Empty<NoiseTerrainAlgorithm.Layer>();
            biome.terrain=algorithm;
            return biome;
        }
        low=Make(.2f);high=Make(.8f);
        world.biomes=new[]{low,high};
        world.overrides=new[]{new ChunkSettings{biome=low},new ChunkSettings{cell=Vector2Int.right,biome=high}};
        a=ScriptableObject.CreateInstance<Liquid>();
        b=ScriptableObject.CreateInstance<Liquid>();
        loader=new WorldLoader();
    }
    [TearDown] public void Cleanup()
    {
        loader.Dispose();
        foreach(var asset in new Object[]{low.terrain,high.terrain,low,high,world.algorithm,world,a,b,tile})
            if(asset) Object.DestroyImmediate(asset);
    }
    void Load()=>loader.Load(new WorldGenerator(world),Vector3.zero,SceneManager.GetActiveScene());

    [Test] public void DistributionFromLibraryIsOrderIndependent()
    {
        world.overrides=System.Array.Empty<ChunkSettings>();
        var g=new WorldGenerator(world);
        var h=new WorldGenerator(world);
        var first=g.Biome(default);
        var second=g.Biome(Vector2Int.right);
        Assert.Contains(first,world.biomes);
        Assert.AreSame(second,h.Biome(Vector2Int.right));
        Assert.AreSame(first,h.Biome(default));
        low.weight=0;
        Assert.AreSame(high,new WorldGenerator(world).Biome(default));
    }
    [TestCase(1f,0f)]
    [TestCase(.5f,.3f)]
    [TestCase(0f,.6f)]
    public void SharedTransition(float factor,float gap)
    {
        world.edges=new[]{new EdgeSettings{transition=new TerrainTransition{factor=factor,width=5}}};
        var g=new WorldGenerator(world);
        var right=g.GenerateChunk(Vector2Int.right);
        var left=g.GenerateChunk(default);
        for(int k=0;k<33;k++) Assert.AreEqual(gap,right[k,0]-left[k,32],.0001);
        Assert.AreEqual(.2f,left[16,22],.0001);
        Load();
        Assert.AreEqual(gap==0?0:1,loader.CliffCount);
        if(gap>0)
        {
            Physics.SyncTransforms();
            var wall=loader.At(0,0).GetComponentInChildren<MeshCollider>();
            Assert.True(wall.Raycast(new Ray(new(30,-50,16),Vector3.right),out _,4));
            Assert.True(wall.Raycast(new Ray(new(34,-50,16),Vector3.left),out _,4));
        }
    }

    [Test] public void HybridAndPrebakedRespectSource()
    {
        tile=new TerrainData{heightmapResolution=33,size=new Vector3(32,100,32)};
        low.tiles=new[]{new TerrainTile{data=tile}};
        world.mode=TerrainMode.Hybrid;
        var g=new WorldGenerator(world);
        Assert.Zero(g.GenerateChunk(default)[16,16]);
        Assert.AreEqual(.8f,g.GenerateChunk(Vector2Int.right)[16,16],.0001);
        Assert.Zero(tile.GetHeights(32,16,1,1)[0,0]);
        low.tiles[0].edgeTolerance=0;
        Assert.AreEqual(.2f,new WorldGenerator(world).GenerateChunk(default)[16,16],.0001);
        world.mode=TerrainMode.Prebaked;
        Assert.Throws<System.InvalidOperationException>(Load);
        Assert.AreEqual(0,loader.Count);
        world.tiles=high.tiles=low.tiles;
        low.tiles[0].edgeTolerance=1000;
        Load();
        Assert.AreNotSame(tile,loader.At(0,0).terrainData);
    }

    [Test] public void RegionalWaterAndStackedSurfaces()
    {
        world.generateLiquids=true;
        low.liquids=new[]{new WaterVolume{liquid=a}};
        high.liquids=new[]{new WaterVolume{liquid=a}};
        Load();
        Assert.AreEqual(1,loader.Regions.Count);
        Assert.AreEqual(64,loader.Regions[0].RegionCollider.size.x);
        loader.Dispose();
        high.liquids[0].visualOverride=b;
        Load();
        Assert.AreEqual(2,loader.Regions.Count);
        loader.Dispose();
        world.overrides[1].replaceLiquids=true;
        world.overrides[1].liquids=new[]{new WaterVolume{liquid=b,levels=new(-100,-50)},
            new WaterVolume{liquid=a,levels=new(-50,0)}};
        Load();
        Assert.AreEqual(3,loader.Regions.Count);
        Assert.False(loader.Regions[1].HasSurface);
        Assert.True(loader.Regions[2].HasSurface);
        loader.Dispose();
        world.generateLiquids=false;
        Load();
        Assert.Zero(loader.Regions.Count);
    }
}
