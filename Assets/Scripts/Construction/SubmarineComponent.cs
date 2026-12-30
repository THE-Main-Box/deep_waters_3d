using UnityEngine;
using Node=InternalExternalStructureBlueprint.Node;

/// <summary>Aggregates part data once per exterior build. Liquid forces remain in the existing solver.</summary>
[DisallowMultipleComponent,RequireComponent(typeof(StructureComponent))]
public sealed class SubmarineComponent : MonoBehaviour
{
    [Tooltip("Generate a physical hull for each non-empty node when starting the scene.")]
    public bool enablePhysics=true;
    [Tooltip("Keep generated hulls stationary for docked tests.")] public bool anchored;

    public StructureComponent Structure => GetComponent<StructureComponent>();
    public System.Collections.Generic.IReadOnlyList<Node> Nodes =>
        Structure.Instance ? Structure.Instance.Nodes : null;

    void OnEnable()
    {
        Structure.NodeBuilt+=Configure;
        if(Nodes!=null)
            foreach(var node in Nodes)
            {
                Configure(node,Side.Interior,Structure.InteriorNode(node));
                Configure(node,Side.Exterior,Structure.ExteriorNode(node));
            }
    }

    void OnDisable()=>Structure.NodeBuilt-=Configure;

    void Configure(Node node,Side side,Transform root)
    {
        if(!enablePhysics || !root) return;
        if(side==Side.Interior)
        {
            // Unassigned origins default to the same transform. Keep static walls out of the hull.
            var exterior=Structure.exteriorOrigin ? Structure.exteriorOrigin : transform;
            var interior=Structure.interiorOrigin ? Structure.interiorOrigin : transform;
            if(interior.position==exterior.position)
                root.position=interior.TransformPoint(node.position)+Vector3.down*500;
            return;
        }

        var data=Structure.Instance;
        float mass=0,volume=0;
        Vector3 moment=Vector3.zero;
        foreach(var part in node.Parts)
        {
            var type=data.models.Part(part.type);
            if(type.contributesToVolume && float.IsFinite(type.volume)) volume+=Mathf.Max(0,type.volume);
            if(!type.contributesToMass || !float.IsFinite(type.mass) || type.mass<=0 || part.cells.Count==0) continue;
            Vector3 center=Vector3.zero;
            foreach(var cell in part.cells) center+=(Vector3)cell;
            center=Vector3.Scale(center/part.cells.Count,data.cellSize);
            center+=Quaternion.Euler(0,part.turns*90,0)*type.centerOfMass;
            moment+=center*type.mass;
            mass+=type.mass;
        }

        root.TryGetComponent<Rigidbody>(out var body);
        root.TryGetComponent<LiquidInteractionComponent>(out var liquid);
        if(!root.TryGetComponent<StructuralHull>(out var hull)) hull=root.gameObject.AddComponent<StructuralHull>();
        hull.dryMass=mass;
        if(mass<=0)
        {
            if(body) body.isKinematic=true;
            if(liquid) liquid.enabled=false;
            return;
        }
        if(!body) body=root.gameObject.AddComponent<Rigidbody>();
        body.isKinematic=anchored;
        if(!liquid) liquid=root.gameObject.AddComponent<LiquidInteractionComponent>();
        liquid.enabled=true;
        liquid.SetSelfMass(true);
        hull.Initialize(Structure.InteriorNode(node),mass,moment,liquid);
        if(node.pool is {enabled:true} pool) volume=Mathf.Max(0,volume-pool.floodedVolume);
        liquid.SetVolume(volume);

        liquid.SetDisplacementSource(Structure.Displacement(node));
        if(body.automaticInertiaTensor) body.ResetInertiaTensor();
        body.WakeUp();
    }
}
