using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using B=InternalExternalStructureBlueprint;
using View=StructureComponent.Representation;

public sealed partial class ConstructionWindow : EditorWindow
{
    B asset,draft;
    ConstructionStage stage;
    Transform frame;
    SceneView previewView;
    bool previousLighting;
    View inside,outside;
    int active,floor,turns;
    Side mode=Side.Interior, target=Side.Interior;
    string partTool,propTool,selected;
    Vector3Int? cell;
    Tool tool=Tool.Move;
    Vector2 scroll;
    bool center,reticle=true,global;
    Vector3 snap;
    B.Node Node=>draft.Nodes[active];
    internal B.Placement Prop=>selected==null?null:Node.GetProp(selected);
    internal B Draft=>draft;
    internal View Interior=>inside;
    internal View Exterior=>outside;
    static readonly Vector3Int[] dirs={Vector3Int.forward,Vector3Int.right,Vector3Int.back,Vector3Int.left,Vector3Int.up,Vector3Int.down};

    [MenuItem("Tools/Deep Waters/Construction")]
    static void Open()=>GetWindow<ConstructionWindow>("Construction");

    void OnEnable()
    {
        SceneView.duringSceneGui+=Viewport;
        Undo.undoRedoEvent+=Restore;
        saveChangesMessage="Save the construction draft to the selected blueprint?";
    }

    void OnDisable()
    {
        CloseComponents();
        ClearForms();
        SceneView.duringSceneGui-=Viewport;
        Undo.undoRedoEvent-=Restore;
        ClosePreview();
        if(draft) DestroyImmediate(draft);
    }
    void ClosePreview()
    {
        if(previewView) previewView.sceneLighting=previousLighting;
        previewView=null;
        inside?.Dispose(); outside?.Dispose();
        inside=outside=null;
        if(frame) DestroyImmediate(frame.gameObject);
        if(stage && StageUtility.GetCurrentStage()==stage) StageUtility.GoToMainStage();
        stage=null;
    }

    void Preview()
    {
        ClosePreview();
        stage=CreateInstance<ConstructionStage>();
        StageUtility.GoToStage(stage,true);
        frame=new GameObject("Draft").transform;
        StageUtility.PlaceGameObjectInCurrentStage(frame.gameObject);
        frame.gameObject.hideFlags=HideFlags.HideInHierarchy|HideFlags.DontSave;
        inside=new View(frame,Side.Interior);
        outside=new View(frame,Side.Exterior);
        Refresh();
        var view=GetWindow<SceneView>();
        previewView=view;
        previousLighting=view.sceneLighting;
        view.sceneLighting=false;
        FocusNode(view);
    }

    internal void Load(B source)
    {
        pickDevice=null;candidate=null;bench=null;issues.Clear();
        ClosePreview();
        if(draft) DestroyImmediate(draft);
        asset=source;
        draft=asset?asset.Copy():null;
        // Runtime copies are read-only in the Inspector. This temporary copy is the editing surface.
        if(draft) draft.hideFlags &= ~HideFlags.NotEditable;
        active=floor=0;
        ShowPanel(Panel.Build);
        expanded.Clear();
        Cancel();
        hasUnsavedChanges=false;
        if(!draft) return;
        if(draft.Nodes.Count==0) draft.AddNode();
        expanded.Add(Node.id);
        expanded.Add(Node.id+"/props");
        if(Compatible(draft.models)) Preview();
    }

    public override void SaveChanges()
    {
        Apply();
        if(asset) AssetDatabase.SaveAssetIfDirty(asset);
        base.SaveChanges();
        ShowNotification(new GUIContent("Blueprint saved"));
    }

    void Apply()
    {
        if(!asset || !draft) return;
        Undo.RegisterCompleteObjectUndo(asset,"Apply construction");
        var flags=asset.hideFlags;
        var title=asset.name;
        EditorUtility.CopySerialized(draft,asset);
        asset.hideFlags=flags;
        asset.name=title;
        EditorUtility.SetDirty(asset);
        hasUnsavedChanges=false;
    }

    void Record(bool propsOnly=false)
    {
        Undo.RegisterCompleteObjectUndo(draft,propsOnly?PropEdit:"Edit construction");
        hasUnsavedChanges=true;
    }

    void Restore(in UndoRedoInfo info)
    {
        if(componentRoot && info.undoName!=PropEdit && info.undoName!="Edit construction") return;
        CloseComponents();
        ClearForms();
        pickDevice=null;candidate=null;bench=null;issues.Clear();
        if(info.undoName=="Construction • Anchors") {Cancel();hasUnsavedChanges=true;return;}
        if(!draft || (info.undoName!=PropEdit && info.undoName!="Edit construction")) return;
        active=Mathf.Clamp(active,0,draft.Nodes.Count-1);
        bool propsOnly=info.undoName==PropEdit;
        if(!propsOnly || Prop==null) Cancel();
        hasUnsavedChanges=true;
        Refresh(propsOnly);
    }

    void Cancel()
    {
        pickingSurface=false;pendingPool=null;cut=null;anchor=null;partTool=propTool=selected=null;
        exteriorSelection=false;
        cell=null;
        Repaint();
        SceneView.RepaintAll();
    }

    void Refresh(bool propsOnly=false)
    {
        if(!frame || !draft.models) return;
        if(propsOnly)
        {
            inside.SyncProps(draft,Node);
            outside.SyncProps(draft,Node);
        }
        else
        {
            inside.PreviewFloor=outside.PreviewFloor=singleFloor?floor:null;
            inside.HideRoof=outside.HideRoof=hideRoof;
            inside.HideWalls=outside.HideWalls=hideWalls;
            inside.Build(draft,Node);
            outside.Build(draft,Node);
        }
        Arrange();
    }

