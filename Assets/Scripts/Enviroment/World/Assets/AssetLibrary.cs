using UnityEngine;

[CreateAssetMenu(menuName="Deep Waters/World/Asset library")]
public sealed class AssetLibrary : ScriptableObject
{
    public AssetDefinition[] assets=System.Array.Empty<AssetDefinition>();
}
