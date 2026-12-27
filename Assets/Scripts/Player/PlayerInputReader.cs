using UnityEngine;

public class PlayerInputReader : MonoBehaviour
{

    private PlayerControls controls;

    public Vector3 Move =>
     controls.Player.Move.ReadValue<Vector3>();

    public Vector2 Look =>
     controls.Player.Look.ReadValue<Vector2>();

    private void Awake()
    {
        controls = new PlayerControls();
    }

    private void OnEnable()
    {
        controls.Player.Enable();
    }

    private void OnDisable()
    {
        controls.Player.Disable();
    }

    private void OnDestroy()
    {
        controls.Dispose();
    }
}
