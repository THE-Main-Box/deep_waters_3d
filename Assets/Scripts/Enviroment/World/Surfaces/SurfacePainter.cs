using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Samples the finished TerrainData. Reads no neighbouring alphamaps.</summary>
internal sealed class SurfacePainter
{
    readonly struct Entry
    {
        public readonly SurfaceRule rule;
        public readonly int layer;
        public readonly uint key;
        public Entry(SurfaceRule rule,int layer,uint key){this.rule=rule;this.layer=layer;this.key=key;}
    }

    readonly WorldProfile world;
    readonly Terrain[,] grid;
    readonly SurfaceProfile[,] profiles;
    readonly Dictionary<SurfaceProfile,Entry[]> rules=new();
    readonly float[] scratch;
    readonly float size;
    readonly float datum;
    public readonly SurfaceDefinition[] definitions;
    public int Resolution=>world.alphamapSize;

    public SurfacePainter(WorldGenerator source,Terrain[,] grid)
    {
        world=source.Profile;
        if(world.SurfaceProblem() is string error) throw new ArgumentException(error);
        this.grid=grid;
        size=source.TileSize.x;
        datum=source.Base;
        int width=grid.GetLength(0),depth=grid.GetLength(1);
        profiles=new SurfaceProfile[width,depth];
        var used=new SortedDictionary<string,SurfaceDefinition>(StringComparer.Ordinal);
        int longest=0;
        for(int z=0;z<depth;z++)
        for(int x=0;x<width;x++)
        {
            var biome=source.Biome(new(x,z));
            var profile=biome && biome.surfaces?biome.surfaces:world.surfaces;
            profiles[x,z]=profile;
            if(!profile || rules.ContainsKey(profile)) continue;
            rules.Add(profile,new Entry[profile.rules.Length]);
            longest=Math.Max(longest,profile.rules.Length);
            foreach(var rule in profile.rules)
            {
                var s=rule.surface;
                if(used.TryGetValue(s.id,out var old) && old!=s)
                    throw new ArgumentException("Duplicate surface ID on "+s.name+" and "+old.name);
                used[s.id]=s;
            }
        }
        if((long)used.Count*Resolution*Resolution*width*depth>67108864)
            throw new ArgumentException("Surface budget exceeded. Reduce alphamap resolution or layer count.");
        definitions=new SurfaceDefinition[used.Count];
        used.Values.CopyTo(definitions,0);
        scratch=new float[longest];
        foreach(var pair in rules)
        for(int i=0;i<pair.Value.Length;i++)
        {
            var r=pair.Key.rules[i];
            pair.Value[i]=new Entry(r,Array.IndexOf(definitions,r.surface),SeedProvider.Derive(source.SurfaceSeed,r.surface.id));
        }
    }

    public SurfaceDefinition Cliff(int x,int z)=>profiles[x,z]?profiles[x,z].cliff:null;
    public bool HasProfile(int x,int z)=>profiles[x,z];

    public float[,,] Paint(int x,int z)
    {
        int n=Resolution-1;
        var map=new float[Resolution,Resolution,definitions.Length];
        float width=Mathf.Min(world.surfaceBlendWidth,size*.5f);
        float Mix(float t)=>width<=0?0:.5f*world.surfaceBlendIntensity*Mathf.SmoothStep(1,0,Mathf.Min(t,1-t)*size/width);
        for(int j=0;j<=n;j++)
        for(int i=0;i<=n;i++)
        {
            double gx=(double)(x*n+i)/n,gz=(double)(z*n+j)/n;
            float u=(float)i/n,v=(float)j/n;
            int dx=u<.5f?-1:1,dz=v<.5f?-1:1;
            float mx=Mix(u),mz=Mix(v);
            float sum=0;
            // Bilinear contributions include the diagonal at four-way corners.
            for(int k=0;k<4;k++)
            {
                bool crossX=(k&1)!=0,crossZ=(k&2)!=0;
                float amount=(crossX?mx:1-mx)*(crossZ?mz:1-mz);
                if(amount<=0) continue;
                int a=crossX?x+dx:x,b=crossZ?z+dz:z;
                if(a<0 || b<0 || a>=profiles.GetLength(0) || b>=profiles.GetLength(1) || !profiles[a,b]) continue;
                float s=Mathf.Clamp01((float)(gx-a)),t=Mathf.Clamp01((float)(gz-b));
                var terrain=grid[a,b].terrainData;
                float h=terrain.GetInterpolatedHeight(s,t)+datum;
                var point=new SurfaceSample(gx*size,gz*size,terrain.GetSteepness(s,t),h,world.seaLevel);
                Add(map,j,i,point,profiles[a,b],amount);
                sum+=amount;
            }
            for(int layer=0;layer<definitions.Length;layer++) map[j,i,layer]/=sum;
        }
        return map;
    }

    void Add(float[,,] map,int j,int i,in SurfaceSample point,SurfaceProfile profile,float amount)
    {
        var entries=rules[profile];
        float max=0;
        int fallback=-1;
        for(int k=0;k<entries.Length;k++)
        {
            var e=entries[k];
            if(fallback<0 && e.rule.weight>0) fallback=e.layer;
            float mask=e.rule.Suitability(point);
            float score=mask>0?mask*(profile.algorithm?profile.algorithm.Score(e.key,point,e.rule,profile):
                NoiseSurfaceDistribution.Evaluate(e.key,point,profile)):0;
            scratch[k]=float.IsFinite(score)?Mathf.Max(0,score):0;
            max=Mathf.Max(max,scratch[k]);
        }
        if(max<=0){map[j,i,fallback]+=amount;return;}
        float sum=0;
        for(int k=0;k<entries.Length;k++) sum+=scratch[k]=Mathf.Pow(scratch[k]/max,1/profile.softness);
        for(int k=0;k<entries.Length;k++) map[j,i,entries[k].layer]+=amount*scratch[k]/sum;
    }
}
