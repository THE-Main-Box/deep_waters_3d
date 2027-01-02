using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using B=InternalExternalStructureBlueprint;

public sealed partial class ConstructionWindow
{
    PrefabWorkspace workspace;
    GameObject componentRoot=>workspace?.Root;
    VisualElement componentPanel;
    static System.Type[] availableComponents;

    void EquipmentSlot(string title,B.EquipmentPrefab slot,GameObject original,ModelSet.PropType primitive=null)
    {
        var model=slot.asset?slot.asset:original;
        EditorGUILayout.LabelField(title+(slot.asset?" • override":""),EditorStyles.boldLabel);
        var choice=(GameObject)EditorGUILayout.ObjectField("Prefab",model,typeof(GameObject),false);
        if(choice!=model)
        {
            if(choice && (!PrefabUtility.IsPartOfPrefabAsset(choice) || choice.transform.parent))
                ShowNotification(new GUIContent("Choose a Project prefab root"));
            else {SetEquipment(slot,choice==original?null:choice);GUIUtility.ExitGUI();}
        }
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button("Edit components"))
            {
                ShowComponents(slot,model,primitive);
                GUIUtility.ExitGUI();
            }
            if((slot.asset || !string.IsNullOrEmpty(slot.key)) && GUILayout.Button("Restore prefab"))
            {SetEquipment(slot,null);GUIUtility.ExitGUI();}
        }
    }

    void SetEquipment(B.EquipmentPrefab slot,GameObject model)
    {
        Record();
        slot.asset=model;
        slot.key=model?AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(model)):null;
        Preview();
    }

    void CloseComponents()
    {
        componentPanel?.Unbind();
        componentPanel?.RemoveFromHierarchy();
        componentPanel=null;
        workspace?.Dispose();
        workspace=null;
        Repaint();
    }

    // Only runtime types. Registered structural functions require Attach and must use the Devices panel.
    static System.Type[] AddableComponents()
    {
        if(availableComponents!=null) return availableComponents;
        var assemblies=UnityEditor.Compilation.CompilationPipeline.GetAssemblies(UnityEditor.Compilation.AssembliesType.Player)
            .Select(a=>a.name).ToHashSet();
        return availableComponents=TypeCache.GetTypesDerivedFrom<Component>()
            .Where(t=>t.IsPublic && !t.IsAbstract && !t.ContainsGenericParameters &&
                !typeof(Transform).IsAssignableFrom(t) && !typeof(StructureDeviceComponent).IsAssignableFrom(t) &&
                !typeof(StructureComponent).IsAssignableFrom(t) && !typeof(SubmarineComponent).IsAssignableFrom(t) &&
                (t.Assembly.GetName().Name.StartsWith("UnityEngine.") || assemblies.Contains(t.Assembly.GetName().Name)) &&
                !t.IsDefined(typeof(System.ObsoleteAttribute),true))
            .OrderBy(t=>t.Name).ToArray();
    }

    internal void ShowComponents(B.EquipmentPrefab slot,GameObject model,ModelSet.PropType primitive)
    {
        workspace=new PrefabWorkspace(model,primitive);
        try{DrawComponentPanel(slot);}
        catch{CloseComponents();throw;}
    }

    void DrawComponentPanel(B.EquipmentPrefab slot)
    {
        var root=componentRoot;
        componentPanel=new VisualElement();
        componentPanel.StretchToParentSize();
        rootVisualElement.Add(componentPanel);
        var bar=new Toolbar();
        componentPanel.Add(bar);
        var error=new HelpBox("",HelpBoxMessageType.Error);
        error.style.display=DisplayStyle.None;
        componentPanel.Add(error);
        void Report(string message){error.text=message;error.style.display=DisplayStyle.Flex;}
        bar.Add(new ToolbarButton(()=>{
            var path=EditorUtility.SaveFilePanelInProject("Equipment variant",root.name+" Custom","prefab","Choose a new asset");
            if(string.IsNullOrEmpty(path)) return;
            try
            {
                var saved=workspace.Save(path);
                if(!saved){Report("Cannot save prefab. Check Console.");return;}
                CloseComponents();
                SetEquipment(slot,saved);
            }
            catch(System.Exception ex){Report(ex.Message);}
        }){text="Save variant"});
        bar.Add(new ToolbarButton(CloseComponents){text="Cancel"});
        componentPanel.Add(new HelpBox("Edit this copy only. Save variant, then Save Blueprint. Use Devices for structural functions.",HelpBoxMessageType.Info));
        var nodes=root.GetComponentsInChildren<Transform>(true);
        var node=new PopupField<string>("Object",nodes.Select((t,i)=>i+" · "+(i==0?root.name:AnimationUtility.CalculateTransformPath(t,root.transform))).ToList(),0);
        componentPanel.Add(node);
        var selector=new VisualElement();
        componentPanel.Add(selector);
        var search=new TextField("Add component"){tooltip="Search by type, e.g. Light, AudioSource or BoxCollider"};
        componentPanel.Add(search);
        var content=new ScrollView();
        content.style.flexGrow=1;
        void ListComponents(Component selected=null)
        {
            content.Unbind();
            selector.Clear();
            content.Clear();
            var target=nodes[node.index];
            var list=target.GetComponents<Component>().Where(c=>c && (c.hideFlags&HideFlags.HideInInspector)==0 &&
                c is not StructureDeviceComponent && c is not StructureComponent && c is not SubmarineComponent).ToArray();
            if(list.Length==0) return;
            int index=selected?System.Array.IndexOf(list,selected):list.Length>1?1:0;
            var picker=new PopupField<string>("Component",list.Select((c,i)=>i+" · "+ObjectNames.NicifyVariableName(c.GetType().Name)).ToList(),Mathf.Max(0,index));
            selector.Add(picker);
            void InspectSelected()
            {
                content.Unbind();
                content.Clear();
                var current=list[picker.index];
                if(current is not Transform)
                {
                    var actions=new Toolbar();
                    content.Add(actions);
                    if(PrefabUtility.GetCorrespondingObjectFromSource(current))
                        actions.Add(new ToolbarButton(()=>{
                            PrefabUtility.RevertObjectOverride(current,InteractionMode.AutomatedAction);
                            ListComponents(current);
                        }){text="Revert component"});
                    actions.Add(new ToolbarButton(()=>{
                        if(!EditorUtility.DisplayDialog("Remove component",current.GetType().Name+" on this copy?","Remove","Cancel")) return;
                        Undo.DestroyObjectImmediate(current);
                        ListComponents();
                    }){text="Remove component"});
                }
                var data=new SerializedObject(current);
                var enabled=data.FindProperty("m_Enabled");
                if(enabled!=null && enabled.propertyType==SerializedPropertyType.Boolean)
                {
                    var toggle=new Toggle("Enabled");
                    toggle.BindProperty(enabled);
                    content.Add(toggle);
                }
                content.Add(new InspectorElement(data));
            }
            picker.RegisterValueChangedCallback(_=>InspectSelected());
            InspectSelected();
        }
        componentPanel.Add(new Button(()=>{
            var menu=new GenericMenu();
            foreach(var type in AddableComponents())
            {
                if(type.Name.IndexOf(search.value??"",System.StringComparison.OrdinalIgnoreCase)<0) continue;
                menu.AddItem(new GUIContent(type.Name+"  ("+type.Namespace+")"),false,()=>{
                    if(!root) return;
                    try
                    {
                        var added=Undo.AddComponent(nodes[node.index].gameObject,type);
                        if(added) ListComponents(added);
                        else Report("Unity refused the component. Check dependencies and Console.");
                    }
                    catch(System.Exception ex){Report(ex.Message);}
                });
            }
            if(menu.GetItemCount()>0) menu.ShowAsContext();
            else Report("No matching runtime component. For registered functions use Edit function.");
        }){text="Choose & add"});
        componentPanel.Add(content);
        node.RegisterValueChangedCallback(_=>ListComponents());
        ListComponents();
    }
}
