/// <summary>Contrato de uso para uma instância de ItemComponent. Não conhece dispositivos de entrada.</summary>
public interface IUsableItem
{
    /// <summary>Legenda atual da ação primária. Retorne uma string vazia para ocultar.</summary>
    string PrimaryDescription { get; }
    /// <summary>Legenda atual da ação secundária.</summary>
    string SecondaryDescription { get; }
    /// <summary>Inicia o uso pela entidade proprietária do holder.</summary>
    void OnEquip(ItemHolderComponent holder);
    /// <summary>Finaliza ativações persistentes após soltar os comandos ainda ativos.</summary>
    void OnUnequip();
    /// <summary>Inicia o comando primário uma vez por pressão.</summary>
    void OnPrimaryPressed();
    /// <summary>Finaliza o comando primário, inclusive durante a troca de item.</summary>
    void OnPrimaryReleased();
    /// <summary>Inicia o comando secundário uma vez por pressão.</summary>
    void OnSecondaryPressed();
    /// <summary>Finaliza o comando secundário, inclusive durante a troca de item.</summary>
    void OnSecondaryReleased();
}

/// <summary>Legenda opcional para itens com ação alternativa pelo modificador.</summary>
public interface IModifiedPrimary
{
    /// <summary>Nome da ação modificada sem teclas fixas.</summary>
    string ModifiedPrimaryDescription { get; }
}
