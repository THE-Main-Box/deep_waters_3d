using UnityEngine;

[RequireComponent(typeof(PlayerInputReader))]
public class PlayerLook : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;

    [SerializeField] private float sensitivity = 0.1f;
    [SerializeField] private float pitchLimit = 89f;

    private PlayerInputReader input;

    private float yaw;
    private float pitch;

    private void Awake()
    {
        input = GetComponent<PlayerInputReader>();

        yaw = transform.eulerAngles.y;

        if (cameraTransform == null)
        {
            cameraTransform =
                GetComponentInChildren<Camera>().transform;
        }
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        Vector2 look = input.Look * sensitivity;

        // Horizontal rotation (Yaw)
        transform.Rotate(Vector3.up * look.x);

        yaw += look.x;
        // Vertical rotation (Pitch)
        pitch -= look.y;

        pitch = Mathf.Clamp(
            pitch,
            -pitchLimit,
            pitchLimit
        );

        cameraTransform.localRotation =
            Quaternion.Euler(pitch, 0f, 0f);
    }
}