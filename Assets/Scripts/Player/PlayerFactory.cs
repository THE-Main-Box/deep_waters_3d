using System;
using UnityEngine;
using Object=UnityEngine.Object;

/// <summary>Stages the actor inactive so ownership and spatial context precede Awake and OnEnable.</summary>
public static class PlayerFactory
{
    public static PlayerIdentity Spawn(PlayerInputReader prefab,Vector3 position,Quaternion rotation,
        PlayerControl control,string id=null,Transform parent=null,Transform space=null)
    {
        if(!prefab || !prefab.GetComponent<CharacterController>())
            throw new ArgumentException("Select a player prefab with CharacterController.");
        if(space && !prefab.GetComponent<SpatialEntity>())
            throw new ArgumentException("Cabin player needs SpatialEntity.");
        var stage=new GameObject("Player staging");
        stage.SetActive(false);
        stage.transform.SetParent(parent,false);
        PlayerInputReader player=null;
        try
        {
            player=Object.Instantiate(prefab,position,rotation,stage.transform);
            player.gameObject.SetActive(false);
            var actor=player.GetComponent<PlayerIdentity>();
            if(!actor) actor=player.gameObject.AddComponent<PlayerIdentity>();
            actor.Configure(id,control);
            if(!actor.IsLocal) DisableLocalPresentation(actor);
            if(player.TryGetComponent<SpatialEntity>(out var entity)) entity.space=space;
            player.transform.SetParent(parent,true);
            player.gameObject.SetActive(true);
            Physics.SyncTransforms();
            if(player.TryGetComponent<LiquidInteractionComponent>(out var water)) water.RefreshAfterTransfer();
            return actor;
        }
        catch
        {
            if(player){player.gameObject.SetActive(false);Object.Destroy(player.gameObject);}
            throw;
        }
        finally{Object.Destroy(stage);}
    }

    static void DisableLocalPresentation(PlayerIdentity actor)
    {
        // Before activation, including currently inactive equipment children.
        foreach(var part in actor.GetComponentsInChildren<Behaviour>(true))
            if(part is Camera or AudioListener or PlayerLook or PlayerInputReader or PlayerInteractionController
                or PlayerItemController or PlayerGrabController or InteractionHUD or ItemHUD or InventoryHUD
                or SonarHUD or SonarTestControls or LiquidCamera or PortalRenderer or PlayerCameraEffects
                or SpatialRevealComponent || part is Canvas canvas && canvas.renderMode!=RenderMode.WorldSpace)
                part.enabled=false;
        foreach(var part in actor.localOnly)
            if(part && part.transform.IsChildOf(actor.transform)) part.enabled=false;
    }

    public static void Despawn(PlayerIdentity actor)
    {
        if(!actor) return;
        actor.gameObject.SetActive(false);
        Object.Destroy(actor.gameObject);
    }
}
