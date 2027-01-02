using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

public sealed partial class ConstructionWindow
{
    readonly List<Vector3Int> plannedCells=new();
    bool staticTest=true;
    Vector3Int destination;
    B.Part editingPart;

    bool setup;
    GameObject catalogPrefab;

    void FileActions()
    {
        using(new EditorGUILayout.HorizontalScope())
        {
            setup=GUILayout.Toggle(setup,"Guide & catalog",EditorStyles.miniButton);
            if(GUILayout.Button("Docs")) ProjectGuide.Open("Construction");
            if(GUILayout.Button("New")) SaveAs(true);
            if(!draft)
            {
                if(setup) EditorGUILayout.HelpBox("Select Nereida → Save copy or New.",MessageType.Info);
                return;
            }
            if(GUILayout.Button("Save copy")) SaveAs(false);
            if(GUILayout.Button("Validate"))
            {
                ValidateDraft();
                ShowPanel(Panel.Wiring);
                ShowNotification(new GUIContent(issues[0]));
            }
            staticTest=GUILayout.Toggle(staticTest,"Static");
            if(GUILayout.Button("Test instance")) TestInstance();
        }
        if(!setup) return;
        EditorGUILayout.HelpBox("New or Save copy → Model Set → place modules and props in Scene View → Wiring → Validate → Save Blueprint → Test instance. Static omits submarine physics.",MessageType.Info);
        if(GUILayout.Button("Equipment & connections")) ProjectGuide.Open("Wiring");
        if(!draft.models) return;
        if(GUILayout.Button("Inspect Model Set")) Selection.activeObject=draft.models;
        NewPrimitive();
        catalogPrefab=(GameObject)EditorGUILayout.ObjectField("Prefab",catalogPrefab,typeof(GameObject),false);
        using(new EditorGUI.DisabledScope(!catalogPrefab))
        if(GUILayout.Button("Add prefab to catalog copy"))
        {
            var path=EditorUtility.SaveFilePanelInProject("Copy catalog",draft.models.name+" Custom","asset","Save a separate Model Set");
            if(string.IsNullOrEmpty(path)) return;
            var copy=Instantiate(draft.models);
            copy.props.Add(new ModelSet.PropType{id=System.Guid.NewGuid().ToString("N"),displayName=catalogPrefab.name,prefab=catalogPrefab});
            AssetDatabase.CreateAsset(copy,AssetDatabase.GenerateUniqueAssetPath(path));
            Record();
            draft.models=copy;
            Cancel();
            ClosePreview();Preview();
            ShowNotification(new GUIContent("Catalog copied. Save the blueprint to keep the assignment."));
        }
    }

    void SaveAs(bool fresh)
    {
        if(fresh && hasUnsavedChanges && !EditorUtility.DisplayDialog("New blueprint","Discard draft?","Discard","Cancel")) return;
        var path=EditorUtility.SaveFilePanelInProject("Blueprint",fresh?"Structure":asset.name+" Copy","asset","Choose a new asset.");
        if(string.IsNullOrEmpty(path)) return;
        var data=fresh?CreateInstance<B>():draft.Copy();
        data.hideFlags=HideFlags.None;
        data.id=System.Guid.NewGuid().ToString("N");
        data.structureName=System.IO.Path.GetFileNameWithoutExtension(path);
        if(fresh)
        {
            data.models=draft?draft.models:null;
            data.AddNode();
        }
        AssetDatabase.CreateAsset(data,AssetDatabase.GenerateUniqueAssetPath(path));
        Load(data);
        GUIUtility.ExitGUI();
    }

    void TestInstance()
    {
        var problem=ConstructionCore.Validate(draft).Find(x=>!x.StartsWith("Warning"));
        if(problem!=null){ShowNotification(new GUIContent(problem));return;}
        if(hasUnsavedChanges){ShowNotification(new GUIContent("Save or save a copy first"));return;}
        ClosePreview();
        var root=new GameObject(asset.name);
        var cabin=new GameObject("Isolated interior").transform;
        cabin.SetParent(root.transform,false);
        cabin.localPosition=Vector3.down*500;
        var structure=root.AddComponent<StructureComponent>();
        structure.blueprint=asset;
        structure.interiorOrigin=cabin;
        if(!staticTest) root.AddComponent<SubmarineComponent>();
        Undo.RegisterCreatedObjectUndo(root,"Place structure");
        Selection.activeGameObject=root;
        ShowNotification(new GUIContent("Instance placed at origin · Play to generate"));
        GUIUtility.ExitGUI();
    }

    void PartActions(B.Part part)
    {
        if(editingPart!=part){editingPart=part;destination=part.anchor;}
        destination=EditorGUILayout.Vector3IntField("Target cell",destination);
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button("Move")) EditPart(part,destination,part.turns,false);
            if(GUILayout.Button("Rotate 90°")) EditPart(part,part.anchor,part.turns+1,false);
            if(GUILayout.Button("Duplicate")) EditPart(part,destination,part.turns,true);
            if(GUILayout.Button("Delete")) {DeleteSelection();GUIUtility.ExitGUI();}
        }
    }

    void EditPart(B.Part part,Vector3Int at,int rotation,bool duplicate)
    {
        var issue=Node.PlanPart(draft.models,part.type,at,rotation,duplicate?null:part,plannedCells);
        if(issue!=null){ShowNotification(new GUIContent(issue));return;}
        Record();
        if(duplicate) Node.AddPart(draft.models,part.type,at,rotation)?.CopyEquipment(part);
        else Node.MovePart(draft.models,part,at,rotation);
        floor=at.y;
        cell=at;
        editingPart=null;
        Refresh();
        GUIUtility.ExitGUI();
    }
}
