using System;
using UnityEngine;

/// <summary>Slots de instâncias. Somente o holder executa o ciclo de uso do slot selecionado.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(ItemHolderComponent))]
[DefaultExecutionOrder(10)]
public sealed class InventoryComponent : MonoBehaviour
{
    [SerializeField, Tooltip("Instâncias da cena ou prefabs de item. Cada prefab é instanciado uma vez como filho.")]
    private ItemComponent[] slots = new ItemComponent[5];
    [SerializeField, Min(1), Tooltip("Número do slot selecionado ao iniciar, começando em 1.")]
    private int initialSlot = 1;

    private ItemHolderComponent holder;
    private bool started;

    /// <summary>Quantidade de posições, incluindo vazias.</summary>
    public int Count => slots.Length;
    /// <summary>Índice selecionado a partir de zero, ou -1 sem seleção.</summary>
    public int SelectedIndex { get; private set; } = -1;
    /// <summary>Notifica a seleção ou alteração de conteúdo.</summary>
    public event Action Changed;

    private void OnValidate()
    {
        if (slots.Length == 0) slots = new ItemComponent[1];
        initialSlot = Mathf.Clamp(initialSlot, 1, Count);
    }

    private void Awake()
    {
        for (int i = 0; i < Count; i++)
        {
            var item = slots[i];
            if (!item) continue;
            if (!item.gameObject.scene.IsValid())
                slots[i] = Instantiate(item, transform, false);
            else if (Array.IndexOf(slots, item) != i)
            {
                Debug.LogWarning($"Slot {i + 1} duplicado. Use uma instância por posição.", this);
                slots[i] = null;
            }
        }
    }

    private void Start()
    {
        started = true;
        if (SelectedIndex < 0) SelectSlot(initialSlot - 1);
    }

    private void OnEnable()
    {
        if (started && SelectedIndex >= 0) SelectSlot(SelectedIndex);
    }

    private void OnDisable()
    {
        if (holder && holder.CurrentItem == GetItem(SelectedIndex)) holder.UnequipItem();
    }

    /// <summary>Retorna o item da posição ou null para posição vazia ou inexistente.</summary>
    public ItemComponent GetItem(int index) => index >= 0 && index < Count ? slots[index] : null;

    /// <summary>Seleciona pelo índice a partir de zero. Uma posição vazia libera as mãos.</summary>
    public bool SelectSlot(int index)
    {
        if (!isActiveAndEnabled || index < 0 || index >= Count) return false;
        if (!holder) holder = GetComponent<ItemHolderComponent>();
        if (!holder.isActiveAndEnabled) return false;
        var next = slots[index];
        if (next != holder.CurrentItem && !holder.EquipItem(next)) return false;
        if (SelectedIndex == index) return true;
        SelectedIndex = index;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Repete o comando no slot ativo para liberar as mãos sem mover o item.</summary>
    public bool ToggleSlot(int index)
    {
        if (index < 0 || index >= Count || !isActiveAndEnabled) return false;
        if (SelectedIndex != index) return SelectSlot(index);
        if (!holder) holder = GetComponent<ItemHolderComponent>();
        if (holder.HasItem && !holder.EquipItem(null)) return false;
        SelectedIndex = -1;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Troca duas posições mantendo selecionado o mesmo número. Recusa trocas inválidas.</summary>
    public bool SwapSlots(int a, int b)
    {
        if (!isActiveAndEnabled || a < 0 || b < 0 || a >= Count || b >= Count || a == b) return false;
        (slots[a], slots[b]) = (slots[b], slots[a]);
        if ((a == SelectedIndex || b == SelectedIndex) && !SelectSlot(SelectedIndex))
        {
            (slots[a], slots[b]) = (slots[b], slots[a]);
            return false;
        }
        Changed?.Invoke();
        return true;
    }
}
