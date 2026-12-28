using UnityEngine;

/// <summary>Instância de item. Derive desta classe e implemente IUsableItem para oferecer ações.</summary>
public class ItemComponent : MonoBehaviour
{
    [SerializeField, Tooltip("Definição compartilhada deste tipo de item.")] private ItemData data;

    /// <summary>Definição do tipo, independente do equipamento atual.</summary>
    public ItemData Data => data;
    /// <summary>Entidade que equipou a instância ou null se estiver livre.</summary>
    public ItemHolderComponent Holder { get; internal set; }

    /// <summary>Encerra o uso ao desativar ou destruir a instância.</summary>
    protected virtual void OnDisable()
    {
        if (Holder) Holder.UnequipItem();
    }
}
