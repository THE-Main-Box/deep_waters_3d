using System;
using UnityEngine;


public enum SeedMode { Profile, Fixed, Random }
public enum NavigationLimit { Open, Solid }

[Serializable]
public sealed class WorldSpawn
{
    [Tooltip("Metres from the world corner. Terrain mode replaces Y with the final seabed height.")]
    public Vector3 position=new(48,0,48);
    public bool terrainRelative=true;
    public float verticalOffset=10,yaw;
    public Vector3 Resolve(Vector3 origin,float ground)
        =>origin+new Vector3(position.x,(terrainRelative?ground:position.y)+verticalOffset,position.z);
}

/// <summary>Generates the terrain and navigation envelope, then notifies scene consumers.</summary>
[DisallowMultipleComponent,RequireComponent(typeof(WorldManager))]
public sealed class WorldRun : MonoBehaviour
{
    public event Action Preparing,Loaded,Stopping;
    [Header("World overrides")]
    public SeedMode seedMode;
    public string fixedSeed="Nereida";
    [Tooltip("Round unsupported terrain grid sizes only on the runtime copy.")]
    public bool adaptGridSizes;
    public bool biomes=true,surfaces=true,liquids=true,props=true;
    [Header("Navigable envelope")]
    public NavigationLimit limits=NavigationLimit.Solid;
    [Min(0)] public float horizontalInset=1;
    public Vector2 verticalLimits=new(-220,5);

    public WorldManager World=>GetComponent<WorldManager>();
    public WorldProfile ActiveProfile {get;private set;}
    public double LoadMilliseconds {get;private set;}
    GameObject walls;
    bool started;
    void Reset()=>World.generateOnEnable=false;
    void Start(){started=true;Restart();}
    void OnEnable(){if(started) Restart();}
    void OnDisable()=>StopSession();

    public WorldProfile SessionProfile()
    {
        if(!World.profile) throw new InvalidOperationException("Assign a WorldProfile to WorldManager.");
        var data=Instantiate(World.profile);
        data.hideFlags=HideFlags.DontSave;
        if(adaptGridSizes)
        {
            int heights=Mathf.ClosestPowerOfTwo(Mathf.Clamp(data.resolution,33,4097)-1)+1;
            int paint=Mathf.ClosestPowerOfTwo(Mathf.Clamp(data.alphamapSize,16,1024));
            if(heights!=data.resolution || paint!=data.alphamapSize)
                Debug.LogWarning($"Runtime copy of {World.profile.name}: Resolution {data.resolution} → {heights}, Alphamap Size {data.alphamapSize} → {paint}.",this);
            data.resolution=heights;
            data.alphamapSize=paint;
        }
        if(seedMode==SeedMode.Fixed) data.seed=fixedSeed;
        if(seedMode==SeedMode.Random) data.seed=Guid.NewGuid().ToString("N");
        data.generateLiquids&=liquids;
        data.generateProps&=props;
        if(!biomes)
        {
            data.biomes=Array.Empty<BiomeProfile>();
            foreach(var item in data.overrides) if(item!=null) item.biome=null;
        }
        return data;
    }

    public Bounds Envelope(WorldProfile data)
    {
        var size=new Vector3(data.dimensions.x*data.chunkSize,verticalLimits.y-verticalLimits.x,data.dimensions.y*data.chunkSize);
        var center=transform.position+new Vector3(0,verticalLimits.x,0)+size*.5f;
        size.x-=2*horizontalInset;size.z-=2*horizontalInset;
        return new Bounds(center,size);
    }

    [ContextMenu("Restart sandbox")]
    public void Restart()
    {
        if(!Application.isPlaying || !isActiveAndEnabled) return;
        StopSession();
        var start=Time.realtimeSinceStartupAsDouble;
        try
        {
            ActiveProfile=SessionProfile();
            var bounds=Envelope(ActiveProfile);
            if(Mathf.Min(bounds.size.x,bounds.size.y,bounds.size.z)<=0) throw new InvalidOperationException("Invalid navigation limits.");
            World.Generate(ActiveProfile,surfaces);
            if(limits==NavigationLimit.Solid)
            {
                walls=new GameObject("Navigation limits");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(walls,gameObject.scene);
                MakeLimits(bounds);
            }
            Physics.SyncTransforms();
            Preparing?.Invoke();
            Loaded?.Invoke();
            LoadMilliseconds=(Time.realtimeSinceStartupAsDouble-start)*1000;
            Debug.Log($"Sandbox {ActiveProfile.seed} • {World.LoadedChunks} tiles • {World.Props.Count} props • {LoadMilliseconds:F0} ms",this);
        }
        catch(Exception ex)
        {
            StopSession();
            Debug.LogError("Sandbox: "+ex.Message,this);
        }
    }

    [ContextMenu("Stop sandbox")]
    public void StopSession()
    {
        if(walls){walls.SetActive(false);Destroy(walls);walls=null;}
        if(ActiveProfile) Stopping?.Invoke();
        if(ActiveProfile)
        {
            if(World) World.Clear();
            Destroy(ActiveProfile);
            ActiveProfile=null;
        }
    }

    public Vector3 Resolve(WorldSpawn spawn)
    {
        var p=spawn.position;
        float ground=World.Seabed(p.x,p.z);
        var point=spawn.Resolve(transform.position,ground);
        if(point.y<transform.position.y+ground) throw new InvalidOperationException("Spawn below terrain. Increase vertical offset.");
        return point;
    }

    void MakeLimits(Bounds bounds)
    {
        const float thickness=4;
        for(int axis=0;axis<3;axis++)
        for(int sign=-1;sign<=1;sign+=2)
        {
            var wall=new GameObject("Navigation limit"){layer=2};
            wall.transform.SetParent(walls.transform,false);
            var size=bounds.size+Vector3.one*thickness*2;
            size[axis]=thickness;
            var center=bounds.center;
            center[axis]+=sign*(bounds.extents[axis]+thickness*.5f);
            wall.transform.position=center;
            wall.AddComponent<BoxCollider>().size=size;
        }
    }
}
