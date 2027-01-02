using UnityEngine;

/// <summary>Only aperture guards and gate panels share this material. Floors keep their grip.</summary>
internal static class PassageContact
{
    static PhysicsMaterial material;
    internal static void Apply(Collider collider)
    {
        if(!material)
            material=new PhysicsMaterial("Passage • slide")
            {
                hideFlags=HideFlags.HideAndDontSave,
                staticFriction=0,dynamicFriction=0,bounciness=0,
                frictionCombine=PhysicsMaterialCombine.Minimum,
                bounceCombine=PhysicsMaterialCombine.Minimum
            };
        collider.sharedMaterial=material;
    }
}
