using System;
using UnityEngine;

public enum PlayerControl { Local, External }

/// <summary>One identity per actor lifetime. Supply an existing key when restoring an actor.</summary>
[DisallowMultipleComponent]
public sealed class PlayerIdentity : MonoBehaviour
{
    public string Id {get;private set;}=Guid.NewGuid().ToString("N");
    public PlayerControl Control {get;private set;}
    public bool IsLocal=>Control==PlayerControl.Local;

    internal void Configure(string id,PlayerControl control)
    {
        if(!string.IsNullOrWhiteSpace(id)) Id=id;
        Control=control;
    }

    [Tooltip("Additional local presentation or input behaviours. Use references within this prefab only.")]
    public Behaviour[] localOnly=Array.Empty<Behaviour>();
}
