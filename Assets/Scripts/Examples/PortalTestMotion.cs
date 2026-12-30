using UnityEngine;

/// <summary>Slow kinematic reference for PortalTest only.</summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class PortalTestMotion : MonoBehaviour
{
    Rigidbody body;
    Vector3 start;
    void Awake() { body=GetComponent<Rigidbody>();start=body.position; }
    void FixedUpdate()=>body.MovePosition(start+Vector3.right*Mathf.Sin(Time.fixedTime));
}
