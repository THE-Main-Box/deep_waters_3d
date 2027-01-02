using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Prompt temporário independente do equipamento e do HUD do sonar.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayerInputReader), typeof(InteractionComponent))]
public sealed class InteractionHUD : MonoBehaviour
{
    private InteractionComponent interaction;
    private PlayerInputReader input;
    private string prompt, line;
    private bool dirty;

    /// <summary>Prompt com o binding atual ou texto vazio quando não há alvo.</summary>
    public string Label => line;

    private void Awake()
    {
        input = GetComponent<PlayerInputReader>();
        interaction = GetComponent<InteractionComponent>();
    }

    private void OnEnable()
    {
        dirty = true;
        InputSystem.onActionChange += OnActionChange;
    }

    private void OnDisable() => InputSystem.onActionChange -= OnActionChange;

    private void OnActionChange(object source, InputActionChange change)
    {
        if (change == InputActionChange.BoundControlsChanged) dirty = true;
    }

    private void LateUpdate()
    {
        var current = input.AtConsole ? null : interaction.InteractionPrompt;
        if (!dirty && current == prompt) return;
        dirty = false;
        prompt = current;
        line = BindingLabel.Format(input.InteractAction, prompt);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(line)) return;
        float width = Mathf.Min(Screen.width - 16, 400);
        GUI.Box(new Rect((Screen.width - width) * 0.5f, Screen.height * 0.6f, width, 32), line);
    }
}
