using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Atualiza o diagnóstico apenas com o painel aberto, sem repintar o Inspector a cada frame.</summary>
[CustomEditor(typeof(JumpComponent)), CanEditMultipleObjects]
public class JumpComponentEditor : Editor
{
    private static readonly List<PropertyInfo> Queries = new List<PropertyInfo>();
    private static readonly List<string> Labels = new List<string>();
    private string[] values;
    private bool showRuntime;
    private double nextSample;

    private static void PrepareLabels()
    {
        if (Queries.Count != 0)
            return;

        foreach (var property in typeof(JumpComponent).GetProperties(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
        {
            if (property.GetSetMethod() != null)
                continue;
            Queries.Add(property);
            Labels.Add(ObjectNames.NicifyVariableName(property.Name));
        }
    }

    public override bool RequiresConstantRepaint() =>
        showRuntime && Application.isPlaying && EditorApplication.timeSinceStartup >= nextSample;

    public override void OnInspectorGUI()
    {
        serializedObject.UpdateIfRequiredOrScript();
        MovementComponentEditor.DrawFields(serializedObject);
        serializedObject.ApplyModifiedProperties();
        if (!Application.isPlaying || serializedObject.isEditingMultipleObjects ||
            !((JumpComponent)target).isActiveAndEnabled)
        {
            showRuntime = false;
            return;
        }

        showRuntime = EditorGUILayout.Foldout(showRuntime, "Dados de execução (4 Hz)", true);
        if (!showRuntime)
            return;

        PrepareLabels();
        double now = EditorApplication.timeSinceStartup;
        if (values == null || now >= nextSample)
        {
            nextSample = now + 0.25;
            values ??= new string[Queries.Count];
            for (int i = 0; i < Queries.Count; i++)
            {
                object value = Queries[i].GetValue(target);
                values[i] = value is float number ? number.ToString("0.###") : value.ToString();
            }
        }
        for (int i = 0; i < values.Length; i++)
            EditorGUILayout.LabelField(Labels[i], values[i]);
    }
}
