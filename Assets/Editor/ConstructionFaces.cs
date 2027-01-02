using UnityEditor;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

public sealed partial class ConstructionWindow
{
    static readonly string[] faceNames={"Forward","Right","Backward","Left","Up","Down"};
    static readonly string[] faceSides={"Interior","Exterior"};
    bool singleFloor,hideRoof,hideWalls;
    int faceIndex;
    string filter="";
    Side faceSide;
    FaceOpening? previewCut;
    string cutIssue;
    // Only validate when the draft rectangle changes, never per Scene View repaint.
    internal FaceOpening? cut
    {
        get=>previewCut;
        set
        {
            previewCut=value;
            cutIssue=null;
            if(!value.HasValue) return;
            var f=value.Value;
            cutIssue=Node.OpeningProblem(draft,ref f);
            previewCut=f;
            if(cutIssue!=null || !Node.Attached(f.id)) return;
            f.side=f.side==Side.Interior?Side.Exterior:Side.Interior;
            cutIssue=Node.OpeningProblem(draft,ref f);
        }
    }
    B.Access anchor;
    FaceOpening SelectedFace=>Node.Face(cell.Value,dirs[faceIndex],faceSide);

    void DisplayFilters()
    {
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        singleFloor=GUILayout.Toggle(singleFloor,"Floor only",EditorStyles.toolbarButton);
        hideRoof=GUILayout.Toggle(hideRoof,"Hide roof",EditorStyles.toolbarButton);
        hideWalls=GUILayout.Toggle(hideWalls,"Hide walls",EditorStyles.toolbarButton);
        EditorGUILayout.EndHorizontal();
        if(EditorGUI.EndChangeCheck()) Refresh();
    }

