using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public sealed partial class WorldEditorWindow : EditorWindow
{
    [SerializeField] WorldProfile profile;
    [SerializeField] Vector3 origin;
    [SerializeField] bool guides=true;
    readonly WorldLoader preview=new();
    VisualElement fields,algorithmFields;
    HelpBox status;
    Scene previewScene;
    WorldGenerator previewData;
    Vector3 generatedOrigin;
    [SerializeField] bool showBiomes=true,showWater=true,showEdges=true,showProps;

    [MenuItem("Tools/Deep Waters/World Editor")]
    static void Open()=>GetWindow<WorldEditorWindow>("World Editor");

    void OnEnable()
    {
        SceneView.duringSceneGui+=DrawGrid;
        EditorApplication.playModeStateChanged+=PlayChanged;
        EditorSceneManager.sceneClosing+=Closing;
        EditorSceneManager.activeSceneChangedInEditMode+=SceneChanged;
    }
    void OnDisable()
    {
        ReleaseVariant();
        ReleaseTexture();
        SceneView.duringSceneGui-=DrawGrid;
        EditorApplication.playModeStateChanged-=PlayChanged;
        EditorSceneManager.sceneClosing-=Closing;
        EditorSceneManager.activeSceneChangedInEditMode-=SceneChanged;
        Clear();
    }
    void PlayChanged(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.ExitingEditMode) Clear();
        rootVisualElement.SetEnabled(state==PlayModeStateChange.EnteredEditMode);
    }
    void Closing(Scene scene,bool removing){if(scene==previewScene) Clear();}
    void SceneChanged(Scene oldScene,Scene newScene)=>Clear();

    public void CreateGUI()
    {
        var root=rootVisualElement;
        root.Clear();
        minSize=new Vector2(560,410);
        root.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode);
        var selection=new ObjectField("World profile"){objectType=typeof(WorldProfile),allowSceneObjects=false,value=profile};
        selection.RegisterValueChangedCallback(e=>{Clear();profile=(WorldProfile)e.newValue;Inspect();});
        root.Add(selection);
        var tools=new Toolbar();
        root.Add(tools);
        Presets(tools,selection);
        var worldActions=new Toolbar();
        root.Add(worldActions);
        worldActions.Add(new ToolbarButton(()=>{
            string path=EditorUtility.SaveFilePanelInProject("New world","World","asset","Save profile");
            if(string.IsNullOrEmpty(path)) return;
            var data=CreateInstance<WorldProfile>();
            AssetDatabase.CreateAsset(data,AssetDatabase.GenerateUniqueAssetPath(path));
            var noise=CreateInstance<NoiseTerrainAlgorithm>();
            noise.name="Seabed noise";
            AssetDatabase.AddObjectToAsset(noise,data);
            data.algorithm=noise;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            selection.value=data;
        }){text="New profile"});
        worldActions.Add(new ToolbarButton(()=>{
            if(!profile) return;
            Undo.RecordObject(profile,"Randomize world seed");
            profile.seed=System.Guid.NewGuid().ToString("N");
            EditorUtility.SetDirty(profile);
        }){text="Randomize seed"});
        var point=new Vector3Field("Preview origin"){value=origin};
        point.RegisterValueChangedCallback(e=>{origin=e.newValue;SceneView.RepaintAll();});
        point.style.flexGrow=1;
        worldActions.Add(point);
        SandboxTools(root,selection,point);
        var toggle=new Toggle("Scene grid and limits"){value=guides};
        toggle.RegisterValueChangedCallback(e=>{guides=e.newValue;SceneView.RepaintAll();});

        var layers=new Toolbar();
        root.Add(layers);
        layers.Add(toggle);
        void Overlay(string label,bool initial,System.Action<bool> set)
        {
            var t=new ToolbarToggle{text=label,value=initial};
            t.RegisterValueChangedCallback(e=>{set(e.newValue);SceneView.RepaintAll();});
            layers.Add(t);
        }
        Overlay("Biomes",showBiomes,x=>showBiomes=x);
        Overlay("Transitions",showEdges,x=>showEdges=x);
        Overlay("Liquids",showWater,x=>showWater=x);
        Overlay("Surfaces",showSurfaces,x=>showSurfaces=x);
        Overlay("Props",showProps,x=>showProps=x);
        var actions=new Toolbar();

        actions.Add(new ToolbarButton(()=>Generate(false)){text="Generate"});
        actions.Add(new ToolbarButton(()=>Generate(true)){text="Regenerate"});
        actions.Add(new ToolbarButton(Clear){text="Clear"});
        actions.Add(new ToolbarButton(ValidateGeneration){text="Validate"});
        status=new HelpBox("",HelpBoxMessageType.Info);
        var workspace=new VisualElement();
        workspace.style.flexDirection=FlexDirection.Row;
        workspace.style.flexGrow=1;
        workspace.style.minHeight=0;
        navigation=new ScrollView(ScrollViewMode.Vertical);
        navigation.style.width=125;
        workspace.Add(navigation);
        fields=new ScrollView();
        fields.style.flexGrow=1;
        fields.style.minWidth=0;
        workspace.Add(fields);
        root.Add(workspace);
        root.Add(actions);
        root.Add(status);
        Inspect();
    }

    void Inspect()
    {
        ReleaseVariant();
        ReleaseTexture();
        fields.Clear();
        navigation.Clear();
        seedInput.Unbind();
        seedInput.SetValueWithoutNotify("");
        seedInput.SetEnabled(profile!=null);
        Check();
        if(!profile){Pages();return;}
        var data=new SerializedObject(profile);
        seedInput.BindProperty(data.FindProperty("seed"));
        var inspector=new InspectorElement(data);
        var biome=AssetEditor<BiomeProfile>("Biomes",b=>{
            if(b.liquids.Length==0 && profile.generateLiquids)
            {
                var snapshot=Instantiate(profile);
                b.liquids=snapshot.liquids;
                DestroyImmediate(snapshot);
                EditorUtility.SetDirty(b);
            }
            Undo.RecordObject(profile,"Add biome");
            System.Array.Resize(ref profile.biomes,profile.biomes.Length+1);
            profile.biomes[^1]=b;
            EditorUtility.SetDirty(profile);
        });
        biome.parent.Add(new Button(()=>{
            if(biome.value is not BiomeProfile item || System.Array.IndexOf(profile.biomes,item)>=0) return;
            Undo.RecordObject(profile,"Add biome");
            System.Array.Resize(ref profile.biomes,profile.biomes.Length+1);
            profile.biomes[^1]=item;
            EditorUtility.SetDirty(profile);
        }){text="Associate existing biome"});
        if(profile.biomes.Length>0) biome.value=profile.biomes[0];
        var noise=AssetEditor<NoiseTerrainAlgorithm>("Terrain noise",null);
        noise.parent.Add(new Button(()=>{
            if(noise.value is not NoiseTerrainAlgorithm algorithm) return;
            Undo.RecordObject(profile,"Set terrain algorithm");
            profile.algorithm=algorithm;
            EditorUtility.SetDirty(profile);
        }){text="Set world algorithm"});
        var water=AssetEditor<Liquid>("Liquids",null);
        if(profile.liquids.Length>0 && profile.liquids[0]!=null) water.value=profile.liquids[0].liquid;
        water.parent.Add(new Button(()=>{
            if(water.value is not Liquid liquid) return;
            Undo.RecordObject(profile,"Assign default liquid");
            if(profile.liquids.Length==0) profile.liquids=new[]{new WaterVolume{levels=new Vector2(profile.elevation.x,profile.seaLevel)}};
            profile.liquids[0]??=new WaterVolume();
            profile.liquids[0].liquid=liquid;
            profile.generateLiquids=true;
            EditorUtility.SetDirty(profile);
        }){text="Set first world liquid"});
        noise.GetFirstAncestorOfType<Foldout>().text="Terrain";
        BiomeLinks(biome,noise,water);
        void Options(ObjectField owner,params string[] keys)
        {
            foreach(string key in keys)
            {
                var field=new PropertyField(data.FindProperty(key));
                field.Bind(data);
                owner.parent.Add(field);
            }
        }
        Options(noise,"mode","tiles","transition","edges","terrainMaterial","cliffMaterial");
        Options(water,"generateLiquids","seaLevel","liquids");
        Options(biome,"biomes","distribution","overrides");
        SurfaceTools();
        PropTools();
        foreach(var key in new[]{"dimensions","chunkSize","resolution","elevation","mode","algorithm","generateLiquids","generateProps"})
        {
            var field=new PropertyField(data.FindProperty(key));
            field.Bind(data);
            fields.Add(field);
        }
        var advanced=new VisualElement();
        var foldout=new Foldout{text="Advanced · full profile",value=false};
        foldout.Add(inspector);
        advanced.Add(foldout);
        fields.Add(advanced);
        algorithmFields=new VisualElement();
        fields.Add(algorithmFields);
        algorithmFields.TrackPropertyValue(data.FindProperty("algorithm"),_=>InspectAlgorithm());
        inspector.TrackSerializedObjectValue(data,_=>{
            if(previewData!=null) status.text="World edited. Regenerate for seed, terrain, biome or liquid changes. Otherwise refresh the affected layer.";
            SceneView.RepaintAll();
        });
        InspectAlgorithm();
        Pages();
        SceneView.RepaintAll();
    }

    ObjectField AssetEditor<T>(string label,System.Action<T> added,VisualElement parent=null) where T:ScriptableObject
    {
        var section=new Foldout{text=label,value=false};
        (parent??fields).Add(section);
        var select=new ObjectField("Edit asset"){objectType=typeof(T),allowSceneObjects=false};
        section.Add(select);
        AssetActions(section,select);
        var body=new VisualElement();
        select.RegisterValueChangedCallback(e=>{
            body.Clear();
            if(e.newValue) body.Add(new InspectorElement(e.newValue));
        });
        section.Add(new Button(()=>{
            var path=EditorUtility.SaveFilePanelInProject("New "+typeof(T).Name,typeof(T).Name,"asset","Save asset");
            if(string.IsNullOrEmpty(path)) return;
            var item=CreateInstance<T>();
            if(item is AssetDefinition definition) definition.displayName=System.IO.Path.GetFileNameWithoutExtension(path);
            if(item is BiomeProfile biome) biome.displayName=System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(item,AssetDatabase.GenerateUniqueAssetPath(path));
            added?.Invoke(item);
            select.value=item;
        }){text=parent!=null?"Create "+label:added==null?"Create asset":"Create and add to world"});
        section.Add(body);
        return select;
    }

    void ValidateGeneration()
    {
        if(!Check()) return;
        try
        {
            var data=new WorldGenerator(profile);
            data.ValidateTiles();
            new PropDistribution(preview,data).ValidateProfiles();
            status.text=$"Valid grid · {data.WaterBoxes().Count} water volumes";
        }
        catch(System.Exception ex) {status.messageType=HelpBoxMessageType.Error;status.text=ex.Message;}
    }

    void InspectAlgorithm()
    {
        algorithmFields.Clear();
        if(!profile || !profile.algorithm) return;
        var fold=new Foldout{text="Algorithm settings · "+profile.algorithm.name,value=true};
        fold.Add(new InspectorElement(profile.algorithm));
        algorithmFields.Add(fold);
    }

    bool Check()
    {
        string error=profile?profile.Problem():"Select or create a profile.";
        status.messageType=error==null?HelpBoxMessageType.Info:HelpBoxMessageType.Warning;
        status.text=error??$"{profile.dimensions.x*profile.chunkSize} × {profile.dimensions.y*profile.chunkSize} m. Regenerate after editing.";
        return error==null;
    }

    void Generate(bool replace)
    {
        if(!Check()) return;
        if(EditorApplication.isPlayingOrWillChangePlaymode || StageUtility.GetCurrentStageHandle()!=StageUtility.GetMainStageHandle())
        {status.text="Use the main stage in Edit Mode.";return;}
        if(preview.Count>0 && !replace) {status.text="Preview exists. Use Regenerate.";return;}
        Clear();
        previewScene=SceneManager.GetActiveScene();
        try
        {
            var data=new WorldGenerator(profile);
            preview.Load(data,origin,previewScene);
            previewData=data;
            Population();
            generatedOrigin=origin;
            status.text=$"{preview.Count} tiles · {preview.CliffCount} cliffs · {preview.Regions.Count} water volumes · {preview.Props.Count} props.";
            SceneView.lastActiveSceneView?.Frame(Limits(),false);
        }
        catch(System.Exception error) {status.messageType=HelpBoxMessageType.Error;status.text=error.Message;}
    }

    void Clear()
    {
        previewData=null;
        labels=null;
        preview.Dispose();
        Population();
        if(status!=null) status.text="Preview cleared.";
        SceneView.RepaintAll();
    }

    Bounds Limits()
    {
        var size=new Vector3(profile.dimensions.x*profile.chunkSize,profile.elevation.y-profile.elevation.x,
            profile.dimensions.y*profile.chunkSize);
        return new Bounds(origin+Vector3.up*profile.elevation.x+size*.5f,size);
    }
    void DrawGrid(SceneView view)
    {
        if(!guides || !profile || Event.current.type!=EventType.Repaint || EditorApplication.isPlayingOrWillChangePlaymode ||
            StageUtility.GetCurrentStageHandle()!=StageUtility.GetMainStageHandle() || profile.Problem()!=null) return;
        DrawLayers();
        var b=Limits();
        using var color=new Handles.DrawingScope(Color.cyan);
        Handles.DrawWireCube(b.center,b.size);
        var corner=b.min+Vector3.up*b.size.y;
        for(int i=1;i<profile.dimensions.x;i++)
        {
            var p=corner+Vector3.right*(i*profile.chunkSize);
            Handles.DrawLine(p,p+Vector3.forward*b.size.z);
        }
        for(int j=1;j<profile.dimensions.y;j++)
        {
            var p=corner+Vector3.forward*(j*profile.chunkSize);
            Handles.DrawLine(p,p+Vector3.right*b.size.x);
        }
    }

    void DrawLayers()
    {
        var data=previewData;
        if(data==null) return;
        var size=data.TileSize;
        var start=generatedOrigin+Vector3.up*(data.Base+size.y);
        for(int z=0;z<data.Dimensions.y;z++)
        for(int x=0;x<data.Dimensions.x;x++)
        {
            var cell=new Vector2Int(x,z);
            var pos=start+new Vector3(x*size.x,0,z*size.z);
            var biome=data.Biome(cell);
            if(showBiomes && biome)
            {
                using var layer=new Handles.DrawingScope(biome.mapColor);
                var center=pos+new Vector3(size.x*.5f,0,size.z*.5f);
                Handles.DrawWireCube(center,new Vector3(size.x*.94f,0,size.z*.94f));
                Handles.Label(center,biome.displayName);
            }
            if(!showEdges) continue;
            void Edge(Vector2Int next,Vector3 a,Vector3 b)
            {
                if(!data.Inside(next)) return;
                float factor=data.Connection(cell,next).factor;
                using var layer=new Handles.DrawingScope(Color.Lerp(Color.red,Color.green,factor));
                Handles.DrawAAPolyLine(4,pos+a,pos+a+b);
            }
            var dx=Vector3.right*size.x;
            var dz=Vector3.forward*size.z;
            Edge(cell+Vector2Int.right,dx,dz);
            Edge(cell+Vector2Int.up,dz,dx);
        }
        if(showProps)
        {
            using var markers=new Handles.DrawingScope(Color.yellow);
            int step=Mathf.Max(1,Mathf.CeilToInt(preview.Props.Count/3000f));
            for(int i=0;i<preview.Props.Count;i+=step)
            {
                var prop=preview.Props[i];
                if(prop.instance) Handles.DrawLine(prop.Position,prop.Position+Vector3.up*3,3);
            }
        }
        if(showSurfaces) DrawSurfaceLabels(data,start);
        if(!showWater) return;
        foreach(var region in preview.Regions)
        {
            if(!region) continue;
            var box=region.RegionCollider;
            using var water=new Handles.DrawingScope(new Color(.1f,.48f,1));
            Handles.DrawWireCube(region.transform.position,box.size);
            if(region.HasSurface)
            {
                var p=region.transform.position+Vector3.up*(box.size.y*.5f);
                var x=Vector3.right*(box.size.x*.5f);var z=Vector3.forward*(box.size.z*.5f);
                Handles.DrawSolidRectangleWithOutline(new[]{p-x-z,p-x+z,p+x+z,p+x-z},new Color(0,.6f,1,.08f),Color.cyan);
            }
        }
    }
}
