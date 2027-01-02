using System;
using UnityEditor;
using UnityEngine;

public sealed partial class WorldEditorWindow
{
    internal static AssetDefinition NewGeology(string path,GeologyShape shape)
    {
        var item=CreateInstance<AssetDefinition>();
        item.displayName=System.IO.Path.GetFileNameWithoutExtension(path);
        var generator=CreateInstance<GeologyGenerator>();
        generator.shape=shape;
        generator.name=shape+" geometry";
        item.generator=generator;
        AssetDatabase.CreateAsset(item,AssetDatabase.GenerateUniqueAssetPath(path));
        AssetDatabase.AddObjectToAsset(generator,item);
        EditorUtility.SetDirty(item);
        AssetDatabase.SaveAssetIfDirty(item);
        return item;
    }

    internal static PropProfile Register(WorldProfile world,AssetDefinition item,PropProfile target)
    {
        if(item.Problem() is string issue) throw new ArgumentException(issue);
        T Config<T>(string title) where T:ScriptableObject
        {
            var config=CreateInstance<T>();
            config.name=title;
            AssetDatabase.AddObjectToAsset(config,world);
            return config;
        }
        Undo.RecordObject(world,"Enable props");
        if(!target) target=world.props?world.props:Config<PropProfile>("Distribution");
        if(!world.props) world.props=target;
        world.generateProps=true;
        Undo.RecordObject(target,"Register prop");
        if(!target.library) target.library=Config<AssetLibrary>("Environment");
        AddAsset(target.library,item);
        if(!Array.Exists(target.rules,r=>r!=null && r.asset==item))
        {
            Array.Resize(ref target.rules,target.rules.Length+1);
            target.rules[^1]=new PropRule{asset=item};
        }
        EditorUtility.SetDirty(target);
        EditorUtility.SetDirty(world);
        AssetDatabase.SaveAssetIfDirty(target.library);
        AssetDatabase.SaveAssetIfDirty(target);
        AssetDatabase.SaveAssetIfDirty(world);
        return target;
    }

    void SaveVariantPrefab(int index)
    {
        if(!previewAsset || !previewMesh){status.text="Preview a procedural variant first.";return;}
        var path=EditorUtility.SaveFilePanelInProject("Save prefab",previewMesh.name,"prefab","Save prefab and mesh");
        if(string.IsNullOrEmpty(path)) return;
        var mesh=Instantiate(previewMesh);
        mesh.hideFlags=HideFlags.None;
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(System.IO.Path.ChangeExtension(path,"asset")));
        var root=new GameObject(previewMesh.name);
        try
        {
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            var material=previewAsset.MaterialAt(index);
            root.AddComponent<MeshRenderer>().sharedMaterial=material?material:AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
            root.transform.localScale=previewAsset.scale;
            if(previewAsset.collision!=PropCollision.None) root.AddComponent<BoxCollider>();
            var saved=PrefabUtility.SaveAsPrefabAsset(root,AssetDatabase.GenerateUniqueAssetPath(path));
            if(saved) EditorGUIUtility.PingObject(saved);
        }
        finally{DestroyImmediate(root);}
    }
}
