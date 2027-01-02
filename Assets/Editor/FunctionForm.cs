using UnityEngine;

// A visible serialization root for settings nested under the hidden node occupancy lists.
internal sealed class FunctionForm : ScriptableObject
{
    [SerializeReference] public DeviceSettings settings;

    public static FunctionForm For(DeviceSettings value)
    {
        var form=CreateInstance<FunctionForm>();
        form.hideFlags=HideFlags.HideInHierarchy|HideFlags.DontSave;
        form.settings=value;
        return form;
    }
}
