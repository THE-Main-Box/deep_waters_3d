using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class WorldEditorWindow
{
    [SerializeField] SurfaceTexture recipe=new();
    [SerializeField] bool showSurfaces;
    Texture2D temporary;
    Image textureView;
    SurfaceDefinition[,] labels;

    void ReleaseTexture()
    {
        if(textureView!=null) textureView.image=null;
        if(temporary && !EditorUtility.IsPersistent(temporary)) DestroyImmediate(temporary);
        temporary=null;
    }

    internal static void CreateAppearance(SurfaceDefinition item)
    {
        item.displayName=item.name;
        var layer=new TerrainLayer{name="Terrain layer"};
        AssetDatabase.AddObjectToAsset(layer,item);
        item.layer=layer;
        var material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Mesh material"};
        AssetDatabase.AddObjectToAsset(material,item);
        item.meshMaterial=material;
        EditorUtility.SetDirty(item);
    }

    void SurfaceTools()
    {
        var section=new Foldout{text="Surfaces",value=false};
        fields.Add(section);
        section.Add(new Button(()=>{
            if(previewData==null){status.text="Generate a terrain first.";return;}
            try
            {
                preview.RegenerateSurfaces();
                labels=null;
                status.messageType=HelpBoxMessageType.Info;
                status.text="Surfaces updated. Regenerate props that filter by surface.";
                SceneView.RepaintAll();
            }
            catch(Exception e){status.messageType=HelpBoxMessageType.Error;status.text=e.Message;}
        }){text="Regenerate surfaces"});

        ObjectField Edit<T>(string title,T current,Action<T> initialize=null) where T:ScriptableObject
        {
            var fold=new Foldout{text=title,value=false};
            section.Add(fold);
            var select=new ObjectField("Edit asset"){objectType=typeof(T),allowSceneObjects=false};
            var inspector=new VisualElement();
            void Bind(T item)
            {
                inspector.Clear();
                if(item) inspector.Add(new InspectorElement(item));
            }
            select.RegisterValueChangedCallback(e=>Bind(e.newValue as T));
            fold.Add(select);
            AssetActions(fold,select);
            fold.Add(new Button(()=>{
                string path=EditorUtility.SaveFilePanelInProject("Create "+title,typeof(T).Name,"asset","Save asset");
                if(string.IsNullOrEmpty(path)) return;
                var item=CreateInstance<T>();
                AssetDatabase.CreateAsset(item,AssetDatabase.GenerateUniqueAssetPath(path));
                initialize?.Invoke(item);
                EditorUtility.SetDirty(item);
                AssetDatabase.SaveAssetIfDirty(item);
                select.value=item;
            }){text="Create "+title});
            fold.Add(inspector);
            select.SetValueWithoutNotify(current);
            Bind(current);
            return select;
        }

        var library=Edit<SurfaceLibrary>("Library",profile.surfaces?profile.surfaces.library:null);
        var definition=Edit<SurfaceDefinition>("Surface",null,item=>{
            CreateAppearance(item);
            if(library.value is SurfaceLibrary list)
            {
                Undo.RecordObject(list,"Add surface");
                Array.Resize(ref list.surfaces,list.surfaces.Length+1);
                list.surfaces[^1]=item;
                EditorUtility.SetDirty(list);
                AssetDatabase.SaveAssetIfDirty(list);
            }
        });
        var maps=new Foldout{text="Imported maps & shader",value=false};
        section.Add(maps);
        definition.RegisterValueChangedCallback(e=>{
            maps.Clear();
            if(e.newValue is not SurfaceDefinition surface) return;
            var watcher=new VisualElement();
            maps.Add(watcher);
            var contents=new VisualElement();
            maps.Add(contents);
            var obj=new SerializedObject(surface);
            void Refresh()
            {
                contents.Clear();
                contents.Add(new HelpBox("Edits shared assets. Terrain repeat uses Surface → Metres. After painting, regenerate props filtered by surface.",HelpBoxMessageType.Info));
                if(surface.layer) contents.Add(new InspectorElement(surface.layer));
                if(surface.meshMaterial) contents.Add(new InspectorElement(surface.meshMaterial));
            }
            watcher.TrackPropertyValue(obj.FindProperty("layer"),_=>Refresh());
            watcher.TrackPropertyValue(obj.FindProperty("meshMaterial"),_=>Refresh());
            Refresh();
        });
        section.Add(new Button(()=>{
            if(library.value is not SurfaceLibrary source) return;
            var menu=new GenericMenu();
            foreach(var item in source.surfaces)
                if(item) menu.AddItem(new GUIContent(item.displayName),definition.value==item,()=>definition.value=item);
            if(menu.GetItemCount()>0) menu.ShowAsContext();
        }){text="Edit from surface library"});
        var composition=Edit("Profile",profile.surfaces,p=>p.library=library.value as SurfaceLibrary);
        section.Add(new Button(()=>{
            if(!(composition.value is SurfaceProfile target) || !target.library)
            {status.text="Select a profile and set its library.";return;}
            var menu=new GenericMenu();
            foreach(var item in target.library.surfaces)
            {
                if(!item) continue;
                menu.AddItem(new GUIContent(item.displayName+" ("+item.name+")"),false,()=>{
                    Undo.RecordObject(target,"Add surface rule");
                    Array.Resize(ref target.rules,target.rules.Length+1);
                    target.rules[^1]=new SurfaceRule{surface=item};
                    EditorUtility.SetDirty(target);
                    definition.value=item;
                });
            }
            if(menu.GetItemCount()==0) status.text="Add surfaces to the library first.";
            else menu.ShowAsContext();
        }){text="Add rule from library"});
        Edit<NoiseSurfaceDistribution>("Noise algorithm",null);
        section.Add(new Button(()=>{
            if(!(composition.value is SurfaceProfile selected)) return;
            Undo.RecordObject(profile,"Set world surface profile");
            profile.surfaces=selected;
            EditorUtility.SetDirty(profile);
        }){text="Use profile as world default"});
        var biome=new ObjectField("Biome"){objectType=typeof(BiomeProfile),allowSceneObjects=false};
        section.Add(biome);
        section.Add(new Button(()=>{
            if(!(biome.value is BiomeProfile target) || !(composition.value is SurfaceProfile selected)) return;
            Undo.RecordObject(target,"Assign biome surfaces");
            target.surfaces=selected;
            EditorUtility.SetDirty(target);
        }){text="Assign profile to biome"});

        var textures=new Foldout{text="Procedural texture",value=false};
        section.Add(textures);
        var window=new SerializedObject(this);
        var options=new PropertyField(window.FindProperty("recipe"));
        options.Bind(window);
        textures.Add(options);
        textureView=new Image{scaleMode=ScaleMode.ScaleToFit};
        textureView.style.height=160;
        textures.Add(textureView);
        var input=new ObjectField("Saved or imported"){objectType=typeof(Texture2D),allowSceneObjects=false};
        textures.Add(new Button(()=>{
            try
            {
                var next=recipe.Generate();
                ReleaseTexture();
                temporary=next;
                temporary.hideFlags=HideFlags.HideAndDontSave;
                textureView.image=temporary;
            }
            catch(Exception e){status.text=e.Message;}
        }){text="Generate / refresh preview"});
        textures.Add(new Button(()=>{
            if(!temporary){status.text="Generate a texture preview first.";return;}
            string path=EditorUtility.SaveFilePanelInProject("Save texture",temporary.name,"asset","Save repeating texture");
            if(string.IsNullOrEmpty(path)) return;
            temporary.hideFlags=HideFlags.None;
            AssetDatabase.CreateAsset(temporary,AssetDatabase.GenerateUniqueAssetPath(path));
            input.value=temporary;
            temporary=null;
        }){text="Save texture asset"});
        textures.Add(input);
        textures.Add(new Button(()=>{
            var s=definition.value as SurfaceDefinition;
            var texture=input.value as Texture2D;
            if(!s || !s.layer || !texture){status.text="Select a surface, TerrainLayer and saved texture.";return;}
            Undo.RecordObject(s.layer,"Assign surface texture");
            s.layer.diffuseTexture=texture;
            EditorUtility.SetDirty(s.layer);
            if(s.meshMaterial && s.meshMaterial.HasProperty("_BaseMap"))
            {
                Undo.RecordObject(s.meshMaterial,"Assign mesh texture");
                s.meshMaterial.SetTexture("_BaseMap",texture);
                s.meshMaterial.SetTextureScale("_BaseMap",new Vector2(1/Mathf.Max(.001f,s.metres.x),1/Mathf.Max(.001f,s.metres.y)));
                EditorUtility.SetDirty(s.meshMaterial);
            }
            status.text="Texture assigned. Regenerate surfaces to update the preview.";
        }){text="Apply to selected layer and material",tooltip="Edits the selected assets, including shared ones."});
    }

    void DrawSurfaceLabels(WorldGenerator data,Vector3 origin)
    {
        bool sample=labels==null;
        labels??=new SurfaceDefinition[data.Dimensions.x,data.Dimensions.y];
        for(int z=0;z<data.Dimensions.y;z++)
        for(int x=0;x<data.Dimensions.x;x++)
        {
            var p=origin+new Vector3((x+.5f)*data.TileSize.x,0,(z+.36f)*data.TileSize.z);
            if(sample) labels[x,z]=preview.SampleSurface(p);
            var surface=labels[x,z];
            if(!surface) continue;
            using var color=new Handles.DrawingScope(surface.mapColor);
            Handles.DrawSolidDisc(p,Vector3.up,data.TileSize.x*.025f);
            Handles.Label(p,surface.displayName);
        }
    }
}
