using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

internal enum WorldPreset { FlatSandbox, RockySandbox, DeepSandbox, CustomWorld }

/// <summary>Each world owns its configuration subassets. Art sources and prefab geometry remain shared.</summary>
internal static class WorldPresets
{
    internal static WorldProfile Create(string path,WorldPreset preset,WorldProfile duplicate=null)
    {
        if(string.IsNullOrEmpty(path)) throw new ArgumentException("Choose a destination.");
        var source=duplicate?duplicate:AssetDatabase.LoadAssetAtPath<WorldProfile>(
            AssetDatabase.GUIDToAssetPath("7fcaff4b70c110982b512f0d8e959881"));
        if(!source) throw new InvalidOperationException("Missing Lagoon template.");
        var profile=Object.Instantiate(source);
        AssetDatabase.CreateAsset(profile,AssetDatabase.GenerateUniqueAssetPath(path));
        try
        {
            var copies=new Dictionary<Object,Object>{{source,profile}};
            void CopySettings(Object owner)
            {
                using var data=new SerializedObject(owner);
                var field=data.GetIterator();
                while(field.Next(true))
                {
                    if(field.propertyType!=SerializedPropertyType.ObjectReference) continue;
                    var original=field.objectReferenceValue;
                    if(!original || !(original is ScriptableObject || original is TerrainLayer ||
                        original is Material && field.name=="meshMaterial")) continue;
                    if(!copies.TryGetValue(original,out var copy))
                    {
                        copy=Object.Instantiate(original);
                        copy.name=original.name;
                        copies.Add(original,copy);
                        AssetDatabase.AddObjectToAsset(copy,profile);
                        if(copy is ScriptableObject) CopySettings(copy);
                    }
                    field.objectReferenceValue=copy;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(owner);
            }
            CopySettings(profile);
            if(!duplicate)
            {
                profile.seed="Nereida-01";
                profile.mode=TerrainMode.Procedural;
                var noise=profile.algorithm as NoiseTerrainAlgorithm;
                if(!noise || !profile.props || profile.liquids.Length==0 || !profile.liquids[0].liquid)
                    throw new InvalidOperationException("Lagoon needs noise, props and water.");
                profile.generateProps=preset==WorldPreset.RockySandbox || preset==WorldPreset.DeepSandbox;
                profile.generateLiquids=true;
                profile.props.placementPasses=3;
                if(preset==WorldPreset.FlatSandbox)
                {
                    noise.elevation.amplitude=0;
                    noise.detail=Array.Empty<NoiseTerrainAlgorithm.Layer>();
                }
                if(preset==WorldPreset.RockySandbox)
                {
                    profile.props.density=10;
                    profile.props.clustering=.75f;
                    noise.elevation.wavelength=48;
                }
                if(preset==WorldPreset.DeepSandbox)
                {
                    // Keep spawns within the existing sandbox envelope while accentuating relief.
                    noise.baseline=.37f;
                    noise.elevation.amplitude=.41f;
                    profile.liquids[0].liquid.underwaterFogDensity=.065f;
                    EditorUtility.SetDirty(profile.liquids[0].liquid);
                }
                EditorUtility.SetDirty(profile.props);
                EditorUtility.SetDirty(noise);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }
        catch
        {
            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(profile));
            throw;
        }
    }
}
