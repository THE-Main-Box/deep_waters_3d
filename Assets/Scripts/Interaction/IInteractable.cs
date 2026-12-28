using UnityEngine;

/// <summary>Ação oferecida por um objeto do ambiente, independente do equipamento.</summary>
public interface IInteractable
{
    /// <summary>Descrição curta da operação, sem nome de tecla.</summary>
    string InteractionPrompt { get; }
    /// <summary>Consulta sem efeitos colaterais se a entidade pode interagir agora.</summary>
    bool CanInteract(GameObject actor);
    /// <summary>Realiza a interação para a entidade indicada.</summary>
    void Interact(GameObject actor);
}
