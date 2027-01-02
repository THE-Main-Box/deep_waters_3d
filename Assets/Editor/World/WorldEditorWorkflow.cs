using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class WorldEditorWindow
{
    [SerializeField] string page="Getting Started";
    TextField seedInput;
    VisualElement navigation;
    Label population;

    void Presets(Toolbar tools,ObjectField selection)
    {
        var choose=new EnumField(WorldPreset.RockySandbox);
        tools.Add(choose);
        void Create(bool duplicate)
        {
            if(duplicate && !profile) return;
            var preset=(WorldPreset)choose.value;
            string title=duplicate?profile.name+" Copy":ObjectNames.NicifyVariableName(preset.ToString());
            var path=EditorUtility.SaveFilePanelInProject("Create world",title,"asset","Save independent profile");
            if(string.IsNullOrEmpty(path)) return;
            try{selection.value=WorldPresets.Create(path,preset,duplicate?profile:null);}
            catch(Exception ex){status.text=ex.Message;status.messageType=HelpBoxMessageType.Error;}
        }
        tools.Add(new ToolbarButton(()=>Create(false)){text="Create preset"});
        tools.Add(new ToolbarButton(()=>Create(true)){text="Duplicate"});
        tools.Add(new ToolbarButton(()=>EditorGUIUtility.PingObject(profile)){text="Locate"});
        seedInput=new TextField("Seed"){isDelayed=true};
        seedInput.labelElement.style.minWidth=36;
        seedInput.labelElement.style.width=36;
        seedInput.style.flexGrow=1;
        seedInput.style.minWidth=100;
        tools.Add(seedInput);
    }

    void Pages()
    {
        navigation.Clear();
        Guide();
        var entries=fields.Children().ToArray();
        void Select(string name)
        {
            page=name;
            foreach(var child in entries)
            {
                bool show=(child is Foldout f?f.text:"World")==page;
                child.style.display=show?DisplayStyle.Flex:DisplayStyle.None;
                if(show && child is Foldout section) section.value=true;
            }
            foreach(var button in navigation.contentContainer.Children()) button.SetEnabled(button.name!=page);
            ((ScrollView)fields).scrollOffset=Vector2.zero;
        }
        navigate=Select;
        var names=profile?steps.Select(s=>s.name):Enumerable.Empty<string>();
        foreach(string name in names.Prepend("Getting Started").Append("Documentation"))
            navigation.Add(new Button(()=>Select(name)){name=name,text=name});
        if(!navigation.contentContainer.Children().Any(b=>b.name==page)) page="Getting Started";
        Select(page);
    }

    static void AssetActions(VisualElement parent,ObjectField field)
    {
        var row=new Toolbar();
        parent.Add(row);
        row.Add(new ToolbarButton(()=>EditorGUIUtility.PingObject(field.value)){text="Locate"});
        row.Add(new ToolbarButton(()=>{
            if(!(field.value is ScriptableObject current)) return;
            var path=EditorUtility.SaveFilePanelInProject("Duplicate settings",current.name+" Copy","asset","Save copy");
            if(string.IsNullOrEmpty(path)) return;
            var copy=Instantiate(current);
            var id=Guid.NewGuid().ToString("N");
            if(copy is AssetDefinition a) a.id=id;
            if(copy is SurfaceDefinition s) s.id=id;
            if(copy is BiomeProfile b) b.id=id;
            AssetDatabase.CreateAsset(copy,AssetDatabase.GenerateUniqueAssetPath(path));
            field.value=copy;
        }){text="Duplicate",tooltip="Copy settings. Referenced assets stay shared."});
        row.Add(new ToolbarButton(()=>{
            if(!(field.value is ScriptableObject current) ||
                !EditorUtility.DisplayDialog("Restore defaults","Reset "+current.name+" including references?","Reset","Cancel")) return;
            var defaults=CreateInstance(current.GetType());
            try
            {
                Undo.RecordObject(current,"Restore defaults");
                var previous=new SerializedObject(current);
                string id=previous.FindProperty("id")?.stringValue;
                string title=current.name;
                EditorUtility.CopySerialized(defaults,current);
                current.name=title;
                if(id!=null)
                {
                    previous.Update();
                    previous.FindProperty("id").stringValue=id;
                    previous.ApplyModifiedProperties();
                }
                EditorUtility.SetDirty(current);
            }
            finally{DestroyImmediate(defaults);}
        }){text="Reset"});
    }

    void Population()
    {
        if(population==null) return;
        var s=preview.Statistics;
        population.text=$"{s.Placed} placed / {s.Candidates} candidates · {s.Density:F2} per 1000 m² · {s.Rejected} rejected"+
            string.Concat(s.Reasons.OrderByDescending(x=>x.Value).Select(x=>$"\n{x.Key}  {x.Value}"))+
            string.Concat(s.Assets.Select(x=>$"\nAsset · {x.Key.displayName}  {x.Value}"))+
            string.Concat(s.Biomes.Select(x=>$"\nBiome · {x.Key}  {x.Value}"));
    }
}
