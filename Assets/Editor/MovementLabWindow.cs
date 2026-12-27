using UnityEditor;
using UnityEngine;
using Sample = MovementPreview.Sample;

/// <summary>Editor de parâmetros e comparação de trajetórias sem executar a cena.</summary>
public class MovementLabWindow : EditorWindow
{
    [SerializeField] private MovementComponent source;
    private SerializedObject settings;
    private int tab;
    private Vector2 scroll;
    private bool dirty = true, playing, compare = true;
    private float cursor, playback = 1f;
    private double lastTime, rebuildAt, nextLiveRefresh;
    private bool live;
    private float peak;
    private readonly MovementPreview preview = new MovementPreview();
    private readonly Chart[] charts = { new Chart(), new Chart(), new Chart() };
    private Sample[] frames, baseline;
    private string error;
    private MovementPreview.Scenario scenario = new MovementPreview.Scenario
    {
        duration = 4f, frequency = 60, turnTime = 1f, angle = 90f, stopTime = 3f,
        airControl = 0.3f, jump = true, jumpTime = 1.6f, hold = 0.3f, secondJumpTime = 2f
    };

    private static readonly Color Cyan = new Color(0.21f, 0.84f, 0.93f);
    private static readonly Color Green = new Color(0.4f, 0.96f, 0.58f);
    private static readonly Color Gold = new Color(1f, 0.7f, 0.28f);
    private static readonly Color Ghost = new Color(0.58f, 0.65f, 0.74f);
    private static readonly string[] Tabs = { "Movimento", "Salto", "Cenário" };
    private static readonly string[] Rates = { "30 Hz", "60 Hz", "120 Hz" };
    private static readonly int[] Frequencies = { 30, 60, 120 };

    [MenuItem("Tools/Deepwaters/Movement Lab")]
    private static void Open() => GetWindow<MovementLabWindow>("Movement Lab");

    private void OnEnable()
    {
        minSize = new Vector2(850f, 590f);
        Undo.undoRedoPerformed += Refresh;
        EditorApplication.playModeStateChanged += ModeChanged;
        if (!source)
            UseSelection();
        Refresh();
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= Refresh;
        EditorApplication.playModeStateChanged -= ModeChanged;
        preview.Dispose();
        settings?.Dispose();
        settings = null;
    }

    private void ModeChanged(PlayModeStateChange mode)
    {
        playing = live = false;
        preview.Dispose();
        Refresh();
    }

    private void UseSelection()
    {
        if (Selection.activeGameObject)
            SetSource(Selection.activeGameObject.GetComponentInParent<MovementComponent>());
    }

    private void SetSource(MovementComponent value)
    {
        preview.Dispose();
        scenario.airControl = 0.3f;
        source = value;
        cursor = 0f;
        playing = false;
        frames = baseline = null;
        if (source)
        {
            foreach (var component in source.GetComponents<MonoBehaviour>())
            {
                if (!component || component.GetType().Name != "PlayerMovement")
                    continue;
                using var player = new SerializedObject(component);
                var air = player.FindProperty("airControl");
                if (air != null)
                    scenario.airControl = air.floatValue;
            }
        }
        Refresh();
    }

    private void Refresh()
    {
        rebuildAt = 0;
        dirty = true;
        Repaint();
    }

    private void ScheduleEdit()
    {
        // Coalesce slider drags and text edits into one simulation after the last edit.
        dirty = true;
        rebuildAt = EditorApplication.timeSinceStartup + 0.12;
    }

