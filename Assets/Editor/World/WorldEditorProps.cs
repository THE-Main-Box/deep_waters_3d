using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class WorldEditorWindow
{
    Editor variantEditor;
    Mesh previewMesh;
    AssetDefinition previewAsset;
    void ReleaseVariant()
    {
        if(variantEditor) DestroyImmediate(variantEditor);
        if(previewMesh) DestroyImmediate(previewMesh);
        previewMesh=null;
        previewAsset=null;
    }

    void PropTools()
    {
        var assets=new Foldout{text="Assets",value=false};
        fields.Add(assets);
        var shape=new EnumField("Generator",GeologyShape.Rock);
        assets.Add(shape);
        var quick=new VisualElement();
        assets.Add(quick);
        var library=AssetEditor<AssetLibrary>("Asset library",null,assets);
        var definition=AssetEditor<AssetDefinition>("Definition",item=>{
            if(library.value is AssetLibrary list) AddAsset(list,item);
        },assets);
        assets.Add(new Button(()=>{
            if(library.value is AssetLibrary list && definition.value is AssetDefinition item) AddAsset(list,item);
            else status.text="Choose both a library and a definition.";
        }){text="Add definition to library"});
        var model=new ObjectField("Prefab or model"){objectType=typeof(GameObject),allowSceneObjects=false};
        quick.Add(model);
        quick.Add(new Button(()=>{
            if(model.value is not GameObject prefab || !PrefabUtility.IsPartOfPrefabAsset(prefab))
            {status.text="Choose a prefab or imported model from Project.";return;}
            var path=EditorUtility.SaveFilePanelInProject("New definition",prefab.name,"asset","Save prefab definition");
            if(string.IsNullOrEmpty(path)) return;
            definition.value=NewPrefabDefinition(path,prefab);
            status.text="Definition ready. Preview and register it below.";
        }){text="Create from prefab or model",tooltip="Keeps original materials and colliders by default."});
        quick.Add(new Button(()=>{
            if(model.value) AssetDatabase.OpenAsset(model.value);
            else status.text="Select a prefab to edit its components.";
        }){text="Open source prefab",tooltip="Edits the shared original. Imported models may require a prefab variant."});
        var geology=AssetEditor<GeologyGenerator>("Geology generator",null,assets);
        assets.Add(new Button(()=>{
            if(!(definition.value is AssetDefinition item) || !(geology.value is GeologyGenerator generator))
            {status.text="Choose a definition and generator.";return;}
            Undo.RecordObject(item,"Assign procedural geometry");
            item.source=AssetSource.Procedural;
            item.generator=generator;
            EditorUtility.SetDirty(item);
            ReleaseVariant();
        }){text="Assign generator to definition"});

        if(profile.props) library.value=profile.props.library;
        definition.RegisterValueChangedCallback(e=>{
            var item=e.newValue as AssetDefinition;
            model.value=item && item.source==AssetSource.Prefab && item.prefabs.Length>0?item.prefabs[0]:null;
            geology.value=item?item.generator as GeologyGenerator:null;
            if(item) definition.GetFirstAncestorOfType<Foldout>().value=true;
            if(geology.value) geology.GetFirstAncestorOfType<Foldout>().value=true;
        });
        quick.Add(new Button(()=>{
            var path=EditorUtility.SaveFilePanelInProject("New procedural asset",shape.value.ToString(),"asset","Save definition with generator");
            if(!string.IsNullOrEmpty(path)) definition.value=NewGeology(path,(GeologyShape)shape.value);
        }){text="New procedural asset"});
        quick.Add(new Button(()=>{
            if(!(library.value is AssetLibrary list)){status.text="Choose an asset library.";return;}
            var menu=new GenericMenu();
            foreach(var entry in list.assets)
                if(entry) menu.AddItem(new GUIContent(entry.displayName),entry==definition.value,()=>definition.value=entry);
            if(menu.GetItemCount()>0) menu.ShowAsContext();
            else status.text="Empty library. Create a procedural asset.";
        }){text="Edit from library"});
        quick.Add(new Button(()=>{
            if(!(definition.value is AssetDefinition item)) return;
            Undo.RecordObject(item,"Randomize geometry");
            item.seed=Guid.NewGuid().ToString("N");
            EditorUtility.SetDirty(item);
            ReleaseVariant();
        }){text="Randomize asset seed"});

        var number=new IntegerField("Variant (1-based)"){value=1};
        assets.Add(number);
        definition.RegisterValueChangedCallback(_=>ReleaseVariant());
        number.RegisterValueChangedCallback(_=>ReleaseVariant());
        var image=new IMGUIContainer(()=>{
            if(!variantEditor || !variantEditor.HasPreviewGUI()) return;
            var area=GUILayoutUtility.GetRect(100,195,GUILayout.ExpandWidth(true));
            variantEditor.OnInteractivePreviewGUI(area,EditorStyles.helpBox);
        });
        void RefreshVariant()
        {
            ReleaseVariant();
            if(!(definition.value is AssetDefinition item)){status.text="Choose a definition.";return;}
            try
            {
                if(item.Problem() is string error) throw new ArgumentException(error);
                int index=number.value-1;
                if(index<0 || index>=item.Count) throw new ArgumentException("Choose a variant from 1 to "+item.Count);
                UnityEngine.Object target;
                if(item.source==AssetSource.Prefab) target=item.prefabs[index];
                else if(item.source==AssetSource.SavedMeshes) target=item.meshes[index];
                else
                {
                    previewMesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};
                    item.BuildVariant(previewMesh,index);
                    target=previewMesh;
                }
                variantEditor=Editor.CreateEditor(target);
                previewAsset=item;
                image.MarkDirtyRepaint();
            }
            catch(Exception ex){ReleaseVariant();status.text=ex.Message;}
        }
        assets.Add(new Button(RefreshVariant){text="Generate / refresh variant"});
        assets.Add(new Button(()=>{
            if(!(definition.value is AssetDefinition item) || item.source!=AssetSource.Procedural ||
                number.value<1 || number.value>item.variants){status.text="Choose a procedural variant.";return;}
            Undo.RecordObject(item,"Change one variant");
            item.Reseed(number.value-1);
            EditorUtility.SetDirty(item);
            RefreshVariant();
            status.text="Variant changed. Regenerate props to update placed instances.";
        }){text="Reroll only this variant"});
        assets.Add(image);
        assets.Add(new Button(()=>{
            if(!previewAsset || !previewMesh){status.text="Generate a procedural variant first.";return;}
            var path=EditorUtility.SaveFilePanelInProject("Save mesh",previewMesh.name,"asset","Save mesh asset");
            if(string.IsNullOrEmpty(path)) return;
            var saved=Instantiate(previewMesh);
            saved.name=previewMesh.name;
            saved.hideFlags=HideFlags.None;
            AssetDatabase.CreateAsset(saved,AssetDatabase.GenerateUniqueAssetPath(path));
            Undo.RecordObject(previewAsset,"Add saved geometry");
            Array.Resize(ref previewAsset.meshes,previewAsset.meshes.Length+1);
            previewAsset.meshes[^1]=saved;
            EditorUtility.SetDirty(previewAsset);
            AssetDatabase.SaveAssetIfDirty(previewAsset);
            status.text="Saved. Select SavedMeshes to use baked variants.";
        }){text="Save variant mesh"});

        assets.Add(new Button(()=>SaveVariantPrefab(number.value-1)){text="Save variant prefab"});
        var props=new Foldout{text="Props",value=false};
        fields.Add(props);
        population=new Label();
        population.style.whiteSpace=WhiteSpace.Normal;
        var distribution=new Foldout{text="Distribution"};
        fields.Add(distribution);
        distribution.Add(population);
        distribution.Add(new HelpBox("Density targets instances per 1000 m². Check filters, spacing and Max Instances before raising Placement Passes. Clustering concentrates candidates and can reduce acceptance.",HelpBoxMessageType.Info));
        distribution.Add(new Button(()=>navigate("Props")){text="Edit rules in Props"});
        Population();
        var enabled=new Toggle("Generate props");
        enabled.BindProperty(new SerializedObject(profile).FindProperty("generateProps"));
        props.Add(enabled);
        var settings=AssetEditor<PropProfile>("Prop profile",item=>{
            item.library=library.value as AssetLibrary;
            EditorUtility.SetDirty(item);
        },props);
        settings.RegisterValueChangedCallback(e=>{
            if(e.newValue is PropProfile target) library.value=target.library;
        });
        if(profile.props)
        {
            settings.value=profile.props;
            settings.GetFirstAncestorOfType<Foldout>().value=true;
        }
        props.Add(new Button(()=>{
            if(settings.value is not PropProfile target){status.text="Select a prop profile.";return;}
            var menu=new GenericMenu();
            for(int i=0;i<target.rules.Length;i++)
            {
                var asset=target.rules[i]?.asset;
                if(asset) menu.AddItem(new GUIContent((i+1)+" · "+asset.displayName),false,()=>{
                    definition.value=asset;
                    navigate("Assets");
                });
            }
            if(menu.GetItemCount()>0) menu.ShowAsContext();
            else status.text="For tags use Assets → Edit from library.";
        }){text="Edit asset from rule"});
        void RegisterSelected()
        {
            if(!(definition.value is AssetDefinition item)){status.text="Select a definition in Assets first.";return;}
            try
            {
                var target=Register(profile,item,settings.value as PropProfile);
                settings.value=target;
                library.value=target.library;
                status.text="Registered in "+target.name+". Regenerate props to see changes.";
            }
            catch(Exception ex){status.text=ex.Message;}
        }
        assets.Add(new Button(RegisterSelected){text="Register in library + add to prop profile"});
        props.Add(new Button(RegisterSelected){text="Register selected definition"});
        props.Add(new Button(()=>navigate("Distribution")){text="View distribution report"});
        props.Add(new Button(()=>{
            if(!(settings.value is PropProfile target) || !(definition.value is AssetDefinition item) || !target.library)
            {status.text="Select a definition and a profile with a library.";return;}
            AddAsset(target.library,item);
            Undo.RecordObject(target,"Add distribution rule");
            Array.Resize(ref target.rules,target.rules.Length+1);
            target.rules[^1]=new PropRule{asset=item};
            EditorUtility.SetDirty(target);
        }){text="Add selected definition as rule"});
        var biome=new ObjectField("Optional biome"){objectType=typeof(BiomeProfile),allowSceneObjects=false};
        props.Add(biome);
        props.Add(new Button(()=>{
            if(!(settings.value is PropProfile target)){status.text="Choose a profile.";return;}
            if(biome.value is BiomeProfile region)
            {
                Undo.RecordObject(region,"Assign biome props");
                region.props=target;
                EditorUtility.SetDirty(region);
            }
            else
            {
                Undo.RecordObject(profile,"Assign world props");
                profile.props=target;
                EditorUtility.SetDirty(profile);
            }
        }){text="Assign to biome or world default"});
        props.Add(new Button(()=>{
            if(previewData==null){status.text="Generate terrain first.";return;}
            try
            {
                preview.RegenerateProps();
                Population();
                status.messageType=HelpBoxMessageType.Info;
                status.text=preview.Props.Count+" props in preview.";
                SceneView.RepaintAll();
            }
            catch(Exception ex){status.messageType=HelpBoxMessageType.Error;status.text=ex.Message;}
        }){text="Regenerate props"});
        props.Add(new Button(()=>{
            preview.ClearProps();
            Population();
            status.text="Props cleared.";
            SceneView.RepaintAll();
        }){text="Clear props"});
    }

    internal static AssetDefinition NewPrefabDefinition(string path,GameObject prefab)
    {
        var item=CreateInstance<AssetDefinition>();
        item.displayName=prefab.name;
        item.source=AssetSource.Prefab;
        item.prefabs=new[]{prefab};
        AssetDatabase.CreateAsset(item,AssetDatabase.GenerateUniqueAssetPath(path));
        return item;
    }

    static void AddAsset(AssetLibrary list,AssetDefinition item)
    {
        if(Array.IndexOf(list.assets,item)>=0) return;
        Undo.RecordObject(list,"Add environmental asset");
        Array.Resize(ref list.assets,list.assets.Length+1);
        list.assets[^1]=item;
        EditorUtility.SetDirty(list);
    }
}
