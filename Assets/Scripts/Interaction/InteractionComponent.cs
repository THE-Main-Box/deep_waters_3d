using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Detecta a primeira superfície sólida e revalida a interação no instante do uso.</summary>
[DisallowMultipleComponent]
public sealed class InteractionComponent : MonoBehaviour
{
    [Tooltip("Distância máxima em metros."), Min(0)] public float InteractionRange = 3;
    [Tooltip("Camadas elegíveis como alvo. Camadas excluídas continuam bloqueando o raio.")]
    public LayerMask InteractionMask = ~0;
    [Tooltip("Posição e direção de visão. Sem referência usa o próprio transform.")]
    public Transform InteractionOrigin;
    [Tooltip("Ignorar colliders deste objeto e de seus filhos.")] public bool IgnoreSelf = true;
    [Tooltip("Consultas por segundo para o prompt. Zero desliga a detecção periódica."), Range(0, 60)]
    public float ChecksPerSecond = 10;

    private readonly RaycastHit[] hits = new RaycastHit[32];
    private float nextCheck;
    private IInteractable target;

    /// <summary>Último alvo elegível encontrado. O uso sempre refaz a consulta.</summary>
    public IInteractable CurrentTarget => target is Behaviour b && b && b.isActiveAndEnabled ? target : null;
    /// <summary>Texto do alvo válido ou null.</summary>
    public string InteractionPrompt => CurrentTarget?.InteractionPrompt;

    private void OnEnable() => nextCheck = 0;
    private void OnDisable() => target = null;

    private void Update()
    {
        if (ChecksPerSecond <= 0) { target = null; return; }
        if (Time.time >= nextCheck) DetectTarget();
    }

    /// <summary>Atualiza o alvo sem interagir. Excesso de impactos bloqueia por segurança.</summary>
    public IInteractable DetectTarget()
    {
        target = null;
        if (!isActiveAndEnabled || InteractionRange <= 0) return null;
        if (ChecksPerSecond > 0) nextCheck = Time.time + 1f / ChecksPerSecond;
        var origin = InteractionOrigin ? InteractionOrigin : transform;
        // A máscara de alvos só é aplicada após encontrar o obstáculo mais próximo.
        int count = gameObject.scene.GetPhysicsScene().Raycast(origin.position, origin.forward,
            hits, InteractionRange, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        if (count == hits.Length) return null;
        Collider nearest = null;
        float distance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].distance >= distance) continue;
            var collider = hits[i].collider;
            if (IgnoreSelf && collider.transform.IsChildOf(transform)) continue;
            nearest = collider;
            distance = hits[i].distance;
        }
        if (!nearest || (InteractionMask.value & (1 << nearest.gameObject.layer)) == 0) return null;

        var candidate = nearest.GetComponentInParent<IInteractable>();
        if (candidate is Behaviour behaviour && behaviour.isActiveAndEnabled && candidate.CanInteract(gameObject))
            target = candidate;
        return CurrentTarget;
    }

    /// <summary>Executa a ação do alvo atual apenas se a nova consulta autorizar.</summary>
    /// <returns>True quando um objeto recebeu a interação.</returns>
    public bool TryInteract()
    {
        var current = DetectTarget();
        if (current == null) return false;
        current.Interact(gameObject);
        target = null;
        nextCheck = 0;
        return true;
    }
}
