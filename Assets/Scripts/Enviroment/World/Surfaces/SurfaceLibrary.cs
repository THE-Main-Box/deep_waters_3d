using UnityEngine;

[CreateAssetMenu(menuName="Deep Waters/World/Surface library")]
public sealed class SurfaceLibrary : ScriptableObject
{
    public SurfaceDefinition[] surfaces=System.Array.Empty<SurfaceDefinition>();
}
