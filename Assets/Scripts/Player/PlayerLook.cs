using UnityEngine;

[RequireComponent(typeof(PlayerInputReader))]
public class PlayerLook : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;

    [SerializeField] private float sensitivity = 0.1f;
    [SerializeField] private float pitchLimit = 89f;

    private PlayerInputReader input;

    [SerializeField, Min(0), Tooltip("Seconds to level the view after a tilted portal. Zero levels immediately.")]
    private float portalLevelTime = .3f;
    private Quaternion viewCorrection = Quaternion.identity;
    private float levelRemaining;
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

    /// <summary>Map the view direction while keeping the CharacterController upright.</summary>
    public void TransformView(Quaternion rotation)
    {
        Quaternion mapped=rotation*cameraTransform.rotation;
        var forward=mapped*Vector3.forward;
        if(forward.x*forward.x+forward.z*forward.z>.000001f)
            yaw=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;
        else
        {
            var right=mapped*Vector3.right;
            yaw=Mathf.Atan2(-right.z,right.x)*Mathf.Rad2Deg;
        }
        pitch=Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(forward.y,-1,1))*Mathf.Rad2Deg,-pitchLimit,pitchLimit);
        transform.rotation=Quaternion.Euler(0,yaw,0);
        var upright=Quaternion.Euler(pitch,0,0);
        viewCorrection=Quaternion.Inverse(transform.rotation*upright)*mapped;
        levelRemaining=portalLevelTime;
        cameraTransform.localRotation=levelRemaining>0 ? upright*viewCorrection : upright;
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

        var local=Quaternion.Euler(pitch,0,0);
        if(levelRemaining>0 && portalLevelTime>0)
        {
            levelRemaining=Mathf.Max(0,levelRemaining-Time.deltaTime);
            local*=Quaternion.Slerp(Quaternion.identity,viewCorrection,Mathf.SmoothStep(0,1,levelRemaining/portalLevelTime));
        }
        cameraTransform.localRotation=local;
    }
}