using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Usa as mesmas explicações no Inspector e na janela de simulação.</summary>
[CustomEditor(typeof(MovementComponent)), CanEditMultipleObjects]
public class MovementComponentEditor : Editor
{
    private const string HelpKey = "Deepwaters.Movement.ShowHelp";
    private static readonly Dictionary<string, string> MovementHelp = GetHelp(typeof(MovementComponent));
    private static readonly Dictionary<string, string> JumpHelp = GetHelp(typeof(JumpComponent));

    private static Dictionary<string, string> GetHelp(System.Type type)
    {
        var result = new Dictionary<string, string>();
        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
        {
            string tooltip = field.GetCustomAttribute<TooltipAttribute>()?.tooltip;
            if (!string.IsNullOrEmpty(tooltip))
                result[field.Name] = tooltip;
        }
        return result;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.UpdateIfRequiredOrScript();
        DrawFields(serializedObject);
        serializedObject.ApplyModifiedProperties();
    }

    internal static void DrawFields(SerializedObject data)
    {
        bool motion = data.targetObject is MovementComponent;
        bool play = Application.isPlaying;
        string key = play ? HelpKey + ".Play" : HelpKey;
        bool show = SessionState.GetBool(key, !play);
        var help = motion ? MovementHelp : JumpHelp;
        using (new EditorGUILayout.HorizontalScope())
        {
            bool next = GUILayout.Toggle(show, "Mostrar explicações", EditorStyles.miniButton);
            if (next != show)
                SessionState.SetBool(key, show = next);
            if (GUILayout.Button("Abrir guia", EditorStyles.miniButton))
            {
                string file = motion ? "MovementLab.md" : "JumpComponent.md";
                EditorUtility.OpenWithDefaultApp(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", file)));
            }
        }

        if (motion && show)
            EditorGUILayout.HelpBox("Para ganhar velocidade mais cedo, aumente Max Acceleration. Para virar mais cedo, ajuste o giro em Mudança de direção.", MessageType.Info);

        using var turn = data.FindProperty("keepMomentumToDirectionChange");
        using var loss = data.FindProperty("enableTurnSpeedLoss");
        using var field = data.GetIterator();
        if (!field.NextVisible(true))
            return;

        bool inTurn = false;
        do
        {
            string name = field.name;
            if (name == "m_Script")
                continue;
            if (name == "keepMomentumToDirectionChange")
                inTurn = true;
            else if (inTurn && !turn.hasMultipleDifferentValues && !turn.boolValue)
                continue;

            if (motion && (name == "momentumRetention" || name == "reverseMomentumRetention") &&
                !loss.hasMultipleDifferentValues && !loss.boolValue)
                continue;

            EditorGUILayout.PropertyField(field, true);
            if (show && help.TryGetValue(name, out string description))
            {
                EditorGUILayout.LabelField(description, EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Space(4);
            }
        } while (field.NextVisible(false));
    }
}
