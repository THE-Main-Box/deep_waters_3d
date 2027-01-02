using UnityEngine;

/// <summary>Return a configured profile, or null for the world's default terrain.</summary>
public abstract class BiomeDistribution : ScriptableObject
{
    public abstract BiomeProfile Select(uint seed,Vector2Int cell,float elevation,float depth,BiomeProfile[] profiles);
}
