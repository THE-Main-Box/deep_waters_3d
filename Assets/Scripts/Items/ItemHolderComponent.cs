using System;
using UnityEngine;

/// <summary>Gerencia uma instância equipada e garante que cada liberação volte ao item original.</summary>
[DisallowMultipleComponent]
public sealed class ItemHolderComponent : MonoBehaviour
{
    [SerializeField, Tooltip("Instância da cena equipada ao iniciar. Não use o asset ItemData.")]
    private ItemComponent initialItem;
    private bool primary, secondary, switching;

    /// <summary>Instância equipada, ou null.</summary>
    public ItemComponent CurrentItem { get; private set; }
    /// <summary>Indica se existe uma instância equipada.</summary>
    public bool HasItem => CurrentItem != null;
    /// <summary>Somente comandos iniciados pelo item equipado e ainda não liberados.</summary>
    public bool IsUsingItem => HasItem && (primary || secondary);
    /// <summary>Notifica a instância final depois de cada alteração. Null indica desequipamento.</summary>
    public event Action<ItemComponent> ItemChanged;

    private void Start()
    {
        if (!HasItem && initialItem) EquipItem(initialItem);
    }

    private void OnDisable() => UnequipItem();

    /// <summary>Equipa uma instância ativa e livre. Null remove o item atual.</summary>
    /// <returns>False se a troca for inválida, redundante ou outra troca estiver em curso.</returns>
    public bool EquipItem(ItemComponent item)
    {
        if (switching || CurrentItem == item) return false;
        if (item && (!isActiveAndEnabled || !item.isActiveAndEnabled || item.Holder)) return false;

        switching = true;
        try
        {
            if (CurrentItem)
            {
                PrimaryReleased();
                SecondaryReleased();
                (CurrentItem as IUsableItem)?.OnUnequip();
                CurrentItem.Holder = null;
            }
            CurrentItem = item;
            if (item)
            {
                item.Holder = this;
                (item as IUsableItem)?.OnEquip(this);
            }
        }
        finally { switching = false; }

        if (CurrentItem && (!CurrentItem.isActiveAndEnabled || !isActiveAndEnabled))
            UnequipItem();
        else
            ItemChanged?.Invoke(CurrentItem);
        return true;
    }

    /// <summary>Solta comandos e remove a instância sem destruí-la.</summary>
    public void UnequipItem() => EquipItem(null);

    /// <summary>Modificador capturado na pressão, válido até a liberação.</summary>
    public bool PrimaryModified { get; private set; }

    /// <summary>Inicia a ação primária se ainda não estiver ativa.</summary>
    public void PrimaryPressed() => PrimaryPressed(false);

    /// <summary>Inicia uma variante da ação sem conhecer o equipamento ou dispositivo.</summary>
    public void PrimaryPressed(bool modified)
    {
        if (switching || primary || CurrentItem is not IUsableItem item) return;
        PrimaryModified = modified;
        primary = true;
        item.OnPrimaryPressed();
    }

    /// <summary>Solta apenas uma ação primária iniciada nesta instância.</summary>
    public void PrimaryReleased()
    {
        if (!primary) return;
        primary = false;
        (CurrentItem as IUsableItem)?.OnPrimaryReleased();
        PrimaryModified = false;
    }

    /// <summary>Inicia a ação secundária se ainda não estiver ativa.</summary>
    public void SecondaryPressed()
    {
        if (switching || secondary || CurrentItem is not IUsableItem item) return;
        secondary = true;
        item.OnSecondaryPressed();
    }

    /// <summary>Solta apenas uma ação secundária iniciada nesta instância.</summary>
    public void SecondaryReleased()
    {
        if (!secondary) return;
        secondary = false;
        (CurrentItem as IUsableItem)?.OnSecondaryReleased();
    }
}
