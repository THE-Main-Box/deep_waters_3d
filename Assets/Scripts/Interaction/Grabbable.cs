using UnityEngine;

/// <summary>Optional per-body permission. Attach to the Rigidbody owner.</summary>
[DisallowMultipleComponent]
public sealed class Grabbable : MonoBehaviour
{
    public bool allowGrab=true;
    internal PhysicsGrabComponent holder;
}
