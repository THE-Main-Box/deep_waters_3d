using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public class WorldWorkflowTests
{
    string folder;
    [SetUp] public void SetUp()
    {
        folder=AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets","WorldTest_"+System.Guid.NewGuid().ToString("N")));
    }
    [TearDown] public void TearDown(){if(!string.IsNullOrEmpty(folder)) AssetDatabase.DeleteAsset(folder);}

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void PresetsLoadAndDuplicate(int index)
    {
        var path=folder+"/Preset.asset";
        var world=WorldPresets.Create(path,(WorldPreset)index);
        var second=WorldPresets.Create(path,(WorldPreset)index,world);
        Assert.AreNotEqual(world.algorithm,second.algorithm);
        Assert.AreNotEqual(world.props.library,second.props.library);
        Assert.AreNotEqual(world.liquids[0].liquid,second.liquids[0].liquid);
        Assert.AreNotEqual(world.surfaces.rules[0].surface.layer,second.surfaces.rules[0].surface.layer);
        using var loader=new WorldLoader();
        loader.Load(new WorldGenerator(second),Vector3.zero,SceneManager.GetActiveScene());
        var s=loader.Statistics;
        Debug.Log($"Preset {index} {s.Placed}/{s.Candidates} "+string.Join(", ",s.Reasons));
        Assert.AreEqual(s.Rejected,s.Reasons.Values.Sum());
        if(index==0) Assert.AreEqual(loader.Seabed(10,10),loader.Seabed(120,200),.001f);
        if(index==1) Assert.Greater(s.Assets.Count,1);
    }

    [Test] public void RegisterOneAssetAndRetry()
    {
        var world=WorldPresets.Create(folder+"/World.asset",WorldPreset.FlatSandbox);
        world.props=null;
        var asset=WorldEditorWindow.NewGeology(folder+"/Column.asset",GeologyShape.Column);
        var target=WorldEditorWindow.Register(world,asset,null);
        WorldEditorWindow.Register(world,asset,target);
        Assert.AreEqual(1,target.rules.Length);
        Assert.AreEqual(1,target.library.assets.Length);
        target.density=4.5f;
        target.clustering=.6f;
        using var loader=new WorldLoader();
        loader.Load(new WorldGenerator(world),Vector3.zero,SceneManager.GetActiveScene());
        int initial=loader.Props.Count;
        target.placementPasses=3;
        loader.RegenerateProps();
        Assert.Greater(loader.Props.Count,initial);
        Assert.AreEqual(loader.Statistics.Rejected,loader.Statistics.Reasons.Values.Sum());
        target.maxInstances=35;
        loader.RegenerateProps();
        Assert.AreEqual(35,loader.Props.Count);
        var ids=loader.Props.Select(p=>p.id).ToArray();
        loader.RegenerateProps();
        CollectionAssert.AreEqual(ids,loader.Props.Select(p=>p.id));
    }

    [Test] public void ImportedMapKeepsRulesAndTerrain()
    {
        var world=WorldPresets.Create(folder+"/Maps.asset",WorldPreset.FlatSandbox);
        using var loader=new WorldLoader();
        loader.Load(new WorldGenerator(world),Vector3.zero,SceneManager.GetActiveScene());
        var tile=loader.At(0,0).terrainData;
        var region=loader.Regions.First();
        var surface=world.surfaces.rules[0].surface;
        string id=surface.id;
        var path=folder+"/Import.png";
        var texture=new SurfaceTexture{resolution=32}.Generate();
        try{System.IO.File.WriteAllBytes(path,texture.EncodeToPNG());}
        finally{Object.DestroyImmediate(texture);}
        AssetDatabase.ImportAsset(path);
        var imported=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Assert.IsTrue(imported);
        surface.layer.diffuseTexture=imported;
        loader.RegenerateSurfaces();
        Assert.AreSame(tile,loader.At(0,0).terrainData);
        Assert.AreSame(region,loader.Regions.First());
        Assert.IsTrue(tile.terrainLayers.Any(l=>l.diffuseTexture==imported));
        Assert.AreEqual(id,world.surfaces.rules[0].surface.id);
    }

    [Test] public void RerollIsLocal()
    {
        var item=WorldEditorWindow.NewGeology(folder+"/Stone.asset",GeologyShape.Rock);
        var mesh=new Mesh();
        try
        {
            item.BuildVariant(mesh,0);
            var first=mesh.vertices;
            item.BuildVariant(mesh,1);
            var second=mesh.vertices;
            item.Reseed(1);
            item.BuildVariant(mesh,0);
            CollectionAssert.AreEqual(first,mesh.vertices);
            item.BuildVariant(mesh,1);
            CollectionAssert.AreNotEqual(second,mesh.vertices);
        }
        finally{Object.DestroyImmediate(mesh);}
    }

    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator InspectRegisteredAsset()
    {
        var profile=WorldPresets.Create(folder+"/Test.asset",WorldPreset.RockySandbox);
        var window=ScriptableObject.CreateInstance<WorldEditorWindow>();
        try
        {
            window.ShowUtility();
            yield return null;
            var root=window.rootVisualElement;
            Assert.IsNotNull(root.Q<Button>("Getting Started"));
            Assert.IsNotNull(root.Q<Button>("Documentation"));
            var controls=root.Query<UnityEditor.UIElements.ObjectField>().ToList();
            controls.First().value=profile;
            yield return null;
            controls=root.Query<UnityEditor.UIElements.ObjectField>().ToList();
            foreach(var page in new[]{"Terrain","Distribution","Biomes","Props","Sandbox"})
                Assert.IsNotNull(root.Q<Button>(page));
            var asset=profile.props.library.assets[0];
            controls.First(f=>f.objectType==typeof(AssetDefinition) && f.label=="Edit asset").value=asset;
            yield return null;
            Assert.IsTrue(controls.Any(f=>f.value==asset.generator));
        }
        finally{window.Close();}
    }

    [Test] public void RegisterExistingPrefab()
    {
        var world=WorldPresets.Create(folder+"/World.asset",WorldPreset.FlatSandbox);
        var go=new GameObject("Sample");
        try
        {
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,folder+"/Sample.prefab");
            var item=WorldEditorWindow.NewPrefabDefinition(folder+"/Sample.asset",prefab);
            var target=WorldEditorWindow.Register(world,item,null);
            Assert.IsNull(item.Problem());
            Assert.AreEqual(prefab,item.prefabs.Single());
            Assert.IsTrue(target.library.assets.Contains(item));
            Assert.AreEqual(1,target.rules.Count(r=>r.asset==item));
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test] public void LagoonBaseline()
    {
        var profile=AssetDatabase.LoadAssetAtPath<WorldProfile>("Assets/Blueprints/Sandbox/Lagoon.asset");
        using var loader=new WorldLoader();
        loader.Load(new WorldGenerator(profile),Vector3.zero,SceneManager.GetActiveScene());
        var stats=loader.Statistics;
        Debug.Log($"Lagoon diagnostic {stats.Placed}/{stats.Candidates} "+string.Join(", ",stats.Reasons));
        Assert.AreEqual(stats.Rejected,stats.Reasons.Values.Sum());
    }
}
