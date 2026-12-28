using UnityEngine;

/// <summary>Dados compartilhados do tipo de item. Nunca guarda estado de utilização.</summary>
[CreateAssetMenu(menuName = "Deep Waters/Item Data", fileName = "ItemData")]
public sealed class ItemData : ScriptableObject
{
    /// <summary>Identificador estável escolhido para o tipo.</summary>
    [Tooltip("Identificador único do tipo, por exemplo portable-sonar.")] public string Id;
    /// <summary>Nome de apresentação.</summary>
    [Tooltip("Nome exibido no HUD.")] public string ItemName;
    /// <summary>Descrição compartilhada pelas instâncias.</summary>
    [Tooltip("Descrição do tipo de item."), TextArea] public string Description;
    /// <summary>Sprite opcional da interface.</summary>
    [Tooltip("Ícone opcional.")] public Sprite Icon;
}