    private void Update()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || (!dirty && !playing))
            return;
        if (!source)
        {
            preview.Dispose();
            dirty = playing = false;
            return;
        }

        double now = EditorApplication.timeSinceStartup;
        if (dirty && now >= rebuildAt)
        {
            dirty = false;
            try
            {
                frames = preview.Calculate(source, scenario, false, frames);
                baseline = compare && source.KeepMomentumToDirectionChange
                    ? preview.Calculate(source, scenario, true, baseline) : null;
                peak = 0f;
                foreach (var frame in frames)
                    peak = Mathf.Max(peak, frame.position.y);
                foreach (var chart in charts)
                    chart.valid = false;
                cursor = Mathf.Min(cursor, scenario.duration);
                error = null;
            }
            catch (System.Exception exception)
            {
                frames = baseline = null;
                preview.Dispose();
                error = exception.Message;
                Debug.LogException(exception);
            }
            Repaint();
        }

        if (!playing || now - lastTime < 1.0 / 60.0)
            return;
        cursor = Mathf.Min(scenario.duration, cursor + (float)(now - lastTime) * playback);
        lastTime = now;
        playing = cursor < scenario.duration;
        Repaint();
    }

    private void OnInspectorUpdate()
    {
        if (!source && frames != null)
        {
            preview.Dispose();
            frames = baseline = null;
        }
        if (Application.isPlaying && live && source && EditorApplication.timeSinceStartup >= nextLiveRefresh)
        {
            nextLiveRefresh = EditorApplication.timeSinceStartup + 0.25;
            Repaint();
        }
    }

    private void OnGUI()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label("DEEPWATERS   /   MOVEMENT LAB", EditorStyles.boldLabel, GUILayout.Width(235));
            var selected = (MovementComponent)EditorGUILayout.ObjectField(source, typeof(MovementComponent), true);
            if (selected != source)
                SetSource(selected);
            if (GUILayout.Button("Usar seleção", EditorStyles.toolbarButton))
                UseSelection();
            if (GUILayout.Button("Recalcular", EditorStyles.toolbarButton))
                Refresh();
        }
        if (!source)
        {
            EditorGUILayout.HelpBox("Selecione um objeto com MovementComponent ou um filho dele e clique em Usar seleção. O salto é opcional. Rigidbody ou animação isolados não são simulados.", MessageType.Info);
            return;
        }

        if (Application.isPlaying)
        {
            live = EditorGUILayout.ToggleLeft("Monitorar a entidade em tempo real (4 Hz)", live);
            if (!live)
            {
                EditorGUILayout.HelpBox("Prévia e monitoramento pausados durante o jogo. Ative o monitor para ver dados e editar os componentes.", MessageType.Info);
                return;
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(Mathf.Clamp(position.width * 0.36f, 325f, 465f))))
            {
                int choice = GUILayout.Toolbar(tab, Tabs);
                if (choice != tab)
                {
                    scroll = Vector2.zero;
                    tab = choice;
                }
                scroll = EditorGUILayout.BeginScrollView(scroll);
                float width = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = 177f;
                if (tab == 2)
                    DrawScenario();
                else
                    DrawSettings(tab == 0 ? (Object)source : source.GetComponent<JumpComponent>());
                EditorGUIUtility.labelWidth = width;
                EditorGUILayout.EndScrollView();
            }

            using (new EditorGUILayout.VerticalScope())
            {
                if (Application.isPlaying)
                    DrawLive();
                else if (error != null)
                    EditorGUILayout.HelpBox(error, MessageType.Error);
                else if (frames != null)
                    DrawReplay();
            }
        }
    }

    private void DrawSettings(Object component)
    {
        if (!component)
        {
            EditorGUILayout.HelpBox("Adicione JumpComponent à entidade para configurar saltos.", MessageType.Info);
            return;
        }
        if (settings == null || settings.targetObject != component)
        {
            settings?.Dispose();
            settings = new SerializedObject(component);
        }
        settings.UpdateIfRequiredOrScript();
        MovementComponentEditor.DrawFields(settings);
        if (settings.ApplyModifiedProperties())
            ScheduleEdit();
    }

    private void DrawScenario()
    {
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.LabelField("Simulação em piso plano", EditorStyles.boldLabel);
        scenario.frequency = EditorGUILayout.IntPopup("Frequência", scenario.frequency, Rates, Frequencies);
        scenario.duration = EditorGUILayout.Slider("Duração (s)", scenario.duration, 1f, 10f);
        scenario.turnTime = EditorGUILayout.Slider("Virar em (s)", scenario.turnTime, 0f, scenario.duration);
        scenario.angle = EditorGUILayout.Slider("Giro desde +Z (°)", scenario.angle, -180f, 180f);
        scenario.stopTime = EditorGUILayout.Slider("Soltar direção (s)", scenario.stopTime, 0f, scenario.duration);
        scenario.airControl = EditorGUILayout.Slider("Controle aéreo linear", scenario.airControl, 0f, 1f);
        scenario.jump = EditorGUILayout.Toggle("Solicitar salto", scenario.jump);
        if (scenario.jump)
        {
            scenario.jumpTime = EditorGUILayout.Slider("Saltar em (s)", scenario.jumpTime, 0f, scenario.duration);
            scenario.hold = EditorGUILayout.Slider("Manter por (s)", scenario.hold, 0f, scenario.duration);
            scenario.secondJump = EditorGUILayout.Toggle("Segundo pedido", scenario.secondJump);
            if (scenario.secondJump)
                scenario.secondJumpTime = EditorGUILayout.Slider("Segundo salto (s)", scenario.secondJumpTime, scenario.jumpTime, scenario.duration);
            scenario.fastFall = EditorGUILayout.Toggle("Pedir queda rápida", scenario.fastFall);
        }
        if (EditorGUI.EndChangeCheck())
            ScheduleEdit();
        EditorGUILayout.HelpBox("Os pedidos respeitam a autorização do salto. Os ajustes de cenário só alteram a prévia.", MessageType.Info);
    }

    private void DrawLive()
    {
        GUILayout.Label("PLAY MODE    /    Dados da entidade", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Velocidade (m/s)", source.Velocity.ToString("F2"));
        EditorGUILayout.LabelField("Voluntária XZ (m/s)", source.VoluntaryVelocity.ToString("F2"));
        EditorGUILayout.LabelField("Alvo (m/s)", source.EffectiveTargetVelocity.ToString("F2"));
        EditorGUILayout.LabelField("Giro", $"{source.CurrentDirectionChangeSpeed:F1} °/s   •   {source.DirectionChangeAngle:F1}° restantes");
        EditorGUILayout.LabelField("Inversão", source.IsReversing ? "Sim" : "Não");
        var jump = source.GetComponent<JumpComponent>();
        if (jump && jump.isActiveAndEnabled)
        {
            EditorGUILayout.LabelField("Salto", $"{jump.State}   •   {jump.JumpElapsedTime:F2} s");
            EditorGUILayout.LabelField("Saltos restantes", jump.RemainingJumpCount.ToString());
        }
        EditorGUILayout.HelpBox("A prévia está pausada. Ajustes em Play Mode são temporários.", MessageType.Info);
    }

    private void DrawReplay()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(playing ? "Pausar" : "Reproduzir", GUILayout.Width(90)))
            {
                if (cursor >= scenario.duration)
                    cursor = 0f;
                playing = !playing;
                lastTime = EditorApplication.timeSinceStartup;
            }
            if (GUILayout.Button("Início", GUILayout.Width(52)))
            {
                playing = false;
                cursor = 0f;
            }
            playback = GUILayout.HorizontalSlider(playback, 0.1f, 2f, GUILayout.Width(68));
            GUILayout.Label($"{playback:F1}×", GUILayout.Width(42));
            bool show = GUILayout.Toggle(compare, "Comparar com controle clássico");
            if (show != compare)
            {
                compare = show;
                Refresh();
            }
        }

        cursor = EditorGUILayout.Slider("Tempo (s)", cursor, 0f, scenario.duration);
        int index = Mathf.Clamp(Mathf.RoundToInt(cursor / frames[1].time), 0, frames.Length - 1);
        Sample sample = frames[index];

        GUILayout.Label($"{sample.state}    •    XZ {HorizontalSpeed(sample):F2} m/s    •    Y {sample.velocity.y:F2} m/s    •    Pico {peak:F2} m", EditorStyles.boldLabel);
        GUILayout.Label($"Giro {sample.angularSpeed:F1} °/s    •    Restam {sample.remainingAngle:F1}°    •    {(sample.reversing ? "Inversão" : "Curva normal")}");
        float h = Mathf.Max(380f, position.height - 158f);
        Plot("TRAJETÓRIA    X →   Z ↑    (m)     •     Alvo verde   /   Controle âmbar", 0, index, h * 0.46f);
        Plot("ALTURA    (m)", 1, index, h * 0.27f);
        Plot("VELOCIDADE HORIZONTAL    (m/s)", 2, index, h * 0.27f);
        GUILayout.Label("Ciano: simulação    •    Cinza: clássico    •    Âmbar: amostra atual", EditorStyles.miniLabel);
    }

    private static float HorizontalSpeed(Sample s) => new Vector2(s.velocity.x, s.velocity.z).magnitude;
    private static Vector2 Point(Sample s, int chart) => chart == 0 ? new Vector2(s.position.x, s.position.z)
        : new Vector2(s.time, chart == 1 ? s.position.y : HorizontalSpeed(s));

    private static void Arrow(Vector3 origin, Vector3 velocity, float scale, Color color)
    {
        Vector3 vector = new Vector3(velocity.x, -velocity.z, 0f) * scale;
        if (vector.sqrMagnitude < 1f)
            return;
        Vector3 tip = origin + vector;
        Vector3 back = Vector3.ClampMagnitude(vector, 6f);
        Vector3 wing = new Vector3(-back.y, back.x) * 0.6f;
        Handles.color = color;
        Handles.DrawAAPolyLine(2f, origin, tip, tip - back + wing, tip, tip - back - wing);
    }

    private sealed class Chart
    {
        public Rect area;
        public bool valid;
        public Vector2 min, range;
        public Vector3[] curve, reference;

        public void Prepare(Rect bounds, int index, Sample[] data, Sample[] comparison)
        {
            if (valid && area == bounds)
                return;
            area = bounds;
            min = Vector2.zero;
            Vector2 max = Vector2.zero;
            Include(data, index, ref max);
            if (comparison != null)
                Include(comparison, index, ref max);
            range = Vector2.Max(Vector2.one * 0.1f, max - min);
            if (index == 0)
            {
                float ratio = Mathf.Max(range.x / Mathf.Max(1f, area.width - 76f),
                    range.y / Mathf.Max(1f, area.height - 76f));
                Vector2 size = area.size * ratio;
                min -= (size - range) * 0.5f;
                range = size;
            }
            Project(data, index, ref curve);
            if (comparison != null)
                Project(comparison, index, ref reference);
            valid = true;
        }

        private void Include(Sample[] data, int index, ref Vector2 max)
        {
            foreach (var sample in data)
            {
                Vector2 point = Point(sample, index);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
        }

        private void Project(Sample[] data, int index, ref Vector3[] points)
        {
            if (points == null || points.Length != data.Length)
                points = new Vector3[data.Length];
            for (int i = 0; i < data.Length; ++i)
            {
                Vector2 point = Point(data[i], index) - min;
                points[i] = new Vector3(area.x + area.width * point.x / range.x, area.yMax - area.height * point.y / range.y);
            }
        }
    }

    private void Plot(string title, int chart, int index, float height)
    {
        Rect box = GUILayoutUtility.GetRect(100, height, GUILayout.ExpandWidth(true));
        if (Event.current.type != EventType.Repaint)
            return;

        EditorGUI.DrawRect(box, new Color(0.04f, 0.085f, 0.13f));
        Rect area = new Rect(box.x + 46, box.y + 27, box.width - 68, box.height - 45);
        Chart cache = charts[chart];
        cache.Prepare(area, chart, frames, baseline);
        Vector2 min = cache.min, range = cache.range;
        GUI.Label(new Rect(box.x + 10, box.y + 3, box.width - 16, 20), title, EditorStyles.whiteMiniLabel);
        for (int i = 0; i <= 4; ++i)
        {
            float u = i * 0.25f;
            float x = area.x + u * area.width;
            float y = area.yMax - u * area.height;
            Color grid = new Color(0.16f, 0.24f, 0.31f);
            EditorGUI.DrawRect(new Rect(x, area.y, 1, area.height), grid);
            EditorGUI.DrawRect(new Rect(area.x, y, area.width, 1), grid);
            if (i % 2 == 0)
            {
                GUI.Label(new Rect(box.x + 4, y - 9, 40, 18), (min.y + u * range.y).ToString("0.##"), EditorStyles.whiteMiniLabel);
                GUI.Label(new Rect(x - 12, area.yMax, 44, 18), (min.x + u * range.x).ToString("0.##"), EditorStyles.whiteMiniLabel);
            }
        }
        Handles.BeginGUI();
        Color previous = Handles.color;
        if (baseline != null)
        {
            Handles.color = Ghost;
            Handles.DrawAAPolyLine(4f, cache.reference);
        }
        Handles.color = Cyan;
        Handles.DrawAAPolyLine(2f, cache.curve);
        Vector3 marker = cache.curve[index];
        if (chart != 0)
            EditorGUI.DrawRect(new Rect(marker.x, area.y, 1f, area.height), Gold);
        if (chart == 0)
        {
            Sample sample = frames[index];
            float scale = 32f / Mathf.Max(0.01f, sample.target.magnitude, sample.voluntary.magnitude);
            Arrow(marker, sample.target, scale, Green);
            Arrow(marker, sample.voluntary, scale, Gold);
        }
        Handles.color = Gold;
        Handles.DrawSolidDisc(marker, Vector3.forward, 4.5f);
        Handles.color = previous;
        Handles.EndGUI();
    }
}
