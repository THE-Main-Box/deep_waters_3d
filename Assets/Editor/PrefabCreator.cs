using UnityEngine;
using UnityEditor;

public static class PrefabCreator
{
    [MenuItem("Tools/Deep Waters/Create Prefab From Selection")]
    public static void CreatePrefabFromSelection()
    {
        GameObject obj = Selection.activeGameObject;

        if (obj == null)
            return;

        string path = EditorUtility.SaveFilePanelInProject(
            "Create Prefab",
            obj.name,
            "prefab",
            "Select prefab destination"
        );

        if (string.IsNullOrEmpty(path))
            return;

        PrefabUtility.SaveAsPrefabAssetAndConnect(
            obj,
            path,
            InteractionMode.UserAction
        );
    }
}
