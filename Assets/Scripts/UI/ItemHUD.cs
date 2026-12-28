using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>HUD temporário do equipamento. Consulta as legendas do item e os bindings ativos.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayerInputReader), typeof(ItemHolderComponent))]
public sealed class ItemHUD : MonoBehaviour
{
    private ItemHolderComponent holder;
    private PlayerInputReader input;
    private string primary, secondary, primaryLine, secondaryLine;
    private bool dirty;

    /// <summary>Legenda primária formatada para o binding ativo.</summary>
    public string PrimaryLabel => holder && holder.HasItem ? primaryLine : "";
    /// <summary>Legenda secundária formatada para o estado atual.</summary>
    public string SecondaryLabel => holder && holder.HasItem ? secondaryLine : "";

    private void Awake()
    {
        holder = GetComponent<ItemHolderComponent>();
        input = GetComponent<PlayerInputReader>();
    }

    private void OnEnable()
    {
        dirty = true;
        holder.ItemChanged += OnItemChanged;
        InputSystem.onActionChange += OnActionChange;
    }

    private void OnDisable()
    {
        holder.ItemChanged -= OnItemChanged;
        InputSystem.onActionChange -= OnActionChange;
    }

    private void OnItemChanged(ItemComponent item) => dirty = true;
    private void OnActionChange(object source, InputActionChange change)
    {
        if (change == InputActionChange.BoundControlsChanged) dirty = true;
    }

    private void LateUpdate()
    {
        if (!holder.HasItem) return;
        var usable = holder.CurrentItem as IUsableItem;
        var first = usable?.PrimaryDescription;
        var second = usable?.SecondaryDescription;
        if (!dirty && primary == first && secondary == second) return;
        dirty = false;
        primary = first;
        secondary = second;
        primaryLine = BindingLabel.Format(input.PrimaryAction, first);
        secondaryLine = BindingLabel.Format(input.SecondaryAction, second);
    }

    internal static void DrawIcon(Sprite icon, Rect rect)
    {
        var uv = icon.rect;
        var texture = icon.texture;
        uv.x /= texture.width;
        uv.y /= texture.height;
        uv.width /= texture.width;
        uv.height /= texture.height;
        GUI.DrawTextureWithTexCoords(rect, texture, uv);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !holder.HasItem) return;
        var item = holder.CurrentItem;
        var data = item.Data;
        var icon = data ? data.Icon : null;
        float w = Mathf.Min(380, Screen.width - 16);
        float x = Screen.width - w - 8, y = 12;
        GUI.Box(new Rect(x, y, w, 88), GUIContent.none);
        if (icon)
        {
            DrawIcon(icon, new Rect(x + 10, y + 16, 56, 56));
            x += 64;
            w -= 64;
        }
        GUI.Label(new Rect(x + 10, y + 7, w - 16, 22), data ? data.ItemName : item.name);
        GUI.Label(new Rect(x + 10, y + 32, w - 16, 22), primaryLine);
        GUI.Label(new Rect(x + 10, y + 55, w - 16, 22), secondaryLine);
    }
}

internal static class BindingLabel
{
    internal static string Format(InputAction action, string description)
    {
        if (string.IsNullOrEmpty(description)) return "";
        string binding = action.GetBindingDisplayString(InputBinding.DisplayStringOptions.DontUseShortDisplayNames |
            InputBinding.DisplayStringOptions.DontOmitDevice);
        return string.IsNullOrEmpty(binding) ? description : $"{binding} — {description}";
    }
}
