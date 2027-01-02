using System;
using System.Collections.Generic;
using UnityEngine;

[Flags]
public enum Ports { None=0, North=1, East=2, South=4, West=8, All=15 }
public enum Side { Interior, Exterior, Both }

/// <summary>Shared catalog. IDs are stable within each list.</summary>
[CreateAssetMenu(menuName="Construction/Model Set")]
public sealed class ModelSet : ScriptableObject
{
    [Serializable]
    public class Model
    {
        public string id, displayName;
        [Tooltip("Optional replacement. Use a local origin at the anchor cell center.")]
        public GameObject prefab;
        public Material material;
        public override string ToString() => string.IsNullOrEmpty(displayName) ? id : displayName;
    }

    [Serializable]
    public sealed class PartType : Model
    {
        [Tooltip("Occupied cells relative to the anchor. Include (0,0,0).")]
        public List<Vector3Int> footprint = new(){Vector3Int.zero};
        [Tooltip("Local horizontal ports, rotated with the part.")]
        public Ports ports = Ports.All;
        public bool allowVertical = true;
        public bool openByDefault = true;
        [Tooltip("Replaces the procedural interior. The inherited prefab replaces the exterior.")]
        public GameObject interiorPrefab;
        public Material interiorMaterial;

        [Header("Physics per part")]
        [Tooltip("Total mass of this part in kg, including all occupied cells."),Min(0)]
        public float mass=43200;
        [Tooltip("Total displaced volume in m³. A 4 × 3 × 4 room displaces 48 m³."),Min(0)]
        public float volume=48;
        [Tooltip("Local offset in metres from the center of the occupied cells.")]
        public Vector3 centerOfMass=new(0,-.5f,0);
        public bool contributesToMass=true;
        public bool contributesToVolume=true;
    }

    [Serializable]
    public sealed class PropType : Model
    {
        [Tooltip("One physical instance. Choose a single side for loose cargo.")]
        public bool physical;
        [SerializeReference,HideInInspector] public List<DeviceSettings> functions=new();
        public bool grabbable=true;
        [Min(.01f)] public float mass=10;
        [Min(0)] public float volume=.012f;
        public PrimitiveType primitive = PrimitiveType.Cube;
        [Tooltip("Size of the fallback primitive in metres.")]
        public Vector3 size = Vector3.one;
    }

    public List<PartType> parts = new();
    public List<PropType> props = new();
    public PartType Part(string id) => Find(parts,id);
    public PropType Prop(string id) => Find(props,id) ?? Find(Devices,id);
    public static readonly List<PropType> Devices=new()
    {
        Mount(DeviceKind.Thruster,new(.6f,.6f,1)),
        Mount(DeviceKind.Camera,new(.22f,.16f,.25f)),
        Mount(DeviceKind.CameraMonitor,new(1.28f,.72f,.08f)),
        Mount(DeviceKind.Sonar,new(.4f,.4f,.4f)),
        Mount(DeviceKind.SonarMonitor,new(.85f,.85f,.08f)),
        Mount(DeviceKind.CommandConsole,new(1.2f,.85f,.55f)),
        Mount(DeviceKind.CommandInput,new(.08f,.08f,.04f)),
        Mount(DeviceKind.Button,new(.14f,.14f,.08f)),
        Mount(DeviceKind.BinaryLever,new(.15f,.25f,.08f)),
        Mount(DeviceKind.AnalogLever,new(.15f,.25f,.08f)),
        Mount(DeviceKind.Indicator,new(.32f,.09f,.06f)),
        Mount(DeviceKind.Ballast,new(.8f,.5f,.8f)),
        Mount(DeviceKind.Door,new(1,2,.1f))
    };
    static PropType Mount(DeviceKind k,Vector3 size)=>new(){id="device/"+k,displayName=k.ToString(),size=size};

    static T Find<T>(List<T> entries,string id) where T:Model
    {
        foreach(var entry in entries) if(entry.id==id) return entry;
        return null;
    }
}
