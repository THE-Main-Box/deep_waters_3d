using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Scene View isolation for the construction draft.</summary>
public sealed class ConstructionStage : PreviewSceneStage
{
    protected override GUIContent CreateHeaderContent()=>new GUIContent("Construction");
}
