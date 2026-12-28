using UnityEngine;

/// <summary>Classe física do eco, independente da paleta.</summary>
public enum SonarCategory { Unknown, Terrain, StaticObject, MovableObject, Entity, Player }

/// <summary>Uma amostra no espaço global. O identificador do collider só vale nesta execução.</summary>
public struct SonarPoint
{
    public Vector3 Position;
    public Vector3 Normal;
    public SonarCategory Category;
    public float DetectionTime;
    /// <summary>Tempo entre a coleta física e a chegada da frente, em segundos.</summary>
    public float RevealDelay;
    public float VisibleFrom => DetectionTime + RevealDelay;
    public float Intensity;
    public EntityId SourceId;

    /// <summary>Indica se o eco usa o tempo de memória curto.</summary>
    public bool Dynamic => Category == SonarCategory.MovableObject || Category == SonarCategory.Entity;
}
