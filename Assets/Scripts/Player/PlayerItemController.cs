using UnityEngine;

/// <summary>Direciona o input para o item equipado ou para a organização dos slots.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayerInputReader), typeof(ItemHolderComponent))]
public sealed class PlayerItemController : MonoBehaviour
{
    private PlayerInputReader input;
    private ItemHolderComponent holder;
    private InventoryComponent inventory;
    private InventoryHUD panel;
    private CursorLockMode savedLock;
    private bool savedVisible;
    private int dragging = -1;

    private void Awake()
    {
        input = GetComponent<PlayerInputReader>();
        holder = GetComponent<ItemHolderComponent>();
        inventory = GetComponent<InventoryComponent>();
        panel = GetComponent<InventoryHUD>();
    }

    private void OnEnable()
    {
        input.PrimaryPressed += PrimaryPressed;
        input.PrimaryReleased += holder.PrimaryReleased;
        input.SecondaryPressed += SecondaryPressed;
        input.SecondaryReleased += SecondaryReleased;
        input.InventoryPressed += ToggleInventory;
        input.SlotPressed += SelectSlot;
    }

    private void OnDisable()
    {
        input.PrimaryPressed -= PrimaryPressed;
        input.PrimaryReleased -= holder.PrimaryReleased;
        input.SecondaryPressed -= SecondaryPressed;
        input.SecondaryReleased -= SecondaryReleased;
        input.InventoryPressed -= ToggleInventory;
        input.SlotPressed -= SelectSlot;
        holder.PrimaryReleased();
        holder.SecondaryReleased();
        CloseInventory();
    }

    private void SelectSlot(int index)
    {
        if (inventory && dragging < 0) inventory.SelectSlot(index);
    }

    private void PrimaryPressed()
    {
        if (!input.PointerCaptured) holder.PrimaryPressed(input.ItemModifierHeld);
    }

    private void SecondaryPressed()
    {
        if (!input.PointerCaptured) holder.SecondaryPressed();
        else if (panel) panel.DraggedIndex = dragging = panel.SlotAt(input.InventoryPointer);
    }

    private void SecondaryReleased()
    {
        if (!input.PointerCaptured)
        {
            holder.SecondaryReleased();
            return;
        }
        if (dragging < 0 || !panel || !inventory) return;
        int destination = panel.SlotAt(input.InventoryPointer);
        if (destination == dragging) inventory.SelectSlot(destination);
        else if (destination >= 0 && inventory.GetItem(dragging)) inventory.SwapSlots(dragging, destination);
        panel.DraggedIndex = dragging = -1;
    }

    private void ToggleInventory()
    {
        if (input.PointerCaptured) { CloseInventory(); return; }
        if (!inventory || !inventory.isActiveAndEnabled || !panel || !panel.isActiveAndEnabled) return;
        holder.PrimaryReleased();
        holder.SecondaryReleased();
        savedLock = Cursor.lockState;
        savedVisible = Cursor.visible;
        input.PointerCaptured = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) CloseInventory();
    }

    private void CloseInventory()
    {
        if (!input.PointerCaptured) return;
        input.PointerCaptured = false;
        dragging = -1;
        if (panel) panel.DraggedIndex = -1;
        Cursor.lockState = savedLock;
        Cursor.visible = savedVisible;
    }
}
