using UnityEditor;
using UnityEngine;

/// <summary>Monta a água na cena aberta ou completa a instância selecionada com um único Undo.</summary>
internal static class LiquidSetup
{
    private const string Menu="GameObject/Deep Waters/Água dinâmica";
    private const string Asset="Assets/Blueprints/Liquids/Water.asset";

    [MenuItem(Menu,true)]
    private static bool Available() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage()==null;

    [MenuItem(Menu,false,10)]
    private static void Setup()
    {
        var selected=Selection.activeGameObject;
        var owner=selected && selected.scene.IsValid() ? selected.GetComponentInParent<LiquidComponent>(true) : null;
        var water=owner && owner.liquid ? owner.liquid : AssetDatabase.LoadAssetAtPath<Liquid>(Asset);
        if (!water)
        {
            Debug.LogWarning("Selecione um Liquid Component com um líquido definido ou restaure "+Asset);
            return;
        }

        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Água dinâmica");
        if (!owner)
        {
            var root=new GameObject("Ocean");
            Undo.RegisterCreatedObjectUndo(root,"Ocean");
            owner=Undo.AddComponent<LiquidComponent>(root);
        }
        if (!owner.liquid)
        {
            Undo.RecordObject(owner,"Definir água");
            owner.liquid=water;
            PrefabUtility.RecordPrefabInstancePropertyModifications(owner);
        }
        owner.RefreshRegions();
        if (owner.Regions.Count==0)
        {
            var child=new GameObject("OceanRegion");
            Undo.RegisterCreatedObjectUndo(child,"OceanRegion");
            Undo.SetTransformParent(child.transform,owner.transform,"Agrupar região");
            Undo.RecordObject(child.transform,"Posicionar região");
            child.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            child.transform.localScale=Vector3.one;
            var box=Undo.AddComponent<BoxCollider>(child);
            box.isTrigger=true;
            box.size=new Vector3(26,6,26);
            box.center=Vector3.down*3;
            Undo.AddComponent<LiquidRegion>(child);
            owner.RefreshRegions();
        }

        var renderer=owner.GetComponent<LiquidRenderer>();
        int divisions=64;
        foreach (var r in owner.Regions)
        {
            if (!r.HasSurface) continue;
            var box=r.RegionCollider;
            var size=Vector3.Scale(box.size,r.transform.lossyScale);
            int n=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(Mathf.Abs(size.x),Mathf.Abs(size.z))*2),64,192);
            if (!r.TryGetComponent<LiquidSurface>(out var surface))
            {
                surface=Undo.AddComponent<LiquidSurface>(r.gameObject);
                surface.ResolutionX=surface.ResolutionZ=n+1;
                surface.InteractionRadius=Mathf.Max(1.1f,2*Mathf.Max(Mathf.Abs(size.x),Mathf.Abs(size.z))/n);
            }
            divisions=Mathf.Max(divisions,Mathf.Max(surface.ResolutionX,surface.ResolutionZ)-1);
        }
        if (!renderer) Undo.AddComponent<LiquidRenderer>(owner.gameObject).resolution=divisions;

        var camera=Camera.main;
        if (camera && camera.gameObject.scene==owner.gameObject.scene)
        {
            if (!camera.TryGetComponent<LiquidCamera>(out _)) Undo.AddComponent<LiquidCamera>(camera.gameObject);
            var player=camera.GetComponentInParent<PlayerMovement>();
            if (player && !player.TryGetComponent<LiquidInteractionComponent>(out _))
                Undo.AddComponent<LiquidInteractionComponent>(player.gameObject);
        }
        else Debug.LogWarning("Adicione Liquid Camera à câmera de jogo. Nenhuma MainCamera ativa nesta cena.",owner);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject=owner.gameObject;
    }
}
