using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class WorldGenerator
{
    readonly Dictionary<Vector2Int,float[,]> raw=new();
    readonly Dictionary<Vector2Int,BiomeProfile> selected=new();
    readonly Dictionary<Vector2Int,ChunkSettings> local=new();
    readonly Dictionary<(Vector2Int,bool),TerrainTransition> connections=new();
    readonly WorldProfile profile;
    readonly uint seed;
    public Material CliffMaterial=>profile.cliffMaterial;
    public bool Inside(Vector2Int c)=>c.x>=0 && c.y>=0 && c.x<Dimensions.x && c.y<Dimensions.y;

    float Reference(Vector2Int c,float x,float z)
    {
        float h=algorithm.Height(terrainSeed,(c.x+x)*TileSize.x,(c.y+z)*TileSize.z);
        if(!float.IsFinite(h)) throw new InvalidOperationException("Invalid reference height at "+c);
        return Base+Mathf.Clamp01(h)*TileSize.y;
    }

    public BiomeProfile Biome(Vector2Int c)
    {
        if(!Inside(c)) throw new ArgumentOutOfRangeException(nameof(c));
        if(selected.TryGetValue(c,out var biome)) return biome;
        if(local.TryGetValue(c,out var settings) && settings.biome) return selected[c]=settings.biome;
        if(profile.biomes.Length==0) return selected[c]=null;
        float y=Reference(c,.5f,.5f),depth=Mathf.Max(0,profile.seaLevel-y);
        uint key=SeedProvider.Derive(seed,"biomes");
        biome=profile.distribution?profile.distribution.Select(key,c,y,depth,profile.biomes)
            :SpatialBiomeDistribution.Choose(key,c,y,depth,profile.biomes);
        if(biome && Array.IndexOf(profile.biomes,biome)<0) throw new InvalidOperationException("Biome outside library.");
        return selected[c]=biome;
    }

    public WaterVolume[] Water(Vector2Int cell)
    {
        if(!profile.generateLiquids) return Array.Empty<WaterVolume>();
        if(local.TryGetValue(cell,out var s) && s.replaceLiquids) return s.liquids;
        var b=Biome(cell);
        return b?b.liquids:profile.liquids;
    }

    public void ReleaseHeightCache()=>raw.Clear();

    public void ValidateTiles()
    {
        for(int z=0;z<Dimensions.y;z++)
        for(int x=0;x<Dimensions.x;x++)
        {
            var cell=new Vector2Int(x,z);
            PickTile(cell,Biome(cell));
        }
    }

    TerrainData PickTile(Vector2Int c,BiomeProfile biome)
    {
        if(profile.mode==TerrainMode.Procedural) return null;
        var library=biome && biome.tiles.Length>0?biome.tiles:profile.tiles;
        float y=Reference(c,.5f,.5f),depth=Mathf.Max(0,profile.seaLevel-y);
        float min=y,max=y;
        var edges=new float[4,5];
        for(int k=0;k<5;k++)
        {
            float t=k*.25f;
            edges[0,k]=Reference(c,0,t);edges[1,k]=Reference(c,1,t);
            edges[2,k]=Reference(c,t,0);edges[3,k]=Reference(c,t,1);
            for(int j=0;j<4;j++){min=Mathf.Min(min,edges[j,k]);max=Mathf.Max(max,edges[j,k]);}
        }
        uint key=SeedProvider.Derive(seed,"tiles",c.x,c.y);
        int count=0;
        TerrainData result=null;
        foreach(var entry in library)
        {
            if(entry==null || !entry.data || !TerrainTile.Contains(entry.elevation,y) ||
                !TerrainTile.Contains(entry.depth,depth) || !TerrainTile.Contains(entry.relief,max-min)) continue;
            var data=entry.data;
            float error=0;
            for(int k=0;k<5;k++)
            for(int j=0;j<4;j++)
            {
                float t=k*.25f;
                float h=data.GetInterpolatedHeight(j<2?j:t,j<2?t:j-2)/data.size.y;
                error=Mathf.Max(error,Mathf.Abs(Base+h*TileSize.y-edges[j,k]));
            }
            if(!(error<=entry.edgeTolerance)) continue;
            count++;
            if(SeedProvider.Coordinate(key,count,0)%count==0) result=data;
        }
        if(!result && profile.mode==TerrainMode.Prebaked)
            throw new InvalidOperationException($"No compatible terrain tile at {c} ({y:F1} m).");
        return result;
    }

    float[,] Raw(Vector2Int c)
    {
        if(raw.TryGetValue(c,out var h)) return h;
        var b=Biome(c);
        var data=PickTile(c,b);
        if(!data) h=Procedural(c,b && b.terrain?b.terrain:algorithm);
        else if(data.heightmapResolution==Resolution) h=data.GetHeights(0,0,Resolution,Resolution);
        else
        {
            h=new float[Resolution,Resolution];
            float scale=1f/(Resolution-1);
            for(int z=0;z<Resolution;z++)
            for(int x=0;x<Resolution;x++)
                h[z,x]=Mathf.Clamp01(data.GetInterpolatedHeight(x*scale,z*scale)/data.size.y);
        }
        raw.Add(c,h);
        return h;
    }

    public TerrainTransition Connection(Vector2Int a,Vector2Int b)
    {
        if(!Inside(a) || !Inside(b) || (a-b).sqrMagnitude!=1) throw new ArgumentException("Expected adjacent cells.");
        if(connections.TryGetValue((Vector2Int.Min(a,b),a.y!=b.y),out var edge)) return edge;
        var first=Biome(a);var second=Biome(b);
        var left=first?first.transition:profile.transition;
        var right=second?second.transition:profile.transition;
        return new TerrainTransition{factor=Mathf.Min(left.factor,right.factor),width=Mathf.Max(left.width,right.width)};
    }

    // Resolve a vertex once in canonical order across tiles linked by continuous edges.
    float Corner(Vector2Int cell,int x,int z)
    {
        int n=Resolution-1;
        var vertex=cell+new Vector2Int(x/n,z/n);
        var group=new List<Vector2Int>{cell};
        for(int i=0;i<group.Count;i++)
        for(int j=0;j<4;j++)
        {
            var other=vertex-new Vector2Int(j%2,j/2);
            if(Inside(other) && (other-group[i]).sqrMagnitude==1 && !group.Contains(other) &&
               Connection(group[i],other).factor==1) group.Add(other);
        }
        group.Sort((a,b)=>a.x!=b.x?a.x.CompareTo(b.x):a.y.CompareTo(b.y));
        double total=0;
        foreach(var c in group) total+=Raw(c)[(vertex.y-c.y)*n,(vertex.x-c.x)*n];
        double mean=total/group.Count,correction=0;
        int count=0;
        foreach(var c in group)
        for(int j=0;j<4;j++)
        {
            var other=vertex-new Vector2Int(j%2,j/2);
            if(!Inside(other) || (other-c).sqrMagnitude!=1 || group.Contains(other)) continue;
            float factor=Connection(c,other).factor;
            if(factor<=0) continue;
            correction+=factor*(Raw(other)[(vertex.y-other.y)*n,(vertex.x-other.x)*n]-mean)*.5;
            count++;
        }
        return (float)(mean+correction/Math.Max(1,count));
    }

    public float[,] GenerateChunk(Vector2Int cell)
    {
        if(!Inside(cell)) throw new ArgumentOutOfRangeException(nameof(cell));
        var source=Raw(cell);
        var result=(float[,])source.Clone();
        int n=Resolution-1;
        // Interior attenuation is evaluated from immutable samples, never from a generated neighbour.
        void Side(Vector2Int dir)
        {
            var neighbor=cell+dir;
            if(!Inside(neighbor)) return;
            var edge=Connection(cell,neighbor);
            if(edge.factor==0) return;
            var other=Raw(neighbor);
            int width=Mathf.Clamp(Mathf.CeilToInt(n*Mathf.Min(1,edge.width/TileSize.x)),1,n/2);
            for(int k=1;k<n;k++)
            {
                int x=dir.x==0?k:dir.x<0?0:n,z=dir.y==0?k:dir.y<0?0:n;
                float goal=(source[z,x]+other[z-dir.y*n,x-dir.x*n])*.5f;
                float delta=(goal-source[z,x])*edge.factor;
                for(int d=1;d<width;d++)
                {
                    int a=z-dir.y*d,b=x-dir.x*d;
                    float fade=Mathf.SmoothStep(1,0,(float)d/width)*Mathf.Min(1,(float)Mathf.Min(k,n-k)/d);
                    result[a,b]=Mathf.Clamp01(result[a,b]+delta*fade);
                }
                result[z,x]=edge.factor==1?goal:Mathf.Clamp01(source[z,x]+delta);
            }
        }
        Side(Vector2Int.left);Side(Vector2Int.right);Side(Vector2Int.down);Side(Vector2Int.up);
        for(int z=0;z<=n;z+=n)
        for(int x=0;x<=n;x+=n) result[z,x]=Corner(cell,x,z);
        return result;
    }
}
