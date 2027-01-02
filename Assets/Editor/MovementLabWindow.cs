using UnityEditor;
using UnityEngine;
using Handle = MovementLabGraph.Handle;
using Kind = MovementLabGraph.Kind;

/// <summary>Editor de uma curva por vez. A janela só grava no alvo ao confirmar Apply.</summary>
public class MovementLabWindow : EditorWindow
{
    [SerializeField] private MovementComponent source;
    private readonly MovementLabGraph graph = new MovementLabGraph();
    private MovementLabDraft Draft => graph.Draft;
    private static readonly string[] Charts = { "Velocidade", "Salto", "Giro" };
    private readonly Vector3[] line = new Vector3[1024];
    private Rect view, projectedView, plot, gridView;
    private int divisions;
    private readonly string[] ticksX = new string[21], ticksY = new string[21];
    private static readonly GUIContent PreviewStepLabel = new GUIContent("Preview Time Step (s)",
        "Zero usa o passo definitivo. A prévia nunca usa um passo menor que o definitivo.");
    private Vector2 scroll, origin, previousSize;
    private bool fit = true, extra, secondary, settings, axes, pan, moved, horizontal;
    private Handle active;
    private int revision = -1, length, capture;
    private string message;

    [MenuItem("Tools/Deep Waters/Movement Lab")]
    private static void Open() => GetWindow<MovementLabWindow>("Movement Lab");

    private static MovementComponent Find(GameObject go) => go ?
        go.GetComponentInParent<MovementComponent>(true) ?? go.GetComponentInChildren<MovementComponent>(true) : null;

    private void OnEnable()
    {
        minSize = new Vector2(360, 410);
        wantsMouseMove = true;
        Undo.undoRedoPerformed += OnUndo;
        Load(source ? source : Find(Selection.activeGameObject));
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= OnUndo;
        Draft.Dispose();
    }

    private void OnUndo()
    {
        if (Draft.Modified)
            message = "Undo/Redo externo. Revert lê o estado atual. Apply grava os campos editados.";
        else
            Load(source);
        Repaint();
    }

    private void OnSelectionChange()
    {
        var candidate = Find(Selection.activeGameObject);
        if (candidate && candidate != source)
            SelectEntity(candidate);
    }

    private void SelectEntity(MovementComponent target)
    {
        if (Draft.Modified && !EditorUtility.DisplayDialog("Movement Lab",
            "Descartar o rascunho e trocar de entidade?", "Descartar", "Continuar editando"))
            return;
        fit = true;
        Load(target);
    }

    private void Load(MovementComponent target)
    {
        Finish();
        source = target;
        Draft.Load(source);
        message = graph.Limit = null;
        if (source)
        {
            if (!Draft.Jump && graph.Chart == Kind.Jump)
                graph.Chart = Kind.Speed;
            graph.Invalidate();
        }
        Repaint();
    }

    private void Update()
    {
        if (!source || !Draft.Motion || !graph.Pending)
            return;
        if (graph.Recalculate(EditorApplication.timeSinceStartup, moved && active != Handle.None))
        {
            if (fit && active == Handle.None)
                Fit();
            Repaint();
        }
    }

    private void Fit()
    {
        float x = Mathf.Max(0.1f, graph.EndTime), y = Mathf.Max(0.1f, graph.MaxValue);
        view = new Rect(-0.04f * x, -0.09f * y, 1.1f * x, 1.22f * y);
    }

