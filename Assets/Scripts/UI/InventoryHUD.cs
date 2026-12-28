using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Barra de slots. A seleção e o arraste usam o mesmo cálculo de posição do desenho.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(InventoryComponent), typeof(PlayerInputReader))]
public sealed class InventoryHUD : MonoBehaviour
{
    [SerializeField, Range(54, 160), Tooltip("Largura de cada slot em pixels.")] private float slotWidth = 100;
    [SerializeField, Min(0), Tooltip("Margem inferior em pixels.")] private float bottom = 18;
    [SerializeField, Tooltip("Manter a barra visível durante o uso dos itens.")] private bool alwaysShow = true;
    private InventoryComponent inventory;
    private PlayerInputReader input;
    private string[] bindings;
    private string hint;
    private bool dirty = true;
    internal int DraggedIndex = -1;

    private void Awake()
    {
        inventory = GetComponent<InventoryComponent>();
        input = GetComponent<PlayerInputReader>();
    }

    private void OnEnable()
    {
        dirty = true;
        InputSystem.onActionChange += OnBindingChange;
    }

    private void OnDisable() => InputSystem.onActionChange -= OnBindingChange;

    private void OnBindingChange(object source, InputActionChange change)
    {
        if (change == InputActionChange.BoundControlsChanged) dirty = true;
    }

    private void RefreshBindings()
    {
        dirty = false;
        bindings = new string[inventory.Count];
        for (int i = 0; i < inventory.Count; i++)
            bindings[i] = i < input.SlotAction.bindings.Count ?
                input.SlotAction.GetBindingDisplayString(i) : (i + 1).ToString();
        hint = input.InventoryAction.GetBindingDisplayString() + "  ·  Inventário";
    }

    private Rect Bounds(int index)
    {
        float available = Mathf.Max(1, Screen.width - 16);
        float step = Mathf.Min(slotWidth + 5, available / inventory.Count);
        float x = (Screen.width - step * inventory.Count) * 0.5f;
        float y = input.PointerCaptured ? Screen.height * 0.5f - 36 : Screen.height - bottom - 72;
        return new Rect(x + index * step + 2, y, Mathf.Max(1, step - 4), 72);
    }

    private Vector2 Pointer => new(input.InventoryPointer.x, Screen.height - input.InventoryPointer.y);

    /// <summary>Índice sob o ponteiro em coordenadas de tela. Fora da barra retorna -1.</summary>
    public int SlotAt(Vector2 screenPosition)
    {
        screenPosition.y = Screen.height - screenPosition.y;
        for (int i = 0; i < inventory.Count; i++)
            if (Bounds(i).Contains(screenPosition)) return i;
        return -1;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !inventory.isActiveAndEnabled ||
            (!alwaysShow && !input.PointerCaptured)) return;
        if (dirty || bindings?.Length != inventory.Count) RefreshBindings();
        var first = Bounds(0);
        GUI.Box(new Rect(Screen.width * 0.5f - 150, first.y - 30, 300, 26),
            input.PointerCaptured ? "Clique para equipar ou arraste para trocar" : hint);
        int hover = input.PointerCaptured ? SlotAt(input.InventoryPointer) : -1;
        for (int i = 0; i < inventory.Count; i++)
            DrawSlot(i, Bounds(i), hover == i);
        if (DraggedIndex >= 0 && inventory.GetItem(DraggedIndex))
        {
            var ghost = Bounds(DraggedIndex);
            ghost.center = Pointer + new Vector2(14, -18);
            DrawSlot(DraggedIndex, ghost, true);
        }
    }

    private void DrawSlot(int index, Rect rect, bool hover)
    {
        Color old = GUI.color;
        bool selected = inventory.SelectedIndex == index;
        GUI.color = hover ? new Color(1, 0.8f, 0.26f) : selected ? new Color(0.2f, 0.9f, 1) : Color.gray;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = new Color(0.04f, 0.09f, 0.14f, 0.96f);
        GUI.DrawTexture(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(rect.x + 6, rect.y + 3, rect.width - 8, 20), bindings[index]);
        var item = inventory.GetItem(index);
        if (!item) return;
        var data = item.Data;
        if (data && data.Icon)
            ItemHUD.DrawIcon(data.Icon, new Rect(rect.center.x - 15, rect.y + 14, 30, 30));
        GUI.Label(new Rect(rect.x + 5, rect.y + 45, rect.width - 10, 22), data ? data.ItemName : item.name);
    }
}
