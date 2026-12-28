using UnityEngine;
using UnityEngine.UI;

/// <summary>Cria um Canvas temporário sem câmera de cena e exibe uma vista por vez.</summary>
[RequireComponent(typeof(SonarRenderer)), DisallowMultipleComponent]
public sealed class SonarHUD : MonoBehaviour
{
    [Header("Mapa compacto")]
    [Tooltip("Lado do mapa compacto em pixels."), Min(96)] public float Size = 256;
    [Tooltip("Margens esquerda e superior em pixels.")] public Vector2 ScreenPosition = new(20, 20);
    [Tooltip("Girar o mapa para manter a frente do emissor no topo. Desligado mantém +Z acima.")]
    public bool RelativeOrientation;
    [Header("Vista 3D")]
    [Tooltip("Inclinação e azimute fixos caso não exista câmera.")] public Vector2 ViewAngles = new(35, 35);
    [Tooltip("Câmera de referência. Vazio procura a câmera do portador.")]
    public Transform ViewReference;
    [Tooltip("Elevação adicional da órbita, em graus."), Range(0, 60)] public float OrbitPitch = 18;
    [Tooltip("Distância da câmera virtual em múltiplos do alcance."), Range(1.05f, 3)] public float OrbitDistance = 1.45f;
    [Tooltip("Campo de visão vertical em graus."), Range(35, 110)] public float FieldOfView = 76;
    private Transform observer;
    [Tooltip("Fração do menor lado da tela."), Range(0.3f, 1)] public float ExpandedSize = 0.8f;
    [Header("Exibição")]
    [Tooltip("Opacidade do HUD inteiro."), Range(0, 1)] public float Opacity = 0.95f;
    [Tooltip("Lado da textura, em pixels, independente dos raios."), Range(64, 1024)] public int RenderResolution = 256;
    [Tooltip("Mostrar o sonar.")] public bool Visible = true;
    [Tooltip("Trocar o mapa XZ pela projeção 3D.")] public bool Expanded;

    private SonarComponent sonar;
    private SonarRenderer display;
    private Canvas canvas;
    private CanvasGroup group;
    private RawImage map;
    private Text label;
    private float nextRefresh;
    private int lastPercent = -1, lastRange;
    private bool lastActive;

    private void OnEnable()
    {
        sonar = GetComponent<SonarComponent>();
        display = GetComponent<SonarRenderer>();
        var owner = sonar.SelfRoot ? sonar.SelfRoot : transform.root;
        var camera = owner.GetComponentInChildren<Camera>();
        observer = camera ? camera.transform : null;
        var root = new GameObject("Sonar HUD", typeof(Canvas), typeof(CanvasGroup)) { hideFlags = HideFlags.DontSave };
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        group = root.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        map = new GameObject("Ecos", typeof(RawImage)).GetComponent<RawImage>();
        map.transform.SetParent(root.transform, false);
        map.raycastTarget = false;
        label = new GameObject("Estado", typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(map.transform, false);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 15;
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMaxSize = 15;
        label.resizeTextMinSize = 8;
        label.raycastTarget = false;
        var rect = label.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.right;
        rect.pivot = new Vector2(0.5f, 1);
        rect.sizeDelta = new Vector2(0, 24);
        rect.anchoredPosition = Vector2.zero;
        lastPercent = -1;
        nextRefresh = 0;
    }

    private void OnDisable()
    {
        if (!canvas) return;
        canvas.enabled = false;
        if (Application.isPlaying) Destroy(canvas.gameObject);
        else DestroyImmediate(canvas.gameObject);
    }

    /// <summary>Alterna a visibilidade sem interromper a aquisição.</summary>
    public void ToggleVisibility() => Visible = !Visible;
    /// <summary>Alterna entre mapa superior e vista 3D com a mesma memória.</summary>
    public void ToggleExpanded()
    {
        Expanded = !Expanded;
        nextRefresh = 0;
    }

    private void LateUpdate()
    {
        canvas.enabled = Visible && display.isActiveAndEnabled;
        if (!canvas.enabled || (!Expanded && Time.unscaledTime < nextRefresh)) return;
        nextRefresh = Time.unscaledTime + 0.05f;
        label.enabled = !Expanded;
        group.alpha = Mathf.Clamp01(Opacity);
        var rect = map.rectTransform;
        float side = Mathf.Max(1, Mathf.Min(Screen.width, Screen.height - 28));
        float size = Expanded ? side * ExpandedSize : Mathf.Clamp(Size, 1, side);
        rect.anchorMin = rect.anchorMax = rect.pivot = Expanded ? Vector2.one * 0.5f : Vector2.up;
        rect.sizeDelta = Vector2.one * size;
        rect.anchoredPosition = Expanded ? Vector2.down * 12 :
            new Vector2(Mathf.Clamp(ScreenPosition.x, 0, Screen.width - size),
                -Mathf.Clamp(ScreenPosition.y, 0, Mathf.Max(0, Screen.height - size - 24)));
        var angles = ViewAngles;
        var reference = ViewReference ? ViewReference : observer;
        if (Expanded && reference)
        {
            var euler = reference.eulerAngles;
            angles = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(0, euler.x) + OrbitPitch, -89, 89), euler.y);
        }
        map.texture = display.Render(RenderResolution, Expanded, RelativeOrientation, angles, OrbitDistance, FieldOfView);

        int progress = Mathf.RoundToInt(sonar.PingProgress * 100);
        int range = Mathf.RoundToInt(sonar.Data.Range * 10);
        if (lastPercent == progress && lastRange == range && lastActive == sonar.IsPinging) return;
        lastPercent = progress;
        lastRange = range;
        lastActive = sonar.IsPinging;
        string state = lastActive ? "PING" : progress == 100 ? "CONCLUÍDO" : "PRONTO";
        label.text = $"{range * 0.1f:0.#} m   {state}   {progress}%";
    }
}