    void EditFaces()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Faces & openings",EditorStyles.boldLabel);
        var side=(Side)GUILayout.Toolbar((int)faceSide,faceSides);
        int index=GUILayout.SelectionGrid(faceIndex,faceNames,3);
        if(index!=faceIndex || side!=faceSide) ChooseFace(index,side);
        var selectedFace=SelectedFace;
        bool shared=Node.GetPart(selectedFace.cell+selectedFace.normal)!=null;
        var type=draft.models.Part(Node.GetPart(cell.Value).type);
        if(faceSide==Side.Interior?type.interiorPrefab:type.prefab)
        {EditorGUILayout.HelpBox("Custom prefab • use a matching variant.",MessageType.Info);return;}
        if(Node.AtPool(selectedFace.cell)?.Owns(selectedFace.cell,selectedFace.normal)==true)
        {EditorGUILayout.HelpBox("Use Edit moonpool to resize this floor.",MessageType.Info);return;}
        if(!cut.HasValue)
        {
            EditorGUILayout.BeginHorizontal();
            var state=(FaceState)EditorGUILayout.EnumPopup(selectedFace.state);
            GUILayout.Label(selectedFace.partial?"Cut":Node.OpenFace(draft.models,selectedFace)?"Open":"Solid",GUILayout.Width(52));
            EditorGUILayout.EndHorizontal();
            if(state!=selectedFace.state)
            {
                selectedFace.state=state;selectedFace.partial=false;CommitFace(selectedFace);
            }
        }
        if(!cut.HasValue && GUILayout.Button("Reset all faces on cell")) {ResetFaces();return;}
        var face=SelectedFace;
        if(shared) EditorGUILayout.HelpBox("Shared wall • edits also affect the neighbor.",MessageType.Info);
        if(!cut.HasValue && GUILayout.Button(face.partial?"Edit cut":"Add cut • rectangular opening"))
        {
            if(!face.partial) {face.size=face.Span(draft.cellSize)*.6f;face.offset=default;face.margin=.05f;}
            face.state=FaceState.Open;face.partial=true;cut=face;
        }
        if(cut.HasValue)
        {
            var f=cut.Value;
            f.offset=EditorGUILayout.Vector2Field("Offset (m)",f.offset);
            f.size=EditorGUILayout.Vector2Field("Width / height (m)",f.size);
            f.margin=EditorGUILayout.FloatField("Minimum rim",f.margin);
            if(GUILayout.Button("Rotate rectangle 90°")) f.size=new(f.size.y,f.size.x);
            cutSnap=(CutSnap)EditorGUILayout.EnumPopup("Handle snap",cutSnap);
            if(cutSnap==CutSnap.Distance) snap.x=Mathf.Max(.001f,EditorGUILayout.FloatField("Step (m)",snap.x));
            if(cutSnap==CutSnap.Tile) f.margin=0;
            if(!cut.Value.Equals(f)) {cut=f; SceneView.RepaintAll();}
            f=cut.Value;
            bool valid=cutIssue==null;
            EditorGUILayout.HelpBox("Drag the center to move or a square to resize. Green panels remain solid.",MessageType.Info);
            if(frame)
            {
                if(GUILayout.Button("Inspect in main scene")) ClosePreview();
            }
            else context=(StructureComponent)EditorGUILayout.ObjectField("Scene context",context,typeof(StructureComponent),true);
            if(!valid) EditorGUILayout.HelpBox(cutIssue,MessageType.Warning);
            using(new EditorGUI.DisabledScope(!valid))
            {
                if(GUILayout.Button("Confirm opening")) CommitFace(f);
                if(!shared && !Node.Attached(face.id) && GUILayout.Button("Cut both sides + create portal pair")) CreatePair(f);
            }
            if(GUILayout.Button("Cancel preview")) {cut=null;SceneView.RepaintAll();}
        }
        else
        {
            if(face.partial && GUILayout.Button("Remove opening")) {face.partial=false;face.state=FaceState.Closed;CommitFace(face);}
            if(!shared && !Node.Attached(face.id) && GUILayout.Button(face.partial?"Create portal pair from cut":"Open full face + create portal pair"))
                CreatePair(face);
            using(new EditorGUI.DisabledScope(!Node.OpenFace(draft.models,face)))
                if(GUILayout.Button("Place portal anchor on face"))
                {
                    RecordAnchor();
                    Vector3 normal=(Vector3)face.normal*(face.side==Side.Interior?-1:1);
                    anchor=new B.Access{portal=true,position=face.Point(draft.cellSize),side=face.side,
                        rotation=Quaternion.LookRotation(normal,face.Axis==1?Vector3.forward:Vector3.up),
                        dimensions=face.partial?face.size:face.Span(draft.cellSize)};
                    Node.access.Add(anchor);
                    SelectAnchor(anchor);
                    SceneView.RepaintAll();
                }
        }
    }

    void ResetFaces()
    {
        Record();
        foreach(var d in dirs)
            if(Node.AtPool(cell.Value)?.Owns(cell.Value,d)!=true)
                for(int i=0;i<2;i++)
                    Node.SetFace(draft,new FaceOpening{cell=cell.Value,normal=d,side=(Side)i});
        cut=null;Refresh();
    }

    void CreatePair(FaceOpening face)
    {
        var opposite=Node.Face(face.cell,face.normal,face.side==Side.Interior?Side.Exterior:Side.Interior);
        if(opposite.state!=FaceState.Automatic &&
           (opposite.state==FaceState.Closed || opposite.partial!=face.partial ||
            opposite.size!=face.size || opposite.offset!=face.offset) &&
           !EditorUtility.DisplayDialog("Replace opposite face?","Match the existing opposite face to this opening?","Match","Cancel")) return;
        Record();
        var created=Node.CreatePassage(draft,face);
        if(created==null)
        {
            ShowNotification(new GUIContent("Check existing anchors and custom prefabs"));
            return;
        }
        Refresh();
        SelectAnchor(created);
        ShowNotification(new GUIContent("Interior and exterior connected"));
    }

    void ChooseFace(int index,Side side)
    {
        faceIndex=index;faceSide=side;cut=null;
        if(mode!=Side.Both && mode!=side) {mode=side;Arrange();}
        exteriorSelection=side==Side.Exterior;
        Repaint();SceneView.RepaintAll();
    }

    internal void CommitFace(FaceOpening f)
    {
        Record();
        if(!Node.SetFace(draft,f)) {ShowNotification(new GUIContent("Check both sides of the opening"));return;}
        else if(frame)
        {
            if(Node.Attached(f.id) || !f.partial) Refresh();
            else {(f.side==Side.Interior?inside:outside).Build(draft,Node);Arrange();}
        }
        if(f.partial && f.Measure(draft.cellSize)) cell=f.Tile(f.first.x,f.first.y);
        cut=null;
        SceneView.RepaintAll();
    }

    void RecordAnchor()
    {
        Undo.RegisterCompleteObjectUndo(draft,"Construction • Anchors");
        hasUnsavedChanges=true;
    }

    internal void SelectAnchor(B.Access a)
    {
        Cancel();
        anchor=a;
        ShowPanel(Panel.Portals);
        exteriorSelection=a.side==Side.Exterior;
        if(mode!=Side.Both && mode!=a.side) {mode=a.side;Arrange();}
        if(Event.current!=null) GUI.FocusControl(null);
    }

    void DeleteAnchor()
    {
        if(anchor==null || !Node.access.Contains(anchor)) return;
        if(Node.IsPoolAnchor(anchor))
        {
            if(!EditorUtility.DisplayDialog("Remove moonpool?",
                "Remove both portals, local water and platform and reset the floor?", "Remove moonpool","Cancel")) return;
            Record();
            Node.PoolFor(anchor).Remove(Node);
            Cancel();
            Refresh();
            return;
        }
        RecordAnchor();
        Node.RemoveAnchor(anchor);
        Cancel();
        if(hasFocus) ShowNotification(new GUIContent("Anchor removed • cut preserved"));
    }

    static string AnchorLabel(B.Node node,B.Access a) =>
        (node.IsPoolAnchor(a)?"Moonpool • ":"")+a.side+" "+a.position.ToString("0.##")+" • "+Short(a.id);

    void Anchors()
    {
        if(anchor!=null)
        {
            if(GUILayout.Button("‹ All portals")) {Cancel();return;}
            AnchorInspector();
            return;
        }
        EditorGUILayout.HelpBox("For a matched pair, select a part in Edit and choose a face or cut. Free anchors do not cut walls.",MessageType.Info);
        EditorGUILayout.LabelField("Portal anchors",EditorStyles.boldLabel);
        foreach(var a in Node.access)
            if(GUILayout.Button(AnchorLabel(Node,a),EditorStyles.miniButton))
            {if(a==anchor) Cancel();else SelectAnchor(a);}
        if(GUILayout.Button("+ Free anchor"))
        {
            Cancel(); RecordAnchor();
            anchor=new B.Access{portal=true,side=mode==Side.Exterior?Side.Exterior:Side.Interior,position=Vector3.up*floor*draft.cellSize.y};
            Node.access.Add(anchor);
            SelectAnchor(anchor);
        }
    }

    void AnchorInspector()
    {
        EditorGUILayout.LabelField(AnchorLabel(Node,anchor),EditorStyles.boldLabel);
        var other=Node.Peer(anchor);
        if(other!=null && GUILayout.Button("Go to "+AnchorLabel(Node,other))) {SelectAnchor(other);return;}
        bool well=Node.IsPoolAnchor(anchor);
        if(GUILayout.Button(well?"Delete moonpool…":"Delete anchor")) {DeleteAnchor();return;}
        if(well && GUILayout.Button("Edit moonpool"))
        {
            var wellPool=Node.PoolFor(anchor);
            Cancel();
            ShowPanel(Panel.Edit);
            cell=wellPool.cell;
            pendingPool=JsonUtility.FromJson<Moonpool>(JsonUtility.ToJson(wellPool));
            return;
        }
        bool attached=Node.GetOpening(anchor,out var opening);
        if(attached && !well && GUILayout.Button("Edit linked opening"))
        {
            Cancel();ShowPanel(Panel.Edit);cell=opening.Tile(opening.first.x,opening.first.y);
            ChooseFace(System.Array.IndexOf(dirs,opening.normal),opening.side);
            if(opening.partial) cut=opening;
            return;
        }
        if(!well && !attached && other!=null && other.side!=anchor.side)
        {
            bool linked=Node.PositionsLinked(anchor);
            if(EditorGUILayout.ToggleLeft("Match local position",linked)!=linked)
            {
                RecordAnchor();
                anchor.matchPosition=other.matchPosition=!linked;
                if(!linked) other.position=anchor.position;
                SceneView.RepaintAll();
            }
            EditorGUILayout.HelpBox("Position is relative to each node. Moving anchors does not move wall cuts.",MessageType.Info);
        }
        EditorGUI.BeginChangeCheck();
        bool enabledPortal=EditorGUILayout.Toggle("Generate portal",anchor.portal);
        bool open=EditorGUILayout.Toggle("Open",anchor.open);
        bool both=EditorGUILayout.Toggle("Allow return",anchor.bidirectional);
        var traversal=(TraversalMode)EditorGUILayout.EnumPopup("Traversal",anchor.traversal);
        var depth=EditorGUILayout.Slider("Visual transition (m)",anchor.transitionDepth,0,.1f);
        var rendering=(PortalViewMode)EditorGUILayout.EnumPopup("View through",anchor.view);
        EditorGUI.BeginDisabledGroup(well || attached);
        var pos=EditorGUILayout.Vector3Field("Anchor position",anchor.position);
        var rot=EditorGUILayout.Vector3Field("Orientation",anchor.rotation.eulerAngles);
        var size=EditorGUILayout.Vector2Field("Width / height",anchor.dimensions);
        EditorGUI.EndDisabledGroup();
        if(EditorGUI.EndChangeCheck())
        {
            RecordAnchor();
            anchor.portal=enabledPortal;anchor.open=open;anchor.bidirectional=both;
            anchor.transitionDepth=depth;anchor.traversal=traversal;anchor.view=rendering;
            Node.MoveAnchor(anchor,pos);
            if(rot!=anchor.rotation.eulerAngles) anchor.rotation=Quaternion.Euler(rot);
            if(size!=anchor.dimensions)
            {
                anchor.dimensions=Vector2.Max(size,Vector2.one*.1f);
                if(other!=null) other.dimensions=anchor.dimensions;
            }
            SceneView.RepaintAll();
        }
        if(other!=null && !anchor.bidirectional && !other.bidirectional &&
            (anchor.traversal!=TraversalMode.Disabled || other.traversal!=TraversalMode.Disabled))
        {
            EditorGUILayout.HelpBox("Both directions are blocked. Enable Allow return on the destination to enter from this side.",MessageType.Warning);
            if(GUILayout.Button("Allow travel both ways"))
            {
                RecordAnchor();
                anchor.bidirectional=other.bidirectional=true;
                SceneView.RepaintAll();
            }
        }
        if(well) return;

        if(other==null)
        {
            EditorGUILayout.HelpBox("No destination. Choose a free anchor.",MessageType.Warning);
            foreach(var a in Node.access)
                if(a!=anchor && !Node.IsPoolAnchor(a) && (a.openingId==anchor.openingId || (!attached && string.IsNullOrEmpty(a.openingId))) && string.IsNullOrEmpty(a.linkedId) && GUILayout.Button("Connect → "+AnchorLabel(Node,a)))
                {
                    bool align=anchor.side!=a.side && (anchor.position==a.position ||
                        EditorUtility.DisplayDialog("Match local position?","Move the destination to "+anchor.position+" in its own node?","Match","Keep offset"));
                    RecordAnchor();Node.Link(anchor,a,align);SceneView.RepaintAll();break;
                }
        }
        else
        {
            if(other.dimensions!=anchor.dimensions || other.linkedId!=anchor.id)
                EditorGUILayout.HelpBox("Dimensions or reciprocal link mismatch.",MessageType.Warning);
            if(!well && GUILayout.Button("Disconnect "+Short(other.id))) {RecordAnchor();other.linkedId=anchor.linkedId=null;}
        }
    }

    enum CutSnap { Off, Distance, Tile }
    CutSnap cutSnap;
    StructureComponent context;
    readonly Vector3[] panelCorners=new Vector3[4];

    float SnapEdge(float value,float pitch)
    {
        if(cutSnap==CutSnap.Tile) return (Mathf.Round(value/pitch-.5f)+.5f)*pitch;
        return cutSnap==CutSnap.Distance && snap.x>0?Mathf.Round(value/snap.x)*snap.x:value;
    }

    void CutHandles(FaceOpening f)
    {
        var center=f.Point(draft.cellSize);
        Vector3 u=default,v=default;
        u[f.U]=v[f.V]=1;
        var pitch=f.Span(draft.cellSize);
        float radius=HandleUtility.GetHandleSize(center)*.08f;
        EditorGUI.BeginChangeCheck();
        var delta=Handles.Slider2D(center,Vector3.Cross(u,v),u,v,radius,Handles.RectangleHandleCap,Vector2.zero)-center;
        if(EditorGUI.EndChangeCheck())
        {
            for(int i=0;i<2;i++)
            {
                float low=f.offset[i]-f.size[i]*.5f;
                f.offset[i]+=SnapEdge(low+delta[i==0?f.U:f.V],pitch[i])-low;
            }
            cut=f; Repaint();
        }
        for(int i=0;i<2;i++)
        for(int sign=-1;sign<=1;sign+=2)
        {
            var axis=i==0?u:v;
            var point=center+axis*(sign*f.size[i]*.5f);
            EditorGUI.BeginChangeCheck();
            var move=Handles.Slider(point,axis,radius*.72f,Handles.CubeHandleCap,0)-point;
            if(!EditorGUI.EndChangeCheck()) continue;
            float edge=f.offset[i]+sign*f.size[i]*.5f;
            float shift=SnapEdge(edge+Vector3.Dot(move,axis),pitch[i])-edge;
            f.offset[i]+=shift*.5f;
            f.size[i]+=sign*shift;
            cut=f; Repaint();
        }
    }

    // Overlay only. Use the generator's solid panels for cut, portal and pool previews.
    void DrawPanels(FaceOpening f,bool valid)
    {
        if(Event.current.type!=EventType.Repaint) return;
        var grid=draft.cellSize;
        var center=f.Point(grid);
        if(!float.IsFinite(center.sqrMagnitude+f.size.sqrMagnitude)) return;
        Vector3 extent=Vector3.one*.015f;
        extent[f.U]=Mathf.Abs(f.size.x);extent[f.V]=Mathf.Abs(f.size.y);
        using(new Handles.DrawingScope(valid?Color.cyan:Color.red))
        {
            Handles.DrawWireCube(center,extent);
            Handles.Label(center+Vector3.up*.12f,$"{f.size.x:F2} × {f.size.y:F2} m");
            Handles.ArrowHandleCap(0,center,Quaternion.FromToRotation(Vector3.forward,(Vector3)f.normal*(f.side==Side.Interior?-1:1)),.5f,EventType.Repaint);
        }
        if(!valid) return;
        bool shared=Node.GetPart(f.cell+f.normal)!=null;
        extent[f.Axis]=Mathf.Min(grid[f.Axis],draft.wallThickness);
        for(int x=f.first.x;x<=f.last.x;x++)
        for(int y=f.first.y;y<=f.last.y;y++)
        for(int k=0;k<4;k++)
        {
            var tile=f.Tile(x,y);
            if(!f.Panel(grid,tile,k,out var lo,out var hi)) continue;
            var p=Vector3.Scale((Vector3)tile+(Vector3)f.normal*.5f,grid);
            for(int j=0;j<4;j++)
            {
                var corner=p;
                corner[f.U]+=j==1 || j==2?hi.x:lo.x;
                corner[f.V]+=j>=2?hi.y:lo.y;
                panelCorners[j]=corner;
            }
            p=(panelCorners[0]+panelCorners[2])*.5f;
            extent[f.U]=hi.x-lo.x;extent[f.V]=hi.y-lo.y;
            using(new Handles.DrawingScope(new Color(.2f,1,.75f,.22f)))
                Handles.DrawAAConvexPolygon(panelCorners);
            using(new Handles.DrawingScope(new Color(.2f,1,.75f,.8f)))
                Handles.DrawWireCube(shared?p:p-(Vector3)f.normal*(extent[f.Axis]*.5f),extent);
        }
    }

    void DrawEditing()
    {
        if(Event.current.type==EventType.Repaint) DrawPool();
        if(pendingPool!=null) return;
        if(cut.HasValue)
        {
            var f=cut.Value;
            using(new Handles.DrawingScope(SelectedRoot().localToWorldMatrix))
            {
                if(Event.current.type==EventType.Repaint) DrawPanels(f,cutIssue==null);
                CutHandles(f);
            }
            return;
        }
        if(cell.HasValue && Node.GetPart(cell.Value)!=null)
        {
            for(int i=0;i<6;i++)
            {
                var f=Node.Face(cell.Value,dirs[i],faceSide);
                var pos=SelectedRoot().TransformPoint(f.Point(draft.cellSize));
                float r=HandleUtility.GetHandleSize(pos)*.065f;
                Color color=f.partial?Color.cyan:f.state==FaceState.Automatic?Color.white:f.state==FaceState.Open?Color.green:Color.yellow;
                using(new Handles.DrawingScope(color))
                    if(Handles.Button(pos,Quaternion.identity,r,r,Handles.DotHandleCap)) ChooseFace(i,faceSide);
            }
            var face=cut??SelectedFace;
            var size=face.partial?face.size:face.Span(draft.cellSize);
            Vector3 extent=Vector3.one*.025f;
            extent[face.U]=size.x;extent[face.V]=size.y;
            using(new Handles.DrawingScope(face.Measure(draft.cellSize)?Color.cyan:Color.red))
                Handles.DrawWireCube(SelectedRoot().TransformPoint(face.Point(draft.cellSize)),extent);
        }
        foreach(var a in Node.access)
        {
            if(mode!=Side.Both && a.side!=mode) continue;
            var root=a.side==Side.Exterior?outside.root:inside.root;
            var pos=root.TransformPoint(a.position);
            var rot=root.rotation*a.rotation;
            using(new Handles.DrawingScope(a==anchor?Color.yellow:Color.cyan,Matrix4x4.TRS(pos,rot,Vector3.one)))
            {
                Handles.DrawWireCube(Vector3.zero,new Vector3(a.dimensions.x,a.dimensions.y,.02f));
                Handles.DrawLine(Vector3.zero,Vector3.forward*.6f);
                if(showPhysics)
                    using(new Handles.DrawingScope(Color.magenta))
                        Handles.DrawWireCube(default,new Vector3(a.dimensions.x,a.dimensions.y,a.transitionDepth*2));
            }
            if(a!=anchor && partTool==null && propTool==null && !cut.HasValue && pendingPool==null)
            {
                var point=pos+rot*Vector3.forward*.6f;
                float radius=HandleUtility.GetHandleSize(point)*.09f;
                using(new Handles.DrawingScope(Color.cyan))
                    if(Handles.Button(point,rot,radius,radius,Handles.DotHandleCap)) {SelectAnchor(a);return;}
            }
            if(a!=anchor) continue;
            if(mode==Side.Both)
                foreach(var b in Node.access) if(b.id==a.linkedId)
                    Handles.DrawDottedLine(pos,(b.side==Side.Exterior?outside.root:inside.root).TransformPoint(b.position),5);
            if(Node.IsPoolAnchor(a) || Node.GetOpening(a,out _)) continue;
            if(tool==Tool.Scale)
            {
                EditorGUI.BeginChangeCheck();
                var dimension=Handles.ScaleHandle(new Vector3(a.dimensions.x,a.dimensions.y,1),pos,rot,HandleUtility.GetHandleSize(pos));
                if(EditorGUI.EndChangeCheck())
                {
                    RecordAnchor();
                    a.dimensions=Vector2.Max((Vector2)dimension,Vector2.one*.1f);
                    var peer=Node.Peer(a);
                    if(peer!=null) peer.dimensions=a.dimensions;
                    Repaint();
                }
                continue;
            }
            EditorGUI.BeginChangeCheck();
            if(tool==Tool.Rotate) rot=Handles.RotationHandle(rot,pos);
            else pos=Handles.PositionHandle(pos,global?Quaternion.identity:rot);
            if(EditorGUI.EndChangeCheck())
            {
                RecordAnchor();
                if(tool!=Tool.Rotate) Node.MoveAnchor(a,Snap(root.InverseTransformPoint(pos),snap.x));
                a.rotation=Quaternion.Inverse(root.rotation)*rot;Repaint();
            }
        }
    }
    Moonpool pendingPool;
    float waterPreview=.25f;
    void PoolEditor()
    {
        var current=cell.HasValue?Node.AtPool(cell.Value):null;
        if(cell.HasValue && pendingPool==null && GUILayout.Button(current is {enabled:true} ? (current.Contains(cell.Value)?"Edit moonpool":"Move moonpool here") : "Add moonpool"))
        {
            pendingPool=current is {enabled:true}?JsonUtility.FromJson<Moonpool>(JsonUtility.ToJson(current)):new Moonpool();
            if(current is not {enabled:true} || !current.Contains(cell.Value)) pendingPool.cell=cell.Value;
            cut=null;
            if(!pendingPool.water) pendingPool.water=AssetDatabase.LoadAssetAtPath<Liquid>("Assets/Blueprints/Liquids/Water.asset");
            SceneView.RepaintAll();
        }
        if(pendingPool!=null)
        {
            var p=pendingPool;
            EditorGUI.BeginChangeCheck();
            p.label=EditorGUILayout.TextField("Name",p.label);
            p.cell.y=EditorGUILayout.IntField("Floor",p.cell.y);
            if(p.enabled && GUILayout.Button("Duplicate moonpool"))
            {p.innerId=p.outerId=null;p.enabled=false;p.cell.x+=p.Tiles.x;}
            p.water=(Liquid)EditorGUILayout.ObjectField("Liquid",p.water,typeof(Liquid),false);
            EditorGUILayout.HelpBox("Click the opposite corner tile in Scene View, or set the footprint below. Zero height is flush with the floor.",MessageType.Info);
            var origin=EditorGUILayout.Vector2IntField("First tile X / Z",new Vector2Int(p.cell.x,p.cell.z));
            p.cell=new Vector3Int(origin.x,p.cell.y,origin.y);
            var count=EditorGUILayout.Vector2IntField("Tiles X / Z",p.Tiles);
            if(count!=p.Tiles) p.Resize(count,draft.cellSize);
            p.opening=EditorGUILayout.Vector2Field("Opening X / Z (m)",p.opening);
            p.rim=EditorGUILayout.FloatField("Minimum rim",p.rim);
            p.deck=EditorGUILayout.FloatField("Deck height (m)",p.deck);
            p.waterHeight=EditorGUILayout.FloatField("Water level (m)",p.waterHeight);
            if(GUILayout.Button("Flush with floor")) p.deck=p.waterHeight=0;
            p.floodedVolume=EditorGUILayout.FloatField("Connected water m³",p.floodedVolume);
            if(EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            string problem=p.Problem(draft,Node);
            if(problem!=null) EditorGUILayout.HelpBox(problem,MessageType.Warning);
            using(new EditorGUI.DisabledScope(problem!=null))
                if(GUILayout.Button("Apply moonpool"))
                {Record();p.Apply(draft,Node);Cancel();Refresh();}
            if(GUILayout.Button("Cancel moonpool preview")) {pendingPool=null;SceneView.RepaintAll();}
        }
        if(current is {enabled:true} || pendingPool!=null)
        {
            EditorGUI.BeginChangeCheck();
            waterPreview=EditorGUILayout.Slider("Water preview",waterPreview,0,1);
            if(EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            if(current is {enabled:true} && GUILayout.Button("Remove moonpool and restore floors"))
            {Record();current.Remove(Node);Cancel();Refresh();}
        }
    }

    void DrawPool()
    {
        if(pendingPool!=null) DrawWell(pendingPool);
        else foreach(var pool in Node.pools) DrawWell(pool);
    }
    void DrawWell(Moonpool p)
    {
        if(p==null || (!p.enabled && pendingPool==null)) return;
        if(pendingPool!=null)
        {
            var span=p.Span(draft.cellSize);
            var root=mode==Side.Exterior?outside.root:inside.root;
            var floor=p.Floor(draft.cellSize,mode==Side.Exterior?Side.Exterior:Side.Interior);
            using(new Handles.DrawingScope(root.localToWorldMatrix))
                DrawPanels(floor,p.Problem(draft,Node)==null && floor.Measure(draft.cellSize));
            var bottom=root.TransformPoint(p.Bottom(draft.cellSize));
            using(new Handles.DrawingScope(p.Problem(draft,Node)==null?Color.green:Color.red))
            {
                Handles.DrawWireCube(bottom,new Vector3(span.x,.03f,span.y));
                Handles.DrawWireCube(bottom,new Vector3(p.opening.x,.04f,p.opening.y));
            }
        }
        if(waterPreview<=0 || mode==Side.Exterior) return;
        var c=inside.root.TransformPoint(p.Bottom(draft.cellSize));
        var u=Vector3.right*p.opening.x*.5f;
        var v=Vector3.forward*p.opening.y*.5f;
        var h=Vector3.up*p.waterHeight;
        using(new Handles.DrawingScope(new Color(.1f,.75f,1,waterPreview)))
        {
            Handles.DrawAAConvexPolygon(c+h-u-v,c+h-u+v,c+h+u+v,c+h+u-v);
            if(p.waterHeight>0) Handles.DrawWireCube(c+h*.5f,new(p.opening.x,p.waterHeight,p.opening.y));
        }
    }
}
