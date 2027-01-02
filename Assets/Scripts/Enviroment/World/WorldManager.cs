using UnityEngine;

/// <summary>The transform position is the world grid's X/Z corner and elevation datum.</summary>
[DisallowMultipleComponent]
public sealed class WorldManager : MonoBehaviour
{
    public WorldProfile profile;
    public bool generateOnEnable=true;
    readonly WorldLoader loader=new();
    public int LoadedChunks=>loader.Count;

    void OnEnable()
    {
        if(generateOnEnable && profile) Generate(profile);
    }

    public void Generate(WorldProfile source,bool surfaces=true)
    {
        var generator=new WorldGenerator(source);
        Clear();
        loader.Load(generator,transform.position,gameObject.scene,surfaces);
    }

    public System.Collections.Generic.IReadOnlyList<WorldProp> Props=>loader.Props;
    public void RegenerateProps()=>loader.RegenerateProps();
    public void ClearProps()=>loader.ClearProps();
    public void RegenerateSurfaces()=>loader.RegenerateSurfaces();
    public SurfaceDefinition SampleSurface(Vector3 position,System.Collections.Generic.List<SurfaceWeight> weights=null)
        =>loader.SampleSurface(position,weights);

    public float Seabed(float x,float z)=>loader.Seabed(x,z);
    public void Clear()=>loader.Dispose();
    void OnDisable()=>Clear();
}