    private void OnGUI()
    {
        float w = position.width, h = position.height;
        var selected = (GameObject)EditorGUI.ObjectField(new Rect(6, 5, w < 700 ? w - 180 : w - 495, 20),
            source ? source.gameObject : null, typeof(GameObject), true);
        if (selected != (source ? source.gameObject : null))
        {
            var target = Find(selected);
            if (!selected || target)
                SelectEntity(target);
            else
                message = "O objeto precisa de MovementComponent.";
            GUIUtility.ExitGUI();
        }
        if (!source || !Draft.Motion)
        {
            EditorGUI.HelpBox(new Rect(8, 36, w - 16, 48), message ??
                "Selecione uma entidade com MovementComponent na Hierarchy ou no Project.", MessageType.Info);
            return;
        }

        var chart = (Kind)GUI.Toolbar(w < 700 ? new Rect(6, 29, w - 12, 20) : new Rect(w - 480, 4, 308, 22), (int)graph.Chart, Charts);
        if (chart != graph.Chart)
        {
            graph.Chart = chart;
            fit = true;
            scroll = Vector2.zero;
            Change();
            GUIUtility.ExitGUI();
        }
        using (new EditorGUI.DisabledScope(!Draft.Modified || EditorApplication.isPlayingOrWillChangePlaymode ||
            PrefabUtility.IsPartOfImmutablePrefab(source)))
        {
            if (GUI.Button(new Rect(w - 164, 4, 78, 22), Draft.Modified ? "Apply *" : "Apply"))
            {
                GUI.FocusControl(null);
                try { Draft.Apply(); Change(); }
                catch (System.InvalidOperationException e) { message = e.Message; }
                GUIUtility.ExitGUI();
            }
        }
        if (GUI.Button(new Rect(w - 82, 4, 76, 22), "Revert"))
        {
            GUI.FocusControl(null);
            Load(source);
            GUIUtility.ExitGUI();
        }

        bool stacked = w < 700;
        float panelY = stacked ? Mathf.Max(190f, h * 0.5f) : 34f;
        float chartWidth = stacked ? w : w - 320;
        float chartHeight = stacked ? panelY : h;
        plot = new Rect(54, stacked ? 70 : 45, chartWidth - 69, chartHeight - (stacked ? 151 : 126));
        if (capture != 0 || graph.Count >= 2 && view.width > 0f)
            GraphGUI();
        string status = message ?? graph.Limit ?? graph.Notice ??
            (EditorApplication.isPlaying ? "Apply disponível em Edit Mode." :
            "Arraste um ponto para editar ou o fundo para mover. Roda amplia. Shift só X, Ctrl só Y.");
        EditorGUI.HelpBox(new Rect(6, chartHeight - 49, chartWidth - 6, 44), status, MessageType.None);
        GUILayout.BeginArea(new Rect(stacked ? 6 : w - 311, panelY, stacked ? w - 12 : 305, h - panelY - 6));
        scroll = EditorGUILayout.BeginScrollView(scroll);
        float old = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 158;
        Panel();
        EditorGUIUtility.labelWidth = old;
        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void Change()
    {
        message = graph.Limit = null;
        graph.Invalidate();
        Repaint();
    }

    private void Field(string name)
    {
        var field = Draft.Field(name);
        EditorGUI.BeginChangeCheck();
        GUI.SetNextControlName(name);
        if (field.propertyType == SerializedPropertyType.Vector3)
        {
            // A separate line keeps all three numeric inputs inside the scroll viewport.
            EditorGUILayout.LabelField(field.displayName, EditorStyles.boldLabel);
            var value = EditorGUILayout.Vector3Field(GUIContent.none, field.vector3Value);
            if (value != field.vector3Value)
                field.vector3Value = value;
        }
        else
            EditorGUILayout.PropertyField(field, true);
        if (EditorGUI.EndChangeCheck())
        {
            if (name == "deceleration")
                field.vector3Value = Vector3.Max(Vector3.zero, field.vector3Value);
            Draft.Edit(field);
            Change();
        }
    }

    private void Panel()
    {
        bool jump = graph.Chart == Kind.Jump;
        bool turn = graph.Chart == Kind.Turn;
        EditorGUILayout.LabelField("Parâmetros da curva", EditorStyles.boldLabel);
        if (jump && Draft.Jump)
        {
            Field("jumpMode");
            Field("jumpSpeed");
            Field("jumpAcceleration");
            Field("jumpDeceleration");
            Field("fallAcceleration");
            Field("maxRiseSpeed");
            Field("maxFallSpeed");
            Field("targetRiseSpeed");
            Field("maxJumpDuration");
            Field("jumpMultiplier");
            EditorGUILayout.HelpBox(Draft.Jump.JumpMode == JumpMode.Sustained
                ? "Sustained usa Jump Acceleration e Max Jump Duration."
                : Draft.Jump.JumpMode == JumpMode.VelocityScale
                    ? "Velocity Scale multiplica a velocidade inicial, que aqui é zero."
                    : "Este modo usa Jump Speed. Para usar Jump Acceleration, escolha Sustained.",
                MessageType.None);
            Field("enableJumpCut");
            Field("minJumpDuration");
            Field("jumpCutMultiplier");
            Field("releaseDeceleration");
            secondary = EditorGUILayout.Foldout(secondary, "Outros ajustes de salto", true);
            if (secondary)
            {
                EditorGUILayout.HelpBox("O cenário simula um lançamento do repouso, sem Fast Fall ou saltos extras.", MessageType.None);
                Field("verticalVelocityMultiplier");
                Field("verticalVelocityResetMode");
                Field("requireGrounded");
                Field("jumpCooldown");
                Field("coyoteTime");
                Field("jumpBufferTime");
                Field("maxJumpCount");
                Field("airJumpMultiplier");
                Field("autoJump");
                Field("enableFastFall");
                Field("fastFallAcceleration");
                Field("maxFastFallSpeed");
            }
        }
        else if (jump)
            EditorGUILayout.HelpBox("O salto precisa de JumpComponent ativo nesta entidade.", MessageType.Info);
        else
        {
            Field("maxSpeed");
            Field("maxAcceleration");
            Field("deceleration");
            if (turn)
            {
                Field("keepMomentumToDirectionChange");
                Field("directionChangeSpeed");
                Field("directionChangeAcceleration");
                Field("directionChangeDeceleration");
                Field("minimumMomentumSpeed");
                Field("airDirectionChangeMultiplier");
                Field("enableTurnSpeedLoss");
                Field("reverseDirectionThreshold");
                Field("momentumRetention");
                Field("reverseMomentumRetention");
            }
        }

        extra = EditorGUILayout.Foldout(extra, "Modificadores", true);
        if (extra)
        {
            Field("useGravity");
            Field("dragAxes");
            if (!jump)
            {
                Field("speedMultiplierAxes");
                Field("accelerationMultiplierAxes");
                Field("decelerationMultiplierAxes");
            }
            else if (Draft.Jump)
            {
                Field("enableApexHang");
                Field("apexThreshold");
                Field("apexAccelerationModifier");
                Field("maxApexDuration");
            }
        }
        EditorGUILayout.Space();
        EditorGUI.BeginChangeCheck();
        graph.Duration = Mathf.Clamp(EditorGUILayout.DelayedFloatField("Duração (s)", graph.Duration), 0.5f, 15f);
        if (turn)
        {
            graph.TurnAt = EditorGUILayout.Slider("Início do giro (s)", graph.TurnAt, 0.1f, graph.Duration - 0.1f);
            graph.Angle = EditorGUILayout.Slider("Ângulo (°)", graph.Angle, 5f, 180f);
            if (Draft.Motion.KeepMomentumToDirectionChange && Draft.Motion.EnableTurnSpeedLoss)
                graph.RetentionView = EditorGUILayout.Toggle("Mostrar retenção (%)", graph.RetentionView);
            else
                graph.RetentionView = false;
        }
        else if (!jump)
            graph.Release = EditorGUILayout.Slider("Soltar em (s)", graph.Release, 0.1f, graph.Duration - 0.1f);
        if (EditorGUI.EndChangeCheck())
            Change();

        GUILayout.BeginHorizontal();
        bool auto = GUILayout.Toggle(fit, "Auto Fit");
        bool reset = GUILayout.Button("Reset View");
        if (reset || auto && !fit)
            Fit();
        fit = auto;
        GUILayout.EndHorizontal();
        axes = EditorGUILayout.Foldout(axes, "Limites dos eixos", true);
        if (axes)
        {
            EditorGUI.BeginChangeCheck();
            Vector2 min = EditorGUILayout.Vector2Field("Mínimo", view.min);
            Vector2 max = EditorGUILayout.Vector2Field("Máximo", view.max);
            if (EditorGUI.EndChangeCheck() && max.x > min.x && max.y > min.y)
            {
                view = new Rect(min, max - min);
                fit = false;
            }
        }
        settings = EditorGUILayout.Foldout(settings, "Resolução e simulação", true);
        if (!settings)
            return;
        graph.GraphResolution = EditorGUILayout.IntSlider("Graph Resolution", graph.GraphResolution, 16, 1024);
        graph.DragResolution = EditorGUILayout.IntSlider("Drag Resolution", graph.DragResolution, 8, graph.GraphResolution);
        graph.GridDensity = EditorGUILayout.IntSlider("Grid Density", graph.GridDensity, 2, 20);
        graph.PreviewRate = EditorGUILayout.IntSlider("Prévias/s", graph.PreviewRate, 1, 60);
        graph.PreviewTimeStep = Mathf.Clamp(EditorGUILayout.DelayedFloatField(
            PreviewStepLabel, graph.PreviewTimeStep), 0f, 0.1f);
        EditorGUI.BeginChangeCheck();
        graph.SimulationTimeStep = Mathf.Clamp(EditorGUILayout.DelayedFloatField("Simulation Time Step (s)",
            graph.SimulationTimeStep), 0.002f, 0.05f);
        graph.MaxSimulationSteps = Mathf.Clamp(EditorGUILayout.DelayedIntField("Max Simulation Steps",
            graph.MaxSimulationSteps), 32, 16384);
        if (EditorGUI.EndChangeCheck())
            Change();
    }

    private Vector2 Pixel(Vector2 p) => new Vector2((p.x - view.x) / view.width * plot.width,
        (view.yMax - p.y) / view.height * plot.height);

    private Vector2 Data(Vector2 p) => new Vector2(view.x + p.x / plot.width * view.width,
        view.yMax - p.y / plot.height * view.height);

    private void OnLostFocus() => Finish();

    private void Finish()
    {
        if (capture == 0)
            return;
        if (GUIUtility.hotControl == capture)
            GUIUtility.hotControl = 0;
        if (moved && !pan)
            graph.Invalidate();
        active = Handle.None;
        capture = 0;
        moved = pan = false;
        Repaint();
    }

    private void GraphGUI()
    {
        var e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive);
        Vector2 mouse = e.mousePosition - plot.position;
        bool inside = plot.Contains(e.mousePosition);
        int hit = -1;
        float nearest = 121f;
        for (int i = 0; i < graph.ControlCount; i++)
        {
            float dist = (Pixel(graph.Point(graph.Controls[i].index)) - mouse).sqrMagnitude;
            if (dist < nearest)
            {
                nearest = dist;
                hit = i;
            }
        }
        if (inside && e.type == EventType.MouseMove)
            Repaint();
        if (inside && e.type == EventType.ScrollWheel && capture == 0)
        {
            var anchor = Data(mouse);
            float scale = Mathf.Exp(e.delta.y * 0.07f);
            if (!e.control)
                view.width = Mathf.Clamp(view.width * scale, 0.005f, 1000f);
            if (!e.shift)
                view.height = Mathf.Clamp(view.height * scale, 0.005f, 1e7f);
            view.position += anchor - Data(mouse);
            fit = false;
            e.Use();
            Repaint();
        }
        if (inside && e.type == EventType.MouseDown && (e.button == 0 || e.button == 2) && !graph.Pending)
        {
            GUI.FocusControl(null);
            capture = GUIUtility.hotControl = id;
            origin = mouse;
            pan = hit < 0 || e.button == 2;
            if (!pan)
            {
                active = graph.Controls[hit].id;
                graph.BeginDrag();
            }
            e.Use();
        }
        if (capture != 0 && e.type == EventType.MouseDrag)
        {
            if (pan)
            {
                fit = false;
                view.position += Data(mouse - e.delta) - Data(mouse);
            }
            else if (moved || (mouse - origin).sqrMagnitude > 4f)
            {
                if (!moved)
                    horizontal = Mathf.Abs(mouse.x - origin.x) > Mathf.Abs(mouse.y - origin.y);
                moved = true;
                graph.Drag(active, Data(mouse), horizontal);
            }
            e.Use();
            Repaint();
        }
        if (capture != 0 && (e.type == EventType.MouseUp || e.type == EventType.Ignore))
        {
            Finish();
            e.Use();
        }
        if (e.type != EventType.Repaint || graph.Count < 2)
            return;

        EditorGUIUtility.AddCursorRect(plot, hit >= 0 ? MouseCursor.Link : MouseCursor.Pan);
        EditorGUI.DrawRect(plot, new Color(0.08f, 0.11f, 0.15f));
        DrawGrid();
        GUI.BeginGroup(plot);
        DrawCurve();
        GUI.EndGroup();
        string unit = graph.Chart == Kind.Speed ? "m/s" : graph.Chart == Kind.Jump ? "m" : graph.RetentionView ? "%" : "°";
        Vector2 p = Data(mouse);
        string readout = inside ? $"{p.x:F3} s   {p.y:F3} {unit}" : $"Tempo (s)   •   {unit}";
        if (hit >= 0)
            readout += "    " + graph.Controls[hit].label;
        GUI.Label(new Rect(54, plot.y - 20, plot.width, 20), readout + (graph.Approximate ? "    Prévia aproximada" : ""));
    }

