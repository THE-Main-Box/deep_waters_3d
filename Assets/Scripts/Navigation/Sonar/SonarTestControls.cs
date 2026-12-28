using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Atalhos opcionais para testar um emissor sem alterar Input Actions.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(SonarHUD))]
public sealed class SonarTestControls : MonoBehaviour
{
    [Tooltip("Emitir um ping.")] public Key PingKey = Key.P;
    [Tooltip("Mostrar ou ocultar o mapa.")] public Key VisibilityKey = Key.H;
    [Tooltip("Alternar a vista 3D.")] public Key ExpandKey = Key.M;

    private SonarComponent sonar;
    private SonarHUD hud;

    private void Awake()
    {
        sonar = GetComponent<SonarComponent>();
        hud = GetComponent<SonarHUD>();
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (PingKey != Key.None && keyboard[PingKey].wasPressedThisFrame) sonar.Ping();
        if (VisibilityKey != Key.None && keyboard[VisibilityKey].wasPressedThisFrame) hud.ToggleVisibility();
        if (ExpandKey != Key.None && keyboard[ExpandKey].wasPressedThisFrame) hud.ToggleExpanded();
    }
}
