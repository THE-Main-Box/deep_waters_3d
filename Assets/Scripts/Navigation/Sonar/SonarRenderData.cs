using System;
using UnityEngine;

/// <summary>Points é o modo implementado. Os outros valores usam Points nesta versão.</summary>
public enum SonarRenderMode { Points, Voxels, Hybrid }

/// <summary>Cores RGBA aplicadas aos ecos e ao indicador da entidade observada.</summary>
[Serializable]
public sealed class SonarPalette
{
    public Color Terrain = new(0.15f, 0.55f, 1f);
    public Color StaticObject = Color.gray;
    public Color MovableObject = Color.green;
    public Color Entity = Color.red;
    public Color Unknown = Color.yellow;
    public Color Player = Color.white;
}

/// <summary>Estilo das duas vistas, sem parâmetros de aquisição.</summary>
[Serializable]
public sealed class SonarRenderData
{
    [Tooltip("Voxels e Hybrid usam Points nesta versão.")] public SonarRenderMode RenderMode;
    [Tooltip("Diâmetro dos ecos em pixels da textura."), Range(1, 32)] public float PointSize = 4;
    [Tooltip("Aresta em metros, reservada para Voxels."), Min(0.001f)] public float VoxelSize = 0.25f;
    [Tooltip("Opacidade dos ecos."), Range(0, 1)] public float Opacity = 1;
    [Tooltip("Esmaecer conforme o tempo de memória da categoria.")] public bool FadeOverTime = true;
    [Tooltip("Atenuar ecos distantes do observador.")] public bool FadeByDistance;
    [Tooltip("Mostrar a grade de referência apenas no minimapa.")] public bool ShowGrid = true;
    [Tooltip("Cores consultadas sem repetir a aquisição.")] public SonarPalette ColorPalette = new();
}