    private void DrawGrid()
    {
        var color = new Color(1f, 1f, 1f, 0.12f);
        if (gridView != view || divisions != graph.GridDensity)
        {
            gridView = view;
            divisions = graph.GridDensity;
            for (int i = 0; i <= divisions; i++)
            {
                ticksX[i] = (view.x + view.width * i / divisions).ToString("0.###");
                ticksY[i] = (view.y + view.height * i / divisions).ToString("0.###");
            }
        }
        for (int i = 0; i <= divisions; i++)
        {
            float fraction = (float)i / graph.GridDensity;
            float x = plot.x + fraction * plot.width, y = plot.yMax - fraction * plot.height;
            EditorGUI.DrawRect(new Rect(x, plot.y, 1, plot.height), color);
            EditorGUI.DrawRect(new Rect(plot.x, y, plot.width, 1), color);
            GUI.Label(new Rect(x - 18, plot.yMax, 48, 20), ticksX[i]);
            GUI.Label(new Rect(2, y - 10, 51, 20), ticksY[i]);
        }
    }

    private void DrawCurve()
    {
        int points = Mathf.Min(graph.Count, moved ? graph.DragResolution : graph.GraphResolution);
        if (revision != graph.Revision || previousSize != plot.size || view != projectedView || length != points)
        {
            revision = graph.Revision;
            projectedView = view;
            previousSize = plot.size;
            length = points;
            for (int i = 0; i < points; i++)
                line[i] = Pixel(graph.Point(Mathf.RoundToInt(i * (graph.Count - 1f) / (points - 1))));
        }
        using (new Handles.DrawingScope(new Color(0.22f, 0.83f, 1f)))
            Handles.DrawAAPolyLine(3f, length, line);
        for (int i = 0; i < graph.ControlCount; i++)
        {
            var c = graph.Controls[i];
            Vector2 p = Pixel(graph.Point(c.index));
            if (p.x < 0 || p.x > plot.width || p.y < 0 || p.y > plot.height)
                continue;
            EditorGUI.DrawRect(new Rect(p.x - 5, p.y - 5, 10, 10), active == c.id ? Color.white : Color.yellow);
            GUI.Label(new Rect(Mathf.Clamp(p.x - 35, 2, plot.width - 100), p.y + 5, 100, 20), c.label, EditorStyles.whiteMiniLabel);
        }
    }
}
