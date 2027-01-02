using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

internal static class ProjectGuide
{
    internal static void Open(string name)
    {
        var path=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Docs",name+".md"));
        if(File.Exists(path)) EditorUtility.OpenWithDefaultApp(path);
        else EditorUtility.DisplayDialog("Deep Waters","Missing guide at "+path,"OK");
    }
}

public sealed partial class WorldEditorWindow
{
    Action<string> navigate;
    static readonly (string name,string help)[] steps={
        ("World","Required · Set seed, dimensions and height range. Advanced contains all overrides."),
        ("Biomes","Optional · Create or associate a region. Empty liquid lists produce dry chunks."),
        ("Terrain","Required · Keep Procedural or supply compatible TerrainData for Prebaked. Hybrid falls back to noise."),
        ("Liquids","Optional · Set first world liquid for unassigned chunks. Configure biome volumes separately."),
        ("Surfaces","Optional · Choose a library and surface, then add a rule and assign the profile."),
        ("Assets","Optional · Create geometry or select a Project prefab. Preview before registering."),
        ("Props","Optional · Choose the target profile. Register the Assets selection and assign the profile."),
        ("Distribution","Optional · Adjust rules in Props. Compare accepted density and rejection reasons after generation."),
        ("Sandbox","Optional · Open Sandbox, Assign profile, check Spawn & limits, then Play sandbox.")
    };

    void Guide()
    {
        var start=new Foldout{text="Getting Started"};
        fields.Insert(0,start);
        start.Add(new HelpBox("Select World profile above or choose Flat Sandbox → Create preset. Save under Assets/Custom. A preset is ready for Validate → Generate.",HelpBoxMessageType.Info));
        int index=0;
        foreach(var step in steps)
        {
            if(step.name=="Sandbox")
            {
                start.Add(new Label("Check the preview in Scene View"));
                start.Add(new Button(ValidateGeneration){text="Validate"});
                start.Add(new Button(()=>Generate(false)){text="Generate"});
            }
            var button=new Button(()=>navigate(step.name)){text=(++index)+" · "+step.name,tooltip=step.help};
            start.Add(button);
            start.Add(new Label(step.help){style={whiteSpace=WhiteSpace.Normal}});
        }
        foreach(var child in start.Children().OfType<Button>()) child.SetEnabled(profile!=null);
        var docs=new Foldout{text="Documentation"};
        fields.Add(docs);
        foreach(string file in new[]{"README","Authoring","World","Configuration","Sandbox","Construction","Wiring","Navigation","Sonar","Architecture"})
            docs.Add(new Button(()=>ProjectGuide.Open(file)){text=file=="README"?"Documentation index":file});
        if(!profile) return;
        fields.Add(new Foldout{text="Sandbox"});
        foreach(var step in steps)
        {
            var section=fields.Children().OfType<Foldout>().FirstOrDefault(f=>f.text==step.name);
            VisualElement parent=section!=null?section:fields;
            var hint=new VisualElement();
            hint.Add(new HelpBox(step.help,HelpBoxMessageType.Info));
            hint.Add(new Button(()=>ProjectGuide.Open(step.name=="Sandbox"?"Sandbox":"Authoring")){text="Open tutorial"});
            parent.Insert(0,hint);
        }
        var sandbox=fields.Children().OfType<Foldout>().First(f=>f.text=="Sandbox");
        sandbox.Add(new Label("Use the toolbar above. Assign profile changes the scene. Check seed and layer overrides in the session Inspector."){style={whiteSpace=WhiteSpace.Normal}});
    }

    void BiomeLinks(ObjectField biome,ObjectField noise,ObjectField water)
    {
        void Link(string label,ObjectField source,Action<BiomeProfile> apply)
        {
            biome.parent.Add(new Button(()=>{
                if(biome.value is not BiomeProfile b || !source.value)
                {status.text="Select a biome and the source asset first.";return;}
                Undo.RecordObject(b,label);
                apply(b);
                EditorUtility.SetDirty(b);
                status.text=b.name+" updated. Regenerate the preview.";
            }){text=label});
        }
        Link("Use selected Terrain noise",noise,b=>b.terrain=(NoiseTerrainAlgorithm)noise.value);
        Link("Use selected Liquid in first volume",water,b=>{
            if(b.liquids.Length==0) b.liquids=new[]{new WaterVolume{levels=new Vector2(profile.elevation.x,profile.seaLevel)}};
            b.liquids[0]??=new WaterVolume();
            b.liquids[0].liquid=(Liquid)water.value;
            Undo.RecordObject(profile,"Enable liquids");
            profile.generateLiquids=true;
            EditorUtility.SetDirty(profile);
        });
        foreach(string pageName in new[]{"Terrain","Liquids","Surfaces","Props"})
            biome.parent.Add(new Button(()=>navigate(pageName)){text="Configure "+pageName});
    }
}
