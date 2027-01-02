using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>A transient prefab instance. Commit always writes another asset.</summary>
internal sealed class PrefabWorkspace : IDisposable
{
    readonly Scene scene;
    public GameObject Root {get;}
    public PrefabWorkspace(GameObject model,ModelSet.PropType primitive)
    {
        scene=EditorSceneManager.NewPreviewScene();
        try
        {
            if(model) Root=(GameObject)PrefabUtility.InstantiatePrefab(model,scene);
            else
            {
                Root=EditorUtility.CreateGameObjectWithHideFlags("Equipment",HideFlags.None);
                SceneManager.MoveGameObjectToScene(Root,scene);
                if(primitive!=null)
                {
                    var shape=GameObject.CreatePrimitive(primitive.primitive);
                    SceneManager.MoveGameObjectToScene(shape,scene);
                    shape.transform.SetParent(Root.transform,false);
                    shape.transform.localScale=primitive.size;
                    if(primitive.material) shape.GetComponent<Renderer>().sharedMaterial=primitive.material;
                }
            }
        }
        catch{Dispose();throw;}
    }

    public GameObject Save(string path)
    {
        foreach(var component in Root.GetComponentsInChildren<Component>(true))
        {
            if(!component) throw new InvalidOperationException("Resolve missing scripts first.");
            using var data=new SerializedObject(component);
            var field=data.GetIterator();
            while(field.NextVisible(true))
            {
                if(field.propertyType!=SerializedPropertyType.ObjectReference) continue;
                var value=field.objectReferenceValue;
                if(!value || EditorUtility.IsPersistent(value)) continue;
                Transform t=value is GameObject go?go.transform:(value as Component)?.transform;
                if(!t || !t.IsChildOf(Root.transform))
                    throw new InvalidOperationException(component.name+" • "+field.propertyPath+" references another scene or a temporary object.");
            }
        }
        return PrefabUtility.SaveAsPrefabAsset(Root,AssetDatabase.GenerateUniqueAssetPath(path));
    }

    public void Dispose()
    {
        if(scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
    }
}