    void Arrange()
    {
        if(frame)
        {
            frame.rotation=Quaternion.Inverse(Node.rotation);
            frame.position=-(frame.rotation*Node.position);
            Bounds b=inside.root.GetComponent<MeshFilter>().sharedMesh.bounds;
            outside.root.position=mode==Side.Both?Vector3.right*(b.size.x+draft.cellSize.x):Vector3.zero;
            inside.root.gameObject.SetActive(mode!=Side.Exterior);
            outside.root.gameObject.SetActive(mode!=Side.Interior);
        }
        SceneView.RepaintAll();
        Repaint();
    }

    bool Compatible(ModelSet set)
    {
        if(!set) return false;
        foreach(var n in draft.Nodes)
        {
            foreach(var p in n.Parts)
            {
                var def=set.Part(p.type);
                if(def==null || def.footprint.Count!=p.cells.Count) return false;
                foreach(var v in def.footprint)
                {
                    var offset=v;
                    for(int i=0;i<p.turns;i++) offset=new(offset.z,offset.y,-offset.x);
                    if(!p.cells.Contains(p.anchor+offset)) return false;
                }
            }
            foreach(var p in n.Props) if(set.Prop(p.type)==null) return false;
        }
        return true;
    }

    bool settings;
    enum Panel { Build, Edit, Portals, Wiring }
    Panel panel;
    static readonly string[] sections={"Build","Edit","Portals","Wiring"};
    void ShowPanel(Panel next)
    {
        panel=next;
        scroll=Vector2.zero;
        Repaint();
    }

    void OnGUI()
    {
        if(componentRoot) return;
        if(EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorGUILayout.HelpBox("Construction is available in Edit Mode.",MessageType.Info);return; }
        var next=(B)EditorGUILayout.ObjectField("Blueprint",asset,typeof(B),false);
        if(next!=asset && (!hasUnsavedChanges || EditorUtility.DisplayDialog("Change blueprint","Discard draft?","Discard","Cancel")))
        { Load(next); GUIUtility.ExitGUI(); }
        FileActions();
        if(!draft) return;
        if(pickDevice!=null) {DevicePickGUI();return;}
        Shortcut(Event.current);
        EditorGUILayout.BeginHorizontal();
        if(GUILayout.Button("Apply")) Apply();
        if(GUILayout.Button("Revert")) {Load(asset);GUIUtility.ExitGUI();}
        if(GUILayout.Button("Save Blueprint")) SaveChanges();
        EditorGUILayout.EndHorizontal();
        var nextPanel=(Panel)GUILayout.Toolbar((int)panel,sections,GUILayout.Height(25));
        if(nextPanel!=panel)
        {
            if((nextPanel!=Panel.Edit && nextPanel!=Panel.Wiring) || partTool!=null || propTool!=null) Cancel();
            ShowPanel(nextPanel);
        }
        scroll=EditorGUILayout.BeginScrollView(scroll);
        var catalog=(ModelSet)EditorGUILayout.ObjectField("Model Set",draft.models,typeof(ModelSet),false);
        if(catalog!=draft.models)
        {
            if(!Compatible(catalog)) ShowNotification(new GUIContent("Incompatible types or footprints"));
            else { Record();draft.models=catalog;Cancel();ClosePreview();Preview(); }
        }
        if(!draft.models) {EditorGUILayout.EndScrollView();return;}
        if(!frame && GUILayout.Button("Open Scene View preview"))
        {
            if(Compatible(draft.models)) Preview();
            else ShowNotification(new GUIContent("Missing types or changed footprints"));
        }
        EditorGUILayout.BeginHorizontal();
        int index=Mathf.Clamp(EditorGUILayout.IntField("Node (1-based)",active+1)-1,0,draft.Nodes.Count-1);
        if(GUILayout.Button("+",GUILayout.Width(28))) {Record();draft.AddNode();index=draft.Nodes.Count-1;}
        if(draft.Nodes.Count>1 && GUILayout.Button("−",GUILayout.Width(28)) &&
            EditorUtility.DisplayDialog("Remove node","Delete its parts, props and access points?","Remove","Cancel"))
        {Record();foreach(var p in Node.Props) foreach(var device in p.devices) Forget(device.id);draft.RemoveNode(Node);active=-1;index=0;}
        if(active!=index) SelectNode(index);
        EditorGUILayout.EndHorizontal();
        int level=EditorGUILayout.IntField("Floor",floor);
        if(level!=floor) {floor=level;Cancel();if(singleFloor) Refresh();}
        var side=(Side)EditorGUILayout.EnumPopup("View",mode);
        if(side!=mode) {mode=side;target=side==Side.Both?Side.Interior:side;Cancel();Arrange();}
        EditorGUILayout.BeginHorizontal();
        if(GUILayout.Button("Top")) Look(true);
        if(GUILayout.Button("Perspective")) Look(false);
        if(GUILayout.Button("Frame")) FocusNode(SceneView.lastActiveSceneView);
        EditorGUILayout.EndHorizontal();
        settings=EditorGUILayout.Foldout(settings,"Node, grid and placement",true);
        if(settings)
        {
            EditorGUI.BeginChangeCheck();
            var pos=EditorGUILayout.Vector3Field("Node offset",Node.position);
            var angles=EditorGUILayout.Vector3Field("Node rotation",Node.rotation.eulerAngles);
            if(EditorGUI.EndChangeCheck()) {Record();Node.position=pos;Node.rotation=Quaternion.Euler(angles);Refresh();}
            EditorGUI.BeginChangeCheck();
            bool fixedGrid=false;
            for(int n=0;n<draft.Nodes.Count;n++) if(draft.Nodes[n].HasCuts) {fixedGrid=true;break;}
            EditorGUI.BeginDisabledGroup(fixedGrid);
            Vector3 size=EditorGUILayout.Vector3Field(new GUIContent("Cell size (m)","Set before cutting. Existing openings depend on this spacing."),draft.cellSize);
            EditorGUI.EndDisabledGroup();
            if(EditorGUI.EndChangeCheck())
            {
                Record();
                draft.cellSize=Vector3.Max(Vector3.one*.1f,size);
                Refresh();
            }
            center=EditorGUILayout.Toggle("Place at center",center);
            reticle=EditorGUILayout.Toggle("Crosshair",reticle);
            global=EditorGUILayout.Toggle("World handles",global);
            snap=Vector3.Max(Vector3.zero,EditorGUILayout.Vector3Field("Snap • metres / degrees / scale (0 off)",snap));
        }
        if(panel==Panel.Edit) EquipmentSlot("Structure equipment",draft.equipment,null);
        DisplayFilters();
        showPhysics=EditorGUILayout.ToggleLeft("Collider and portal guides",showPhysics);
        if(panel==Panel.Edit) Hierarchy();
        EditorGUILayout.Space(5);
        string state=partTool!=null?"Place part • "+partTool:propTool!=null?"Place prop • "+propTool:"Select / manipulate";
        if(panel==Panel.Build)
        {
            if(partTool!=null || propTool!=null)
            {
                EditorGUILayout.LabelField(state,EditorStyles.boldLabel);
                if(GUILayout.Button("Stop placing • Esc")) Cancel();
            }
            else EditorGUILayout.HelpBox("Choose a type, then click in Scene View. Click an existing piece to edit it.",MessageType.Info);
            Catalog();
        }
        else if(panel==Panel.Portals) Anchors();
        else if(panel==Panel.Wiring) WiringPanel();
        else if(anchor!=null) AnchorInspector();
        else if(Prop!=null || cell.HasValue) SelectionInspector();
        else EditorGUILayout.HelpBox("Select a part or prop in the hierarchy or Scene View. Cyan dots select portals.",MessageType.Info);
        EditorGUILayout.EndScrollView();
    }

