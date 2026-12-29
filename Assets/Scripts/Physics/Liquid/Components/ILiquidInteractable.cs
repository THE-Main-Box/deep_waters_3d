using UnityEngine;

/// <summary>Contrato de contato e aplicação de forças, com posições em coordenadas mundiais.</summary>
public interface ILiquidInteractable
{
    bool CanInteract { get; }
    float EffectiveMass { get; }
    Vector3 CenterOfMass { get; }
    Vector3 Velocity { get; }
    void RegisterRegion(LiquidRegion region);
    void RemoveRegion(LiquidRegion region);
    event System.Action EnteredLiquid;
    event System.Action ExitedLiquid;
    event System.Action UpdatedInLiquid;
    /// <summary>Força em newtons aplicada no ponto mundial indicado.</summary>
    void ApplyForceAtPoint(Vector3 force, Vector3 point);
}
