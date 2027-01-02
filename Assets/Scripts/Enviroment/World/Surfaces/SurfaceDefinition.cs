using UnityEngine;

[CreateAssetMenu(menuName="Deep Waters/World/Surface")]
public sealed class SurfaceDefinition : ScriptableObject
{
    public string id=System.Guid.NewGuid().ToString("N");
    public string displayName="Surface";
    public string[] tags=System.Array.Empty<string>();
    public TerrainLayer layer;
    public Material meshMaterial;
    [Tooltip("Repeat size in metres on X and Z.")] public Vector2 metres=new(4,4);
    public Color mapColor=Color.white;
}
