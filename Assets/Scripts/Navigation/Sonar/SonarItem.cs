using UnityEngine;

/// <summary>O sonar portátil possui emissor, mapa e apresentação no próprio objeto.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(SonarHUD))]
public sealed class SonarItem : ItemComponent, IUsableItem, IModifiedPrimary
{
    private SonarComponent sonar;
    private SonarRenderer display;
    private SonarHUD hud;
    private Transform configuredRoot;

    /// <summary>Descrição da emissão manual.</summary>
    public string PrimaryDescription => "Ping";
    /// <summary>Variante de emissão usada pelo modificador genérico.</summary>
    public string ModifiedPrimaryDescription => "Ping direcional";
    /// <summary>Descrição da próxima alternância de visualização.</summary>
    public string SecondaryDescription => hud && hud.Expanded ? "Collapse View" : "Expand View";

    private void Awake()
    {
        sonar = GetComponent<SonarComponent>();
        display = GetComponent<SonarRenderer>();
        hud = GetComponent<SonarHUD>();
        configuredRoot = sonar.SelfRoot;
        if (TryGetComponent<SonarTestControls>(out var shortcuts)) shortcuts.enabled = false;
        SetPowered(false);
    }

    private void SetPowered(bool equipped)
    {
        sonar.enabled = equipped;
        display.enabled = equipped;
        bool present=equipped && (!Holder || !Holder.TryGetComponent<PlayerIdentity>(out var owner) || owner.IsLocal);
        hud.Visible = present;
        hud.enabled = present;
    }

    /// <summary>Ativa a instância armazenada e ignora os colliders do portador.</summary>
    public void OnEquip(ItemHolderComponent holder)
    {
        sonar.SelfRoot = configuredRoot ? configuredRoot : holder.transform;
        SetPowered(true);
    }

    /// <summary>Interrompe a emissão, inclusive automática, e suspende a renderização.</summary>
    public void OnUnequip()
    {
        sonar.CancelPing();
        sonar.SelfRoot = configuredRoot;
        SetPowered(false);
    }

    /// <summary>Solicita uma emissão instantânea.</summary>
    public void OnPrimaryPressed()
    {
        if (Holder && Holder.PrimaryModified) sonar.PingDirectional();
        else sonar.Ping();
    }
    /// <summary>Soltar não cancela uma emissão.</summary>
    public void OnPrimaryReleased() { }
    /// <summary>Alterna a visualização da mesma memória espacial.</summary>
    public void OnSecondaryPressed() => hud.ToggleExpanded();
    /// <summary>Soltar mantém o modo selecionado.</summary>
    public void OnSecondaryReleased() { }
}
