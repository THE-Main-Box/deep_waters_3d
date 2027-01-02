using UnityEngine;
using B=InternalExternalStructureBlueprint;

public sealed partial class RuntimeBuilder
{
    static readonly Vector3Int[] Directions={Vector3Int.forward,Vector3Int.right,Vector3Int.back,Vector3Int.left,Vector3Int.up,Vector3Int.down};
    string filter="";
    bool copyProp;
    int function;
    static void Paint(Rect rect,Color color)
    {
        var prior=GUI.color;
        GUI.color=color;
        GUI.DrawTexture(rect,Texture2D.whiteTexture);
        GUI.color=prior;
    }
    void OnGUI()
    {
        if(!IsOpen || !draft) return;
        GUI.depth=-100;
        var matrix=GUI.matrix;
        float ratio=Mathf.Min(1,Screen.width/1030f,Screen.height/590f);
        GUI.matrix=Matrix4x4.Scale(new Vector3(ratio,ratio,1));
        float w=Screen.width/ratio,h=Screen.height/ratio;
        Paint(new Rect(0,0,w,h),new Color(.035f,.083f,.109f));
        GUI.Box(new Rect(0,0,w,42),"");
        GUILayout.BeginArea(new Rect(10,8,w-20,30));
        GUILayout.BeginHorizontal();
        GUILayout.Label("DEEP WATERS   /   BUILD",GUILayout.Width(170));
        slot=GUILayout.TextField(slot,48,GUILayout.Width(135));
        foreach(var action in new[]{"New","Revert","Save copy","Load","Validate","Deploy"})
            if(GUILayout.Button(action)) File(action);
        if(GUILayout.Button("Close   Esc")) Close();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
        if(IsOpen)
        {
            GUILayout.BeginArea(new Rect(8,48,198,h-93),GUI.skin.box);
            Catalog();
            GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(w-310,48,302,h-93),GUI.skin.box);
            detailScroll=GUILayout.BeginScrollView(detailScroll);
            Details();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            Plan(new Rect(212,48,w-530,h-93));
            GUI.Label(new Rect(14,h-41,w-28,40),message);
        }
        GUI.matrix=matrix;
    }

    void Catalog()
    {
        GUILayout.Label("CATALOG   ·   "+draft.structureName);
        filter=GUILayout.TextField(filter,48);
        if(GUILayout.Button("Select   /   cancel tool")) ResetSelection();
        catalogScroll=GUILayout.BeginScrollView(catalogScroll);
        bool Match(string title)=>title.IndexOf(filter,System.StringComparison.OrdinalIgnoreCase)>=0;
        GUILayout.Label("MODULES");
        foreach(var item in draft.models.parts)
            if(Match(item.ToString()) && GUILayout.Button(item.ToString()))
            {ResetSelection();module=item.id;}
        GUILayout.Label("PROPS    /    EQUIPMENT");
        foreach(var item in catalog)
            if(Match(item.ToString()) && GUILayout.Button(item.ToString()))
            {
                ResetSelection();
                equipment=item.id;
                side=PropConfiguration.SideFor(item,side);
                if(item.id.StartsWith("device/") && System.Enum.TryParse<DeviceKind>(item.id.Substring(7),out var kind))
                    side=DeviceSettings.MountSide(kind,side);
                height=-draft.cellSize.y*.5f+item.size.y*.5f;
            }
        GUILayout.EndScrollView();
    }

    void Plan(Rect area)
    {
        GUI.BeginGroup(area);
        var canvas=new Rect(Vector2.zero,area.size);
        Paint(canvas,new Color(.05f,.138f,.167f));
        var e=Event.current;
        Vector2 center=area.size*.5f+pan;
        Vector3 size=draft.cellSize;
        float unit=zoom/Mathf.Max(size.x,size.z);
        Vector2 Pixel(Vector3 p)=>center+new Vector2(p.x,-p.z)*unit;
        Vector2 tile=new Vector2(size.x,size.z)*unit;
        Rect Cell(Vector3Int c)=>new(Pixel(Vector3.Scale(c,size))-tile*.5f+Vector2.one,tile-Vector2.one*2);
        bool over=canvas.Contains(e.mousePosition);
        var mouse=(e.mousePosition-center)/unit;
        Vector3 local=new(mouse.x,floor*size.y+height,-mouse.y);
        var cell=ConstructionCore.Cell(local,size,floor);
        var pos=prop!=null && moving?prop.mount.Resolve(prop.position,local,snap):ConstructionCore.Snap(local,snap);
        if(e.type==EventType.Repaint)
        {
            Color line=new(.13f,.24f,.25f);
            for(float x=(center.x+tile.x/2)%tile.x;x<area.width;x+=tile.x) Paint(new Rect(x,0,1,area.height),line);
            for(float y=(center.y+tile.y/2)%tile.y;y<area.height;y+=tile.y) Paint(new Rect(0,y,area.width,1),line);
            foreach(var p in Node.Parts)
                foreach(var c in p.cells)
                {
                    if(c.y!=floor) continue;
                    var r=Cell(c);
                    Paint(r,p==part?new Color(.82f,.5f,.12f):new Color(.14f,.38f,.43f));
                    if(Node.AtPool(c)!=null) Paint(new Rect(r.center-Vector2.one*7,Vector2.one*14),Color.blue);
                    if(c==p.anchor) Arrow(r.center,p.turns*90,r.width*.35f);
                }
            foreach(var p in Node.Props)
            {
                if(!Shown(p)) continue;
                var at=Pixel(p.position);
                var extent=Vector3.Scale(draft.models.Prop(p.type).size,p.scale);
                var half=Vector2.Max(new Vector2(4,4),new Vector2(extent.x,extent.z)*(.5f*unit));
                Paint(new Rect(at-half,half*2),p==prop?Color.yellow:Color.cyan);
                Arrow(at,p.rotation.eulerAngles.y,10);
            }
        }
        string type=module??(moving?part?.type:null);
        string issue=type==null?null:Node.PlanPart(draft.models,type,cell,turns,moving?part:null,footprint);
        if(over && type!=null)
        {
            if(issue!=null) Paint(Cell(cell),new Color(1,.1f,.1f,.6f));
            else foreach(var c in footprint) Paint(Cell(c),new Color(.4f,1,.55f,.65f));
            Arrow(Cell(cell).center,turns*90,tile.x*.4f);
        }
        else if(over && (equipment!=null || moving))
        {
            var at=Pixel(pos);
            Paint(new Rect(at-Vector2.one*6,Vector2.one*12),Color.green);
            Arrow(at,turns*90,14);
        }
        string tool=type??equipment??(moving?"Move":"Select");
        GUI.Label(new Rect(6,4,area.width-12,46),$"{side}   /   {tool}   {cell}   {issue}\nR rotate   M move   Ctrl+D copy   Middle drag / wheel zoom");
        if(over && e.type==EventType.ScrollWheel)
        {
            float next=Mathf.Clamp(zoom*Mathf.Exp(-e.delta.y*.08f),16,220);
            pan+=(e.mousePosition-center)*(1-next/zoom);
            zoom=next;e.Use();
        }
        if(over && e.type==EventType.MouseDrag && e.button==2){pan+=e.delta;e.Use();}
        if(over && e.type==EventType.MouseDown)
        {
            GUI.FocusControl(null);
            if(e.button==1) ResetSelection();
            if(e.button==0)
            {
                if(issue!=null) message=issue;
                else if(type!=null)
                {
                    if(moving){Node.MovePart(draft.models,part,cell,turns);moving=false;}
                    else
                    {
                        var placed=Node.AddPart(draft.models,type,cell,turns);
                        if(placed!=null && copyModule!=null && type==copyModule.type) placed.CopyEquipment(copyModule);
                    }
                }
                else if(equipment!=null)
                {
                    var p=Node.AddProp(draft.models,equipment,side,pos);
                    p.rotation=Quaternion.Euler(0,turns*90,0);
                    side=p.side;
                }
                else if(moving && prop!=null)
                {
                    if(copyProp) prop=ConstructionCore.Duplicate(draft,Node,prop);
                    TransformProp(pos,Quaternion.Euler(0,turns*90,0)*prop.rotation,prop.scale);
                    moving=copyProp=false;turns=0;
                }
                else
                {
                    ResetSelection();
                    float radius=12;
                    foreach(var p in Node.Props)
                    {
                        float distance=Vector2.Distance(Pixel(p.position),e.mousePosition);
                        if(Shown(p) && distance<radius){prop=p;radius=distance;}
                    }
                    if(prop!=null) height=prop.position.y-floor*size.y;
                    else {part=Node.GetPart(cell);turns=part?.turns??0;}
                }
            }
            e.Use();
        }
        GUI.EndGroup();
    }

    bool Shown(B.Placement p)=>(p.side==side || p.side==Side.Both) &&
        Mathf.Abs(p.position.y-floor*draft.cellSize.y)<=draft.cellSize.y*.5f+.001f;

    static void Arrow(Vector2 at,float angle,float length)
    {
        var matrix=GUI.matrix;
        GUIUtility.RotateAroundPivot(angle,at);
        Paint(new Rect(at.x-1,at.y-length,2,length),Color.white);
        GUI.matrix=matrix;
    }
}
