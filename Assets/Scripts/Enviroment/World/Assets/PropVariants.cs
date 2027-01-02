using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One generated mesh per asset and variant. Prefabs, baked meshes and materials are borrowed.</summary>
internal sealed class PropVariants
{
    readonly Dictionary<(AssetDefinition,int),Mesh> generated=new();
    Material fallback;

    public GameObject Create(AssetDefinition asset,int variant,Transform parent)
    {
        var material=asset.MaterialAt(variant);
        GameObject go;
        bool prefab=asset.source==AssetSource.Prefab;
        if(prefab)
        {
            go=UnityEngine.Object.Instantiate(asset.prefabs[variant],parent,false);
            if(material)
                foreach(var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var slots=r.sharedMaterials;
                    for(int i=0;i<slots.Length;i++) slots[i]=material;
                    r.sharedMaterials=slots;
                }
        }
        else
        {
            Mesh mesh;
            if(asset.source==AssetSource.SavedMeshes) mesh=asset.meshes[variant];
            else if(!generated.TryGetValue((asset,variant),out mesh))
            {
                mesh=new Mesh{hideFlags=HideFlags.DontSave};
                generated.Add((asset,variant),mesh);
                asset.BuildVariant(mesh,variant);
            }
            go=new GameObject(asset.displayName);
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            if(!material)
            {
                if(!fallback) fallback=new Material(Shader.Find("Universal Render Pipeline/Lit"))
                    {hideFlags=HideFlags.DontSave,color=new Color(.28f,.32f,.33f)};
                material=fallback;
            }
            go.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        if(prefab && asset.collision!=PropCollision.Default)
            foreach(var c in go.GetComponentsInChildren<Collider>(true)) c.enabled=false;
        if(asset.collision==PropCollision.Box || !prefab && asset.collision==PropCollision.Default)
        {
            var bounds=new Bounds();
            bool first=true;
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var local=r.localBounds;
                var matrix=go.transform.worldToLocalMatrix*r.transform.localToWorldMatrix;
                for(int k=0;k<8;k++)
                {
                    var sign=new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1);
                    var p=matrix.MultiplyPoint3x4(local.center+Vector3.Scale(sign,local.extents));
                    if(first) bounds=new Bounds(p,Vector3.zero);
                    else bounds.Encapsulate(p);
                    first=false;
                }
            }
            if(!first)
            {
                var box=go.AddComponent<BoxCollider>();
                box.center=bounds.center;
                box.size=Vector3.Max(bounds.size,Vector3.one*.01f);
            }
        }
        return go;
    }

    public void Clear(Action<UnityEngine.Object> release)
    {
        foreach(var mesh in generated.Values) if(mesh) release(mesh);
        generated.Clear();
        if(fallback) release(fallback);
        fallback=null;
    }
}
