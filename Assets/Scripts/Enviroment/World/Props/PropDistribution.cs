using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Collect independently per chunk, then resolve spacing by stable priority across chunk edges.</summary>
public sealed class PropDistribution
{
    public struct Candidate
    {
        public Vector2Int cell;
        public int index,variant;
        public AssetDefinition asset;
        public Vector3 position;
        public Quaternion rotation;
        public float scale,spacing;
        internal uint priority;
        internal int pass;
        internal PropProfile profile;
        internal BiomeProfile biome;
    }

    readonly WorldLoader loader;
    readonly WorldGenerator world;
    readonly Dictionary<PropProfile,List<(PropRule rule,AssetDefinition[] choices)>> tables=new();
    readonly Dictionary<string,AssetDefinition> ids=new();
    readonly List<SurfaceWeight> weights=new();
    readonly HashSet<Vector2Int> cells=new();
    readonly List<Candidate> candidates=new();
    float bucketSize=.01f;
    readonly Dictionary<PropProfile,int> targets=new();
    readonly Dictionary<string,int> filtered=new();
    public PropStatistics Statistics {get;private set;}=new();

    public PropDistribution(WorldLoader loader,WorldGenerator world)
    {
        this.loader=loader;
        this.world=world;
    }

    List<(PropRule rule,AssetDefinition[] choices)> Compile(PropProfile profile)
    {
        if(tables.TryGetValue(profile,out var result)) return result;
        if(!profile.library || !(profile.density>=0 && float.IsFinite(profile.density)) ||
            !(profile.clusterSize>0 && float.IsFinite(profile.clusterSize)))
            throw new ArgumentException(profile.name+": check asset library, density and cluster size.");
        var library=profile.library.assets;
        foreach(var a in library)
        {
            if(!a) throw new ArgumentException(profile.name+": missing library entry.");
            if(a.Problem() is string issue) throw new ArgumentException(a.displayName+": "+issue);
            if(ids.TryGetValue(a.id,out var old) && old!=a) throw new ArgumentException("Duplicate asset ID: "+a.id);
            ids[a.id]=a;
        }
        result=new();
        foreach(var rule in profile.rules)
        {
            if(rule==null || !(rule.weight>=0 && rule.scale.x>0 && rule.scale.y>=rule.scale.x &&
                rule.spacing>=0 && rule.slope.x<=rule.slope.y && rule.depth.x<=rule.depth.y &&
                rule.elevation.x<=rule.elevation.y && float.IsFinite(rule.spacing+rule.scale.y+rule.weight+rule.yaw.x+rule.yaw.y+rule.offset)))
                throw new ArgumentException(profile.name+": invalid prop rule.");
            if(rule.weight==0) continue;
            var choices=Array.FindAll(library,a=>rule.asset?a==rule.asset:
                !string.IsNullOrEmpty(rule.tag) && Array.IndexOf(a.tags,rule.tag)>=0);
            if(choices.Length==0) throw new ArgumentException(profile.name+": asset or tag missing from library.");
            Array.Sort(choices,(a,b)=>string.CompareOrdinal(a.id,b.id));
            result.Add((rule,choices));
        }
        tables.Add(profile,result);
        return result;
    }

    static float Unit(uint seed,int channel)=>(SeedProvider.Coordinate(seed,channel,0)>>8)/16777216f;
    string Filter(PropRule rule,float slope,float elevation,float depth,bool wet)
    {
        if(!TerrainTile.Contains(rule.slope,slope)) return "Slope";
        if(!TerrainTile.Contains(rule.elevation,elevation)) return "Elevation";
        if(!TerrainTile.Contains(rule.depth,depth)) return "Depth";
        if(rule.water==WaterFilter.Submerged && !wet || rule.water==WaterFilter.Dry && wet) return "Water";
        if(rule.surfaces.Length==0) return null;
        foreach(var pair in weights)
            if(pair.weight>=rule.minimumWeight && Array.IndexOf(rule.surfaces,pair.surface)>=0) return null;
        return "Surface";
    }

