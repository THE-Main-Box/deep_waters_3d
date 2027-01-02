using System;
using UnityEngine;

public enum AssetSource { Procedural, Prefab, SavedMeshes }
public enum PropCollision { Default, None, Box }

[CreateAssetMenu(menuName="Deep Waters/World/Environmental asset")]
public sealed class AssetDefinition : ScriptableObject
{
    public string id=Guid.NewGuid().ToString("N"),displayName="Asset";
    public string[] tags=Array.Empty<string>();
    public AssetSource source;
    public GameObject[] prefabs=Array.Empty<GameObject>();
    public Mesh[] meshes=Array.Empty<Mesh>();
    public PropMeshGenerator generator;
    [Range(1,64)] public int variants=4;
    public string seed="Stone";
    [SerializeField,HideInInspector] int[] revisions=Array.Empty<int>();
    public SurfaceDefinition surface;

    public void Reseed(int index)
    {
        if(index<0 || index>=variants) throw new ArgumentOutOfRangeException(nameof(index));
        if(revisions.Length<=index) Array.Resize(ref revisions,index+1);
        revisions[index]++;
    }
    [Tooltip("Optional shared materials, one per variant (cycled).")] public Material[] materials=Array.Empty<Material>();
    public Vector3 scale=Vector3.one;
    [Tooltip("Default keeps prefab colliders and uses a box for meshes.")] public PropCollision collision;

    public int Count=>source switch {AssetSource.Prefab=>prefabs.Length,AssetSource.SavedMeshes=>meshes.Length,_=>variants};
    public Material MaterialAt(int index)=>materials.Length>0?materials[index%materials.Length]:surface?surface.meshMaterial:null;

    public string Problem()
    {
        if(string.IsNullOrWhiteSpace(id) || Count<1 || Count>64) return "Set an ID and 1–64 variants.";
        if(!(scale.x>0 && scale.y>0 && scale.z>0 && float.IsFinite(scale.sqrMagnitude))) return "Invalid asset scale.";
        if(source==AssetSource.Procedural && !generator) return "Select a mesh generator.";
        if(source==AssetSource.Prefab && Array.Exists(prefabs,p=>!p)) return "Missing prefab.";
        if(source==AssetSource.SavedMeshes && Array.Exists(meshes,m=>!m)) return "Missing mesh.";
        return null;
    }

    public void BuildVariant(Mesh destination,int index)
    {
        if(!generator || index<0 || index>=variants) throw new ArgumentException("Invalid procedural variant.");
        destination.Clear();
        destination.name=displayName+" "+(index+1);
        uint key=SeedProvider.Derive(SeedProvider.Parse(seed),id,index);
        if(index<revisions.Length && revisions[index]!=0) key=SeedProvider.Coordinate(key,revisions[index],0);
        generator.Build(destination,key);
        if(destination.vertexCount==0) throw new InvalidOperationException("Empty geometry: "+displayName);
        destination.RecalculateBounds();
    }
}
