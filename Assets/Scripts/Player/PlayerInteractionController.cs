using UnityEngine;

/// <summary>Conecta a Action Interact à consulta de interação independente de itens.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayerInputReader), typeof(InteractionComponent))]
public sealed class PlayerInteractionController : MonoBehaviour
{
    private PlayerInputReader input;
    private InteractionComponent interaction;

    private void Awake()
    {
        input = GetComponent<PlayerInputReader>();
        interaction = GetComponent<InteractionComponent>();
    }

    private void OnEnable() => input.InteractPressed += Interact;
    private void OnDisable() => input.InteractPressed -= Interact;
    private void Interact() => interaction.TryInteract();
}