    int Budget(PropProfile profile,uint key,int consumed,out int passes)
    {
        float n=profile.density*world.TileSize.x*world.TileSize.x/1000;
        passes=Mathf.Clamp(profile.placementPasses,1,6);
        if(n>250000) throw new ArgumentException("Reduce prop density.");
        int count=Mathf.FloorToInt(n);
        if(Unit(key,-1)<n-count) count++;
        if(count*passes>250000-consumed)
            throw new ArgumentException("Reduce density or placement passes (250000 candidate limit).");
        return count;
    }

    public void ValidateProfiles()
    {
        if(!world.Profile.generateProps) return;
        int budget=0;
        for(int z=0;z<world.Dimensions.y;z++)
        for(int x=0;x<world.Dimensions.x;x++)
        {
            var biome=world.Biome(new(x,z));
            var profile=biome && biome.props?biome.props:world.Profile.props;
            if(!profile || profile.density==0) continue;
            if(Compile(profile).Count==0) throw new ArgumentException(profile.name+": no enabled distribution rules.");
            budget+=Budget(profile,SeedProvider.Coordinate(world.PropSeed,x,z),budget,out int passes)*passes;
        }
    }

    public void Collect(Vector2Int cell)
    {
        if(!world.Inside(cell)) throw new ArgumentOutOfRangeException(nameof(cell));
        if(!cells.Add(cell)) return;
        Statistics.Area+=world.TileSize.x*world.TileSize.x;
        var biome=world.Biome(cell);
        var profile=biome && biome.props?biome.props:world.Profile.props;
        if(!profile || profile.density==0) return;
        var rules=Compile(profile);

        float size=world.TileSize.x;
        uint key=SeedProvider.Coordinate(world.PropSeed,cell.x,cell.y);
        int number=Budget(profile,key,Statistics.Candidates,out int passes);
        targets[profile]=targets.GetValueOrDefault(profile)+number;
        Statistics.Candidates+=number*passes;
        if(rules.Count==0)
        {
            filtered["No enabled rules"]=filtered.GetValueOrDefault("No enabled rules")+number*passes;
            return;
        }
        var terrain=loader.At(cell.x,cell.y);
        var collider=terrain.GetComponent<TerrainCollider>();
        var bottom=terrain.transform.position;
        bool filterSurfaces=rules.Exists(r=>r.rule.surfaces.Length!=0);
        bool filterWater=rules.Exists(r=>r.rule.water!=WaterFilter.Any);
        var volumes=new List<Bounds>();
        if(filterWater)
        {
            foreach(var region in loader.Regions)
            {
                var bounds=new Bounds(region.transform.position,region.RegionCollider.size);
                if(bounds.max.x>=bottom.x && bounds.min.x<=bottom.x+size &&
                    bounds.max.z>=bottom.z && bounds.min.z<=bottom.z+size) volumes.Add(bounds);
            }
        }
        for(int i=0;i<number*passes;i++)
        {
            uint seed=SeedProvider.Coordinate(key,i,1);
            float x=Unit(seed,0)*size,z=Unit(seed,1)*size;
            if(profile.clustering>0)
            {
                float noise=WorldNoise.Value(world.PropSeed,(cell.x*size+x)/profile.clusterSize,(cell.y*size+z)/profile.clusterSize);
                if(Unit(seed,2)>Mathf.Lerp(1,Mathf.SmoothStep(0,1,noise+.45f),profile.clustering))
                {Discard("Clustering");continue;}
            }
            // Only the owning TerrainCollider is eligible, never props, water or cliff side faces.
            var ray=new Ray(bottom+new Vector3(x,world.TileSize.y+1,z),Vector3.down);
            if(!collider.Raycast(ray,out var hit,world.TileSize.y+2)) {Discard("No terrain hit");continue;}
            float elevation=world.Base+hit.point.y-bottom.y;
            float depth=Mathf.Max(0,world.Profile.seaLevel-elevation);
            float slope=Vector3.Angle(Vector3.up,hit.normal);
            if(filterSurfaces) loader.SampleSurface(hit.point,weights);
            bool wet=false;
            foreach(var volume in volumes) if(volume.Contains(hit.point)){wet=true;break;}
            // Weighted reservoir sampling only among rules eligible at this point.
            PropRule selected=null;
            AssetDefinition[] choices=null;
            double sum=0;
            string reason=null;
            for(int r=0;r<rules.Count;r++)
            {
                var entry=rules[r];
                var failure=Filter(entry.rule,slope,elevation,depth,wet);
                if(failure!=null)
                {
                    reason=reason==null || reason==failure?failure:"Combined filters";
                    continue;
                }
                sum+=entry.rule.weight;
                if(Unit(seed,10+r)*sum>=entry.rule.weight) continue;
                selected=entry.rule;
                choices=entry.choices;
            }
            if(selected==null) {Discard(reason??"No eligible rule");continue;}
            var asset=choices[(int)(Unit(seed,3)*choices.Length)];
            var rotation=selected.align?Quaternion.FromToRotation(Vector3.up,hit.normal):Quaternion.identity;
            bucketSize=Mathf.Max(bucketSize,selected.spacing);
            candidates.Add(new Candidate{
                cell=cell,index=i,asset=asset,profile=profile,biome=biome,pass=i/number,priority=SeedProvider.Coordinate(seed,4,0),
                variant=(int)(Unit(seed,5)*asset.Count),position=hit.point+Vector3.up*selected.offset,
                spacing=selected.spacing,scale=Mathf.Lerp(selected.scale.x,selected.scale.y,Unit(seed,6)),
                rotation=rotation*Quaternion.AngleAxis(Mathf.Lerp(selected.yaw.x,selected.yaw.y,Unit(seed,7)),Vector3.up)
            });
        }
    }

