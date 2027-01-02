using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Expõe somente leituras e bordas das Actions da instância local de PlayerControls.</summary>
public class PlayerInputReader : MonoBehaviour
{
    private PlayerControls controls;

    /// <summary>Movimento local, incluindo o comando vertical.</summary>
    public Vector3 Move => controls.Player.Move.ReadValue<Vector3>();
    /// <summary>Deslocamento de visão.</summary>
    public bool Observing=>AtConsole && controls.Structure.Observe.IsPressed();
    public Vector2 Look => AtConsole ? (Observing?controls.Structure.Look.ReadValue<Vector2>():Vector2.zero) : PointerCaptured || RotatingGrip ? Vector2.zero : controls.Player.Look.ReadValue<Vector2>();

    /// <summary>Suspende a leitura de visão enquanto o cursor opera a interface.</summary>
    public bool PointerCaptured { get; set; }
    /// <summary>Posição do ponteiro em pixels de tela.</summary>
    public Vector2 InventoryPointer => controls.Player.InventoryPointer.ReadValue<Vector2>();
    /// <summary>Bindings associados às posições do inventário, em ordem.</summary>
    public InputAction SlotAction => controls.Player.SelectSlot;
    /// <summary>Action que libera o cursor para organizar itens.</summary>
    public InputAction InventoryAction => controls.Player.ToggleInventory;
    /// <summary>Índice solicitado pelo binding acionado.</summary>
    public event Action<int> SlotPressed;
    /// <summary>Pedido para alternar a edição do inventário.</summary>
    public event Action InventoryPressed;

    /// <summary>Action de interação para consulta dos bindings.</summary>
    public InputAction InteractAction => controls.Player.Interact;
    /// <summary>Action primária para consulta dos bindings.</summary>
    public InputAction PrimaryAction => controls.Player.PrimaryUse;
    /// <summary>Action secundária para consulta dos bindings.</summary>
    public InputAction SecondaryAction => controls.Player.SecondaryUse;
    /// <summary>Asset da instância local para overrides e rebinds nativos do Input System.</summary>
    public InputActionAsset Actions => controls.asset;
    /// <summary>Modificador genérico da ação de item.</summary>
    public InputAction ItemModifierAction => controls.Player.ItemModifier;
    /// <summary>Estado do modificador no momento da consulta.</summary>
    public bool SprintHeld => controls.Player.Sprint.IsPressed();
    public bool ItemModifierHeld => ItemModifierAction.IsPressed();
    /// <summary>Comando primário atualmente pressionado.</summary>
    public bool PrimaryHeld => PrimaryAction.IsPressed();
    /// <summary>Comando secundário atualmente pressionado.</summary>
    public bool SecondaryHeld => SecondaryAction.IsPressed();

    /// <summary>Borda de interação.</summary>
    public event Action InteractPressed;
    /// <summary>Início do uso primário.</summary>
    public event Action PrimaryPressed;
    /// <summary>Fim ou cancelamento do uso primário.</summary>
    public event Action PrimaryReleased;
    /// <summary>Início do uso secundário.</summary>
    public event Action SecondaryPressed;
    /// <summary>Fim ou cancelamento do uso secundário.</summary>
    public event Action SecondaryReleased;

    public InputAction GrabAction=>controls.Player.Grab;
    public InputAction DistanceAction=>controls.Player.GrabDistance;
    public bool RotatingGrip {get;internal set;}
    public Vector2 PointerDelta=>PointerCaptured?Vector2.zero:controls.Player.Look.ReadValue<Vector2>();

    private void Awake()
    {
        controls = new PlayerControls();
        // Esta instância é privada e tem o mesmo ciclo de vida do leitor.
        InventoryAction.performed += _ => InventoryPressed?.Invoke();
        SlotAction.performed += context =>
        {
            if (context.ReadValueAsButton())
                SlotPressed?.Invoke(context.action.GetBindingIndexForControl(context.control));
        };
        InteractAction.performed += _ => InteractPressed?.Invoke();
        PrimaryAction.performed += _ => PrimaryPressed?.Invoke();
        PrimaryAction.canceled += _ => PrimaryReleased?.Invoke();
        SecondaryAction.performed += _ => SecondaryPressed?.Invoke();
        SecondaryAction.canceled += _ => SecondaryReleased?.Invoke();
    }

    public bool IsLocal=>!TryGetComponent<PlayerIdentity>(out var identity) || identity.IsLocal;
    private void OnEnable()
    {
        if(IsLocal) controls.Player.Enable();
    }
    public bool AtConsole {get;private set;}
    /// <summary>Switch maps for this player only. Cancels held item commands.</summary>
    public void ControlStructure(bool start)
    {
        if(!IsLocal) return;
        AtConsole=start;
        if(start) {controls.Player.Disable();controls.Structure.Enable();}
        else {controls.Structure.Disable();if(isActiveAndEnabled) controls.Player.Enable();}
    }
    private void OnDisable()
    {
        AtConsole=false;
        controls.Disable();
    }
    private void OnDestroy() => controls.Dispose();
}
