using UnityEngine;

public abstract class PropMeshGenerator : ScriptableObject
{
    /// <summary>Fill a caller-owned mesh in metres, +Y up, origin at ground level.</summary>
    public abstract void Build(Mesh destination,uint seed);
}