    void Discard(string reason)=>filtered[reason]=filtered.GetValueOrDefault(reason)+1;

    public List<Candidate> Resolve()
    {
        Statistics=new PropStatistics{Candidates=Statistics.Candidates,Area=Statistics.Area};
        foreach(var pair in filtered) Statistics.Reasons[pair.Key]=pair.Value;
        var counts=new Dictionary<PropProfile,int>();
        candidates.Sort((a,b)=>{
            // Exhaust the original sample before using reserves, independent of chunk collection order.
            if(a.pass!=b.pass) return a.pass.CompareTo(b.pass);
            int c=a.priority.CompareTo(b.priority);
            if(c==0) c=a.cell.x.CompareTo(b.cell.x);
            if(c==0) c=a.cell.y.CompareTo(b.cell.y);
            return c==0?a.index.CompareTo(b.index):c;
        });
        var accepted=new List<Candidate>();
        var buckets=new Dictionary<Vector2Int,List<Candidate>>();
        foreach(var item in candidates)
        {
            int used=counts.GetValueOrDefault(item.profile);
            if(item.profile.maxInstances>0 && used>=item.profile.maxInstances)
            {Statistics.Reject("Instance cap");continue;}
            if(used>=targets[item.profile]) {Statistics.Reject("Target reached");continue;}
            var key=new Vector2Int(Mathf.FloorToInt(item.position.x/bucketSize),Mathf.FloorToInt(item.position.z/bucketSize));
            bool valid=true;
            for(int x=-1;x<=1 && valid;x++)
            for(int z=-1;z<=1 && valid;z++)
            {
                if(!buckets.TryGetValue(key+new Vector2Int(x,z),out var nearby)) continue;
                foreach(var other in nearby)
                {
                    var delta=item.position-other.position;
                    float gap=Mathf.Max(.001f,Mathf.Max(item.spacing,other.spacing));
                    if(delta.x*delta.x+delta.z*delta.z<gap*gap){valid=false;break;}
                }
            }
            if(!valid) {Statistics.Reject("Spacing");continue;}
            counts[item.profile]=used+1;
            Statistics.Accept(item.asset,item.biome);
            if(!buckets.TryGetValue(key,out var list)) buckets.Add(key,list=new());
            list.Add(item);
            accepted.Add(item);
        }
        return accepted;
    }
}
