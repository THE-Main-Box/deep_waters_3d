using System.Collections.Generic;

/// <summary>Counts for one full placement pass. Each discarded point has exactly one reason.</summary>
public sealed class PropStatistics
{
    public int Candidates {get;internal set;}
    public int Placed {get;internal set;}
    public int Rejected=>Candidates-Placed;
    public float Area {get;internal set;}
    public float Density=>Area>0?1000*Placed/Area:0;
    public readonly Dictionary<string,int> Reasons=new();
    public readonly Dictionary<AssetDefinition,int> Assets=new();
    public readonly Dictionary<string,int> Biomes=new();

    internal void Reject(string reason)=>Reasons[reason]=Reasons.GetValueOrDefault(reason)+1;
    internal void Accept(AssetDefinition asset,BiomeProfile biome)
    {
        Placed++;
        Assets[asset]=Assets.GetValueOrDefault(asset)+1;
        string name=biome?biome.displayName??biome.name:"World default";
        Biomes[name]=Biomes.GetValueOrDefault(name)+1;
    }
}
