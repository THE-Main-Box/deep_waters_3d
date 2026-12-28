using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>The preview components are the draft. Only touched paths are committed.</summary>
internal sealed class MovementLabDraft : System.IDisposable
{
    internal readonly MovementPreview Preview = new MovementPreview();
    internal MovementComponent Source { get; private set; }
    internal MovementComponent Motion => Preview.Motion;
    internal JumpComponent Jump => Preview.Jump;
    internal bool Modified => changes.Count > 0;
    private readonly HashSet<string> changes = new HashSet<string>();
    private readonly Dictionary<string, SerializedProperty> fields = new Dictionary<string, SerializedProperty>();
    private SerializedObject motion, jump;
    private JumpComponent originalJump;

    internal void Load(MovementComponent source)
    {
        ReleaseFields();
        Source = source;
        if (!source)
        {
            Preview.Dispose();
            return;
        }
        Preview.Load(source);
        motion = new SerializedObject(Motion);
        originalJump = source.GetComponent<JumpComponent>();
        if (Jump)
            jump = new SerializedObject(Jump);
    }

    // Both components use distinct names for all tuning fields.
    internal SerializedProperty Field(string name)
    {
        if (!fields.TryGetValue(name, out var property))
        {
            property = motion.FindProperty(name) ?? jump?.FindProperty(name);
            if (property == null)
                throw new System.ArgumentException(name);
            fields.Add(name, property);
        }
        return property;
    }

    internal void Edit(SerializedProperty property)
    {
        if (property.serializedObject.ApplyModifiedPropertiesWithoutUndo())
            changes.Add(property.propertyPath);
    }

    internal void Set(string name, float value)
    {
        var property = Field(name);
        property.floatValue = value;
        Edit(property);
    }

    internal void Apply()
    {
        if (!Modified)
            return;
        if (!Source || (jump != null && (!originalJump || !originalJump.enabled)))
            throw new System.InvalidOperationException("O alvo mudou. Use Revert para ler os componentes atuais.");

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Movement Lab • Apply");
        using var realMotion = new SerializedObject(Source);
        using var realJump = jump == null ? null : new SerializedObject(originalJump);
        foreach (string path in changes)
        {
            var value = Field(path);
            var target = value.serializedObject.targetObject == Motion ? realMotion : realJump;
            target.CopyFromSerializedPropertyIfDifferent(value);
        }
        // Unity's SerializedObject records Undo and prefab instance overrides.
        realMotion.ApplyModifiedProperties();
        realJump?.ApplyModifiedProperties();
        Undo.CollapseUndoOperations(group);
        if (EditorUtility.IsPersistent(Source))
            AssetDatabase.SaveAssetIfDirty(Source);
        Load(Source);
    }

    private void ReleaseFields()
    {
        foreach (var field in fields.Values)
            field.Dispose();
        fields.Clear();
        changes.Clear();
        motion?.Dispose();
        jump?.Dispose();
        motion = jump = null;
    }

    public void Dispose()
    {
        ReleaseFields();
        Preview.Dispose();
    }
}
