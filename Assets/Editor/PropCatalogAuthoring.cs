using UnityEditor;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

public sealed partial class ConstructionWindow
{
    PrimitiveType catalogShape;
    Vector3 catalogSize=Vector3.one;
    Material catalogMaterial;

    void NewPrimitive()
    {
        catalogShape=(PrimitiveType)EditorGUILayout.EnumPopup("Primitive",catalogShape);
        catalogSize=EditorGUILayout.Vector3Field("Size • m",catalogSize);
        catalogMaterial=(Material)EditorGUILayout.ObjectField("Material",catalogMaterial,typeof(Material),false);
        using(new EditorGUI.DisabledScope(Mathf.Min(catalogSize.x,catalogSize.y,catalogSize.z)<=0))
        if(GUILayout.Button("Create primitive in catalog copy"))
        {
            var path=EditorUtility.SaveFilePanelInProject("New catalog",draft.models.name+" Custom","asset","Save catalog");
            if(string.IsNullOrEmpty(path)) return;
            var copy=Instantiate(draft.models);
            var item=new ModelSet.PropType{id=System.Guid.NewGuid().ToString("N"),displayName=catalogShape+" "+(copy.props.Count+1),
                primitive=catalogShape,size=catalogSize,material=catalogMaterial};
            copy.props.Add(item);
            AssetDatabase.CreateAsset(copy,AssetDatabase.GenerateUniqueAssetPath(path));
            Record();
            draft.models=copy;
            Cancel();
            filter="";
            ShowPanel(Panel.Build);
            propTool=item.id;
            setup=false;
            GUIUtility.ExitGUI();
        }
    }

    void SavePropType(B.Placement prop,ModelSet.PropType definition)
    {
        if(!GUILayout.Button(new GUIContent("Save as reusable prop","Save a new catalog copy. External links, pose and wiring stay in this blueprint."))) return;
        var path=EditorUtility.SaveFilePanelInProject("Save catalog with new prop",definition+" Custom","asset","File name also names the new prop");
        if(string.IsNullOrEmpty(path)) return;
        var copy=Instantiate(draft.models);
        var item=PropConfiguration.Capture(definition,prop,System.IO.Path.GetFileNameWithoutExtension(path));
        copy.props.Add(item);
        AssetDatabase.CreateAsset(copy,AssetDatabase.GenerateUniqueAssetPath(path));
        Record();
        draft.models=copy;
        prop.type=item.id;
        prop.model=new();
        ClearForms();
        EditorGUIUtility.PingObject(copy);
        ShowNotification(new GUIContent("Added to Build → Props. Save Blueprint to retain this catalog."));
        GUIUtility.ExitGUI();
    }
}
