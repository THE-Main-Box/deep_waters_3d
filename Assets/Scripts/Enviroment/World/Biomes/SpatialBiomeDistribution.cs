using UnityEngine;

[CreateAssetMenu(menuName="Deep Waters/World/Spatial distribution")]
public sealed class SpatialBiomeDistribution : BiomeDistribution
{
    public override BiomeProfile Select(uint seed,Vector2Int cell,float elevation,float depth,BiomeProfile[] profiles)
        =>Choose(seed,cell,elevation,depth,profiles);

    public static BiomeProfile Choose(uint seed,Vector2Int cell,float elevation,float depth,BiomeProfile[] profiles)
    {
        BiomeProfile best=null;
        double score=double.PositiveInfinity;
        foreach(var p in profiles)
        {
            if(p.weight<=0 || !TerrainTile.Contains(p.elevation,elevation) || !TerrainTile.Contains(p.depth,depth)) continue;
            uint key=SeedProvider.Derive(seed,p.id);
            float x=cell.x*p.frequency,z=cell.y*p.frequency;
            int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(z);
            float u=Mathf.SmoothStep(0,1,x-i),v=Mathf.SmoothStep(0,1,z-j);
            float At(int a,int b)=>(SeedProvider.Coordinate(key,a,b)>>8)/16777216f;
            float value=Mathf.Lerp(Mathf.Lerp(At(i,j),At(i+1,j),u),Mathf.Lerp(At(i,j+1),At(i+1,j+1),u),v);
            double rank=-System.Math.Log(1.0-value)/p.weight;
            if(rank<score){score=rank;best=p;}
        }
        return best;
    }
}