    void SelectionInspector()
    {
        if(Prop!=null)
        {
            var p=Prop;
            EditorGUILayout.LabelField("Selected • "+p.type+"  "+Short(p.id),EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Move")) tool=Tool.Move;
            if(GUILayout.Button("Rotate")) tool=Tool.Rotate;
            if(GUILayout.Button("Scale")) tool=Tool.Scale;
            EditorGUILayout.EndHorizontal();
            var root=SelectedRoot();
            bool world=global && root;
            EditorGUI.BeginChangeCheck();
            var point=EditorGUILayout.Vector3Field(world?"Preview position":"Local position",world?root.TransformPoint(p.position):p.position);
            var euler=EditorGUILayout.Vector3Field(world?"Preview rotation":"Local rotation",(world?root.rotation*p.rotation:p.rotation).eulerAngles);
            var scale=EditorGUILayout.Vector3Field("Local scale",p.scale);
            if(EditorGUI.EndChangeCheck()) ChangeProp(world?root.InverseTransformPoint(point):point,
                world?Quaternion.Inverse(root.rotation)*Quaternion.Euler(euler):Quaternion.Euler(euler),scale);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Duplicate")) Duplicate();
            duplicateWires=GUILayout.Toggle(duplicateWires,"With wires");
            if(GUILayout.Button("Delete Prop")) DeleteSelection();
            EditorGUILayout.EndHorizontal();
            if(Prop==p)
            {
                var definition=draft.models.Prop(p.type);
                EquipmentSlot("Prop components",p.model,definition.prefab,definition);
                DeviceInspector(p);
                SavePropType(p,definition);
                MountInspector(p);
            }
        }
        else if(cell.HasValue && Node.GetPart(cell.Value)!=null)
        {
            var a=cell.Value;
            EditorGUILayout.LabelField(Node.GetPart(a).type+" "+a+" • "+Node.GetConnections(draft.models,a));
            var part=Node.GetPart(a);
            var model=draft.models.Part(part.type);
            EquipmentSlot("Interior components",part.inside,model.interiorPrefab);
            EquipmentSlot("Exterior components",part.outside,model.prefab);
            PartActions(Node.GetPart(a));
            foreach(var dir in dirs)
            {
                var b=a+dir;
                if(Node.GetPart(b)==null) continue;
                if(Node.HasConnectionOverride(a,b) && GUILayout.Button("Reset connection to "+b))
                {Record();Node.ResetConnection(a,b);Refresh();}
                bool open=Node.IsOpen(draft.models,a,b);
                if(EditorGUILayout.Toggle("Open to "+b,open)!=open)
                {
                    Record();
                    if(!Node.SetInternalConnection(draft.models,a,b,!open)) ShowNotification(new GUIContent("Incompatible ports"));
                    Refresh();
                }
            }
        }
        if(cell.HasValue)
        {
            PoolEditor();
            if(pendingPool==null) EditFaces();
        }
        if(cell.HasValue && pendingPool==null && GUILayout.Button("Remove part")) DeleteSelection();
    }

    void Catalog()
    {
        filter=EditorGUILayout.TextField("Search",filter);
        EditorGUILayout.LabelField("Parts",EditorStyles.boldLabel);
        turns=EditorGUILayout.IntSlider("Quarter turns",turns,0,3);
        foreach(var p in draft.models.parts)
            if(p.ToString().IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0 && GUILayout.Button((partTool==p.id?"● ":"")+p))
            {bool clear=partTool==p.id;Cancel();if(!clear) partTool=p.id;}
        DeviceCatalog();
        EditorGUILayout.LabelField("Props",EditorStyles.boldLabel);
        using(new EditorGUI.DisabledScope(propTool!=null && propTool.StartsWith("device/",StringComparison.Ordinal)))
            target=(Side)EditorGUILayout.EnumPopup("Place on",target);
        foreach(var p in draft.models.props)
            if(p.ToString().IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0 && GUILayout.Button((propTool==p.id?"● ":"")+p))
            {
                bool clear=propTool==p.id;
                Cancel();
                if(!clear)
                {
                    propTool=p.id;
                    target=PropConfiguration.SideFor(p,target);
                    if(mode!=Side.Both && target!=Side.Both && mode!=target) {mode=target;Arrange();}
                }
            }
    }

    internal void DeleteSelection()
    {
        if(pendingPool!=null) return;
        if(anchor!=null) {DeleteAnchor();return;}
        bool prop=Prop!=null;
        if(!prop && (!cell.HasValue || Node.GetPart(cell.Value)==null)) return;
        if(!prop && Node.pools.Exists(pool=>Node.GetPart(cell.Value).cells.Exists(pool.Contains)) &&
            !EditorUtility.DisplayDialog("Remove part and moonpool?","This tile supports the moonpool. Removing it restores the other floors and removes both portals.","Remove both","Cancel")) return;
        if(!prop && Node.Props.Count>0 && !EditorUtility.DisplayDialog("Remove part","Props remain in place and may lose support.","Remove","Cancel")) return;
        Record(prop);
        if(prop)
        {
            foreach(var s in Prop.devices) Forget(s.id);
            Node.RemoveProp(selected);
            if(frame) {inside.RemoveVisual(selected);outside.RemoveVisual(selected);}
        }
        else {Node.RemovePart(cell.Value);Refresh();}
        Cancel();
    }

    static Vector3 Snap(Vector3 v,float step)=>ConstructionCore.Snap(v,step);

    internal void ChangeProp(Vector3 position,Quaternion rotation,Vector3 scale)
    {
        var p=Prop;
        if(p==null) return;
        // Snapping one operation must not round unrelated channels.
        requested=position;
        position=position==p.position?p.position:p.mount.Resolve(p.position,position,snap.x);
        float angle=p.mount.angleStep>0?p.mount.angleStep:snap.y;
        rotation=rotation==p.rotation?p.rotation:angle>0?Quaternion.Euler(Snap(rotation.eulerAngles,angle)):rotation;
        scale=scale==p.scale?p.scale:Snap(scale,snap.z);
        var m=p.mount;
        if(m.lockToSurface && m.surfaceNormal!=default && frame)
        {
            var view=SelectedRoot()==inside.root?inside:outside;
            var foot=rotation*Vector3.Scale(m.mountingPoint,scale);
            var normal=m.surfaceNormal;
            var contact=Vector3.ProjectOnPlane(position+foot-m.surfacePoint,normal)+m.surfacePoint;
            var ray=new Ray(view.root.TransformPoint(contact+normal*.02f),view.root.TransformDirection(-normal));
            view.root.GetComponentsInChildren(false,colliders);
            bool supported=false;
            foreach(var c in colliders)
                if(!c.isTrigger && (view.OwnerOf(c.transform)??"")== (m.support??"") && c.Raycast(ray,out var hit,.04f) &&
                   Vector3.Dot(hit.normal,-ray.direction)>.99f) {supported=true;break;}
            var projected=contact+normal*m.offset-foot;
            if(!supported || (m.Resolve(p.position,projected,0)-projected).sqrMagnitude>1e-6f)
            {ShowNotification(new GUIContent("Surface missing or constraints conflict"));return;}
            position=projected;
        }
        if(position==p.position && rotation==p.rotation && scale==p.scale) return;
        Undo.RecordObject(draft,PropEdit);
        hasUnsavedChanges=true;
        Node.SetPropTransform(selected,position,rotation,scale);
        if(frame) foreach(var part in Node.Props)
            if(part==p || !string.IsNullOrEmpty(part.mount.parent))
            {inside.UpdateTransform(part);outside.UpdateTransform(part);}
        SceneView.RepaintAll();
        Repaint();
    }

    void Look(bool top)
    {
        var v=SceneView.lastActiveSceneView;
        if(v) v.LookAt(v.pivot,Quaternion.Euler(top?90:30,top?0:35,0),v.size,top);
    }

    Transform SelectedRoot()
    {
        if(!frame) return null;
        return mode==Side.Exterior || (mode==Side.Both && exteriorSelection)
            ? outside.root : inside.root;
    }

    void FocusNode(SceneView v)
    {
        if(!frame || !v) return;
        if(anchor!=null)
        {
            var root=anchor.side==Side.Exterior?outside.root:inside.root;
            v.Frame(new Bounds(root.TransformPoint(anchor.position),Vector3.one*Mathf.Max(anchor.dimensions.x,anchor.dimensions.y)),true);
            return;
        }
        if(Prop!=null)
        {
            var t=SelectedRoot()==inside.root?inside.Prop(selected):outside.Prop(selected);
            if(t) v.Frame(SelectionBounds(t),true);
            return;
        }
        if(cell.HasValue)
        {
            Vector3 pos=Vector3.Scale(cell.Value,draft.cellSize);
            v.Frame(new Bounds(SelectedRoot().TransformPoint(pos),draft.cellSize*1.5f),true);
            return;
        }
        var b=SelectedRoot().GetComponent<Renderer>().bounds;
        if(mode==Side.Both) b.Encapsulate(outside.root.GetComponent<Renderer>().bounds);
        b.Encapsulate(new Bounds(Vector3.zero,draft.cellSize*2));
        v.Frame(b,true);
    }

    bool pickingSurface,showPhysics;
    Vector3 requested;
    void DrawPhysics(View view)
    {
        view.root.GetComponentsInChildren(false,colliders);
        foreach(var c in colliders)
        {
            if(c is not BoxCollider box) continue;
            var color=c.isTrigger?Color.green:view.OwnerOf(c.transform)!=null?Color.yellow:Color.cyan;
            using var scope=new Handles.DrawingScope(color,c.transform.localToWorldMatrix);
            Handles.DrawWireCube(box.center,box.size);
        }
    }
    void MountInspector(B.Placement p)
    {
        int index=0;
        while(Node.Props[index]!=p) index++;
        using var so=new SerializedObject(draft);
        var rules=so.FindProperty($"nodes.Array.data[{active}].props.Array.data[{index}].mount");
        EditorGUILayout.PropertyField(rules,true);
        if(so.hasModifiedProperties){Record(true);so.ApplyModifiedPropertiesWithoutUndo();}
        if(!rules.isExpanded) return;
        if(!string.IsNullOrEmpty(p.mount.parent))
            EditorGUILayout.HelpBox("Attached to "+Short(p.mount.parent)+". Moving the support carries this prop.",MessageType.Info);
        EditorGUILayout.LabelField($"Requested {requested:F2} → {p.position:F2}");
        if(p.mount.surfaceNormal!=default)
            EditorGUILayout.LabelField($"Normal {p.mount.surfaceNormal:F2} • offset {p.mount.offset:F3} m");
        if(p.mount.lockToSurface && p.mount.surfaceNormal==default)
            EditorGUILayout.HelpBox("Pick a support first",MessageType.Warning);
        if(GUILayout.Button(pickingSurface?"Cancel surface pick":"Pick surface in scene")) pickingSurface=!pickingSurface;
        if(GUILayout.Button("Clear constraints")) {Record(true);p.mount=new();pickingSurface=false;}
        foreach(var other in Node.Props)
            if(!draft.models.Prop(other.type).physical && Node.CanMount(p,other) && GUILayout.Button((p.mount.parent==other.id?"Detach ":"Mount on ")+other.type+" "+Short(other.id)))
            {Record(true);p.mount.parent=p.mount.parent==other.id?null:other.id;}
    }

    void HandleProp(B.Placement p)
    {
        var evt=Event.current;
        if(pickingSurface && evt.type==EventType.MouseDown && evt.button==0 && !evt.alt)
        {
            var view=SelectedRoot()==inside.root?inside:outside;
            var ray=HandleUtility.GUIPointToWorldRay(evt.mousePosition);
            float nearest=float.PositiveInfinity;
            RaycastHit best=default;
            foreach(var panel in view.root.GetComponentsInChildren<Collider>())
                if(!panel.isTrigger && view.OwnerOf(panel.transform)!=p.id && panel.Raycast(ray,out var hit,nearest) && p.mount.Accept(view.root.InverseTransformDirection(hit.normal)))
                {nearest=hit.distance;best=hit;}
            if(best.collider)
            {
                var normal=view.root.InverseTransformDirection(best.normal);
                Record(true);
                p.mount.surfacePoint=view.root.InverseTransformPoint(best.point);
                p.mount.surfaceNormal=normal;
                p.mount.support=view.OwnerOf(best.collider.transform);
                var r=p.mount.alignToSurface?Quaternion.FromToRotation(p.rotation*Vector3.up,normal)*p.rotation:p.rotation;
                ChangeProp(view.root.InverseTransformPoint(best.point)+normal*p.mount.offset-r*Vector3.Scale(p.mount.mountingPoint,p.scale),r,p.scale);
                pickingSurface=false;
            }
            evt.Use();return;
        }
        Transform root=SelectedRoot();
        var pos=root.TransformPoint(p.position);
        var rot=root.rotation*p.rotation;
        var scale=p.scale;
        var axes=global?Quaternion.identity:rot;
        EditorGUI.BeginChangeCheck();
        if(tool==Tool.Move) pos=Handles.PositionHandle(pos,axes);
        if(tool==Tool.Rotate)
        {
            var result=Handles.RotationHandle(axes,pos);
            rot=result*Quaternion.Inverse(axes)*rot;
        }
        if(tool==Tool.Scale) scale=Handles.ScaleHandle(scale,pos,rot,HandleUtility.GetHandleSize(pos));
        if(EditorGUI.EndChangeCheck()) ChangeProp(root.InverseTransformPoint(pos),Quaternion.Inverse(root.rotation)*rot,scale);
    }

    const string PropEdit="Construction • Props";
    readonly System.Collections.Generic.HashSet<string> expanded=new();
    readonly System.Collections.Generic.List<Collider> colliders=new();
    readonly System.Collections.Generic.List<Renderer> renderers=new();
    bool exteriorSelection,tree=true;
    Vector2 treeScroll;
    static string Short(string id)=>id.Length>8?id.Substring(0,8):id;

    void SelectNode(int index)
    {
        Cancel();
        if(index==active) return;
        active=index;
        Refresh();
    }

    internal void SelectProp(B.Placement p,bool exterior=false)
    {
        Cancel();
        ShowPanel(Panel.Edit);
        selected=p.id;
        exteriorSelection=p.side==Side.Exterior || (p.side==Side.Both && exterior);
        if(mode!=Side.Both && p.side!=Side.Both && mode!=p.side)
        {
            mode=p.side;
            Arrange();
        }
        expanded.Add(Node.id);
        expanded.Add(Node.id+"/props");
    }

    bool Group(string key,string label)
    {
        bool open=EditorGUILayout.Foldout(expanded.Contains(key),label,true);
        if(open) expanded.Add(key); else expanded.Remove(key);
        return open;
    }

    void Hierarchy()
    {
        tree=EditorGUILayout.Foldout(tree,"Hierarchy",true,EditorStyles.foldoutHeader);
        if(!tree) return;
        treeScroll=EditorGUILayout.BeginScrollView(treeScroll,GUILayout.Height(155));
        for(int i=0;i<draft.Nodes.Count;i++)
        {
            var n=draft.Nodes[i];
            EditorGUILayout.BeginHorizontal();
            bool show=Group(n.id,"Node "+(i+1)+" • "+Short(n.id));
            if(GUILayout.Button(i==active?"Active":"Select",EditorStyles.miniButton,GUILayout.Width(55)))
                SelectNode(i);
            EditorGUILayout.EndHorizontal();
            if(!show) continue;
            EditorGUI.indentLevel++;
            foreach(var well in n.pools)
                if(GUILayout.Button(well.label+" • "+well.cell))
                { SelectNode(i); SelectAnchor(n.access.Find(a=>a.id==well.innerId)); }
            if(Group(n.id+"/parts","Parts ("+n.Parts.Count+")"))
                foreach(var part in n.Parts)
                {
                    bool on=i==active && cell.HasValue && n.GetPart(cell.Value)==part;
                    if(GUILayout.Button((on?"● ":"")+draft.models.Part(part.type)+"  "+part.anchor,EditorStyles.miniButton))
                    {
                        SelectNode(i);
                        cell=part.anchor;
                        faceSide=mode==Side.Exterior?Side.Exterior:Side.Interior;
                        if(singleFloor && floor!=part.anchor.y) {floor=part.anchor.y;Refresh();}
                        floor=part.anchor.y;
                    }
                }
            if(Group(n.id+"/props","Props ("+n.Props.Count+")"))
                foreach(var p in n.Props)
                {
                    string title=p.devices.Count>0?p.devices[0].label:draft.models.Prop(p.type).ToString();
                    string text=(i==active && selected==p.id?"● ":"")+title+" • "+Short(p.id)+"  "+p.side;
                    if(GUILayout.Button(new GUIContent(text,p.id),EditorStyles.miniButton))
                    {
                        SelectNode(i);
                        SelectProp(p);
                    }
                    var e=Event.current;
                    if(e.type==EventType.ContextClick && GUILayoutUtility.GetLastRect().Contains(e.mousePosition))
                    {
                        SelectNode(i);
                        SelectProp(p);
                        var menu=new GenericMenu();
                        menu.AddItem(new GUIContent("Duplicate"),false,Duplicate);
                        menu.AddItem(new GUIContent("Delete Prop"),false,DeleteSelection);
                        menu.ShowAsContext();
                        e.Use();
                    }
                }
            if(n.access.Count>0 && Group(n.id+"/portals","Portals ("+n.access.Count+")"))
                foreach(var a in n.access)
                    if(GUILayout.Button(AnchorLabel(n,a),EditorStyles.miniButton))
                    {SelectNode(i);SelectAnchor(a);}
            EditorGUI.indentLevel--;
        }
        EditorGUILayout.EndScrollView();
    }

    void Place(B.Placement p,bool exterior)
    {
        if(frame)
        {
            inside.SyncProp(draft,p);
            outside.SyncProp(draft,p);
        }
        SelectProp(p,exterior);
    }

    void Duplicate()
    {
        var p=Prop;
        if(p==null) return;
        Record(true);
        var copy=ConstructionCore.Duplicate(draft,Node,p,duplicateWires);
        Place(copy,exteriorSelection);
        tool=Tool.Move;
    }

    internal bool Shortcut(Event e)
    {
        if(EditorGUIUtility.editingTextField || GUIUtility.hotControl!=0) return false;
        if(e.type==EventType.ValidateCommand || e.type==EventType.ExecuteCommand)
        {
            if(e.commandName=="Duplicate" ? Prop==null :
                (Prop==null && anchor==null) || (e.commandName!="Delete" && e.commandName!="SoftDelete")) return false;
            if(e.type==EventType.ExecuteCommand)
            {
                if(e.commandName=="Duplicate") Duplicate(); else DeleteSelection();
            }
            e.Use();
            return true;
        }
        if(e.type!=EventType.KeyDown) return false;
        if(e.keyCode==KeyCode.Escape) Cancel();
        else if(e.keyCode==KeyCode.Delete || e.keyCode==KeyCode.Backspace)
        {
            if(selected==null && !cell.HasValue && anchor==null) return false;
            DeleteSelection();
        }
        else if(e.keyCode==KeyCode.D && (e.control || e.command) && Prop!=null) Duplicate();
        else return false;
        e.Use();
        return true;
    }

    // The native picker resolves visible triangles. Only fall back to physical shapes on a miss.
    internal bool PickProp(GameObject picked,Ray ray)
    {
        if(picked)
        {
            var owner=inside.OwnerOf(picked.transform);
            bool exterior=owner==null;
            if(exterior) owner=outside.OwnerOf(picked.transform);
            if(owner!=null)
            {
                if(pickDevice!=null) PickPlacement(Node.GetProp(owner));
                else SelectProp(Node.GetProp(owner),exterior);
                return true;
            }
        }
        float nearest=float.MaxValue;
        B.Placement hit=null;
        bool external=false;
        foreach(var p in Node.Props)
        {
            Check(inside,p);
            Check(outside,p);
        }
        if(hit==null) return false;
        if(pickDevice!=null) PickPlacement(hit);
        else SelectProp(hit,external);
        return true;

        void Check(View view,B.Placement p)
        {
            var t=view.Prop(p.id);
            if(!t || !t.gameObject.activeInHierarchy) return;
            t.GetComponentsInChildren(false,colliders);
            foreach(var c in colliders)
                if(c.enabled && !c.isTrigger && c.Raycast(ray,out var contact,nearest))
                { nearest=contact.distance; hit=p; external=view==outside; }
        }
    }

    Bounds SelectionBounds(Transform t)
    {
        t.GetComponentsInChildren(false,renderers);
        t.GetComponentsInChildren(false,colliders);
        Bounds b=new(t.position,Vector3.one*.15f);
        bool any=false;
        foreach(var r in renderers)
            if(r.enabled) { if(any) b.Encapsulate(r.bounds);else b=r.bounds; any=true; }
        if(!any)
            foreach(var c in colliders) if(c.enabled) b.Encapsulate(c.bounds);
        return b;
    }

    void Highlight(View view)
    {
        var t=view.Prop(selected);
        if(!t || !t.gameObject.activeInHierarchy) return;
        var b=SelectionBounds(t);
        using(new Handles.DrawingScope(Color.yellow))
            Handles.DrawWireCube(b.center,b.size*1.02f);
    }

    void Viewport(SceneView view)
    {
        if(componentRoot) return;
        if(!frame && context && draft && draft.models && cut.HasValue && Event.current.type==EventType.Repaint && !Application.isPlaying)
        {
            var f=cut.Value;
            var sceneOrigin=f.side==Side.Interior?context.interiorOrigin:context.exteriorOrigin;
            if(!sceneOrigin) sceneOrigin=context.transform;
            using(new Handles.DrawingScope(sceneOrigin.localToWorldMatrix*Matrix4x4.TRS(Node.position,Node.rotation,Vector3.one)))
            {
                DrawPanels(f,cutIssue==null);
            }
        }
        if(!frame || !draft || !draft.models || StageUtility.GetCurrentStage()!=stage) return;
        var e=Event.current;
        if(e.alt || pickDevice==null && Shortcut(e)) return;
        int id=GUIUtility.GetControlID(FocusType.Passive);
        if(e.type==EventType.Layout) HandleUtility.AddDefaultControl(id);
        if(e.type==EventType.MouseDown && e.button==2 && GUIUtility.hotControl==0)
        { GUIUtility.hotControl=id; e.Use(); }
        if(GUIUtility.hotControl==id)
        {
            if(e.type==EventType.MouseDrag)
            {
                if(e.shift)
                {
                    view.orthographic=false;
                    view.rotation=Quaternion.AngleAxis(e.delta.x*.4f,Vector3.up)*view.rotation*Quaternion.Euler(-e.delta.y*.4f,0,0);
                }
                else view.pivot+=view.rotation*new Vector3(-e.delta.x,e.delta.y,0)*(2*view.size/view.camera.pixelHeight);
                view.Repaint(); e.Use();
            }
            if(e.type==EventType.MouseUp) {GUIUtility.hotControl=0;e.Use();}
            return;
        }
        if(pickDevice!=null) {PickScene(e,id);return;}
        if(e.type==EventType.MouseDown && e.button==1 && GUIUtility.hotControl==0) {Cancel();e.Use();return;}
        if(e.type==EventType.KeyDown && !EditorGUIUtility.editingTextField && GUIUtility.hotControl==0)
        {
            switch(e.keyCode)
            {
                case KeyCode.W: tool=Tool.Move;break;
                case KeyCode.E: tool=Tool.Rotate;break;
                case KeyCode.R: tool=Tool.Scale;break;
                case KeyCode.F: FocusNode(view);break;
                default:return;
            }
            e.Use(); view.Repaint();return;
        }
        DrawEditing();
        if(showPhysics && e.type==EventType.Repaint)
        {
            if(mode!=Side.Exterior) DrawPhysics(inside);
            if(mode!=Side.Interior) DrawPhysics(outside);
        }
        if(panel==Panel.Wiring && e.type==EventType.Repaint) DrawWires();
        if(cut.HasValue) return;
        if(Prop!=null)
        {
            if(e.type==EventType.Repaint) {Highlight(inside);Highlight(outside);DrawDevice(Prop);}
            HandleProp(Prop);
        }
        Vector2 middle=view.camera.pixelRect.size*(.5f/EditorGUIUtility.pixelsPerPoint);
        if(reticle && e.type==EventType.Repaint)
        {
            Handles.BeginGUI();
            GUI.Label(new Rect(middle.x-5,middle.y-10,20,20),"+");
            Handles.EndGUI();
        }
        bool placing=partTool!=null || propTool!=null;
        if(e.type==EventType.MouseMove && placing) view.Repaint();
        bool click=e.type==EventType.MouseDown && e.button==0 && HandleUtility.nearestControl==id;
        if(!click && e.type!=EventType.Repaint) return;
        var size=draft.cellSize;
        var ray=HandleUtility.GUIPointToWorldRay(center && placing?middle:e.mousePosition);
        if(click)
        {
            if(pendingPool!=null && cell.HasValue)
            {
                e.Use();
                var tile=cell.Value;
                var root=SelectedRoot();
                var plane=new Plane(Vector3.up,root.TransformPoint(Vector3.Scale(tile,size)-Vector3.up*size.y*.5f));
                if(plane.Raycast(ray,out float hit))
                {
                    var localPoint=root.InverseTransformPoint(ray.GetPoint(hit));
                    int x=Mathf.RoundToInt(localPoint.x/size.x), z=Mathf.RoundToInt(localPoint.z/size.z);
                    pendingPool.cell=new Vector3Int(Mathf.Min(tile.x,x),tile.y,Mathf.Min(tile.z,z));
                    pendingPool.Resize(new Vector2Int(Mathf.Abs(tile.x-x)+1,Mathf.Abs(tile.z-z)+1),size);
                    Repaint();view.Repaint();
                }
                return;
            }
            var picked=placing?null:HandleUtility.PickGameObject(e.mousePosition,false);
            e.Use();
            if(!placing) {Cancel();if(PickProp(picked,ray)) return;}
        }
        if(cell.HasValue)
        {
            using(new Handles.DrawingScope(Color.yellow))
                Handles.DrawWireCube(SelectedRoot().TransformPoint(Vector3.Scale(cell.Value,size)),size);
        }
        float y=(floor-(propTool!=null?.5f:0))*size.y;
        if(!new Plane(Vector3.up,new Vector3(0,y,0)).Raycast(ray,out float distance)) return;
        var point=ray.GetPoint(distance);
        bool external=mode==Side.Exterior || (mode==Side.Both && (propTool!=null
            ?target==Side.Exterior:point.x>inside.root.GetComponent<Renderer>().bounds.max.x+size.x*.5f));
        var origin=external?outside.root:inside.root;
        var local=origin.InverseTransformPoint(point);
        var grid=ConstructionCore.Cell(local,size,floor);
        if(partTool!=null && e.type==EventType.Repaint)
        {
            using(new Handles.DrawingScope(new Color(.4f,.8f,1,.35f)))
            {
                var at=origin.TransformPoint(Vector3.Scale(grid,size));
                for(int i=-5;i<=5;i++)
                {
                    var x=at+Vector3.right*((i+.5f)*size.x);
                    var z=at+Vector3.forward*((i+.5f)*size.z);
                    Handles.DrawLine(x-Vector3.forward*(4.5f*size.z),x+Vector3.forward*(5.5f*size.z));
                    Handles.DrawLine(z-Vector3.right*(4.5f*size.x),z+Vector3.right*(5.5f*size.x));
                }
            }
        }
        if(propTool!=null)
        {
            var type=draft.models.Prop(propTool);
            var extent=type.size;
            if(!type.prefab && (type.primitive==PrimitiveType.Cylinder || type.primitive==PrimitiveType.Capsule))
                extent.y*=2;
            var pos=Snap(local+Vector3.up*(extent.y*.5f),snap.x);
            var orientation=Quaternion.identity;
            if(surfaceMount && propTool.StartsWith("device/",StringComparison.Ordinal))
            {
                float nearest=float.PositiveInfinity;
                foreach(var panel in origin.GetComponentsInChildren<BoxCollider>())
                {
                    if((external?outside:inside).OwnerOf(panel.transform)!=null ||
                       !panel.Raycast(ray,out var hit,nearest)) continue;
                    nearest=hit.distance;
                    float depth=Vector3.Dot(extent,new Vector3(Mathf.Abs(hit.normal.x),Mathf.Abs(hit.normal.y),Mathf.Abs(hit.normal.z)))*.5f;
                    if(propTool is "device/Button" or "device/AnalogLever" or "device/BinaryLever" or "device/Indicator")
                    {
                        // These panel faces point down local -Z.
                        var normal=origin.InverseTransformDirection(hit.normal);
                        orientation=Quaternion.LookRotation(-normal,Mathf.Abs(normal.y)>.99f?Vector3.forward:Vector3.up);
                        depth=extent.z*.5f;
                    }
                    pos=origin.InverseTransformPoint(hit.point+hit.normal*depth);
                }
            }
            using(new Handles.DrawingScope(Matrix4x4.TRS(origin.TransformPoint(pos),origin.rotation*orientation,Vector3.one)))
                Handles.DrawWireCube(default,extent);
            if(click)
            {
                Record(true);
                var p=Node.AddProp(draft.models,propTool,target,pos);
                p.rotation=orientation;
                Place(p,external);
            }
        }
        else if(partTool!=null)
        {
            var def=draft.models.Part(partTool);
            bool valid=Node.PlanPart(draft.models,partTool,grid,turns,null,plannedCells)==null;
            foreach(var offset in def.footprint)
            {
                var c=grid+Vector3Int.RoundToInt(Quaternion.Euler(0,90*turns,0)*(Vector3)offset);
                bool free=Node.GetPart(c)==null;
                valid&=free;
                using(new Handles.DrawingScope(valid && free?Color.green:Color.red))
                    Handles.DrawWireCube(origin.TransformPoint(Vector3.Scale(c,size)),size);
            }
            if(click && valid) { Record();Node.AddPart(draft.models,partTool,grid,turns);Refresh(); }
        }
        else if(click && Node.GetPart(grid)!=null) {ShowPanel(Panel.Edit);cell=grid;faceSide=external?Side.Exterior:Side.Interior;exteriorSelection=external;expanded.Add(Node.id);expanded.Add(Node.id+"/parts");Repaint();view.Repaint();}
    }
}
