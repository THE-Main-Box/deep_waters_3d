using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using B=InternalExternalStructureBlueprint;

public sealed class CooperativeFoundationTests
{
    [UnityTest]
    public IEnumerator IndependentActorsWithoutWorld()
    {
        yield return new EnterPlayMode();
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Blueprints/Sandbox/Prefabs/Sandbox Diver.prefab").GetComponent<PlayerInputReader>();
        var local=PlayerFactory.Spawn(prefab,new Vector3(400,500,0),Quaternion.identity,PlayerControl.Local,"local");
        var other=PlayerFactory.Spawn(prefab,new Vector3(410,500,0),Quaternion.identity,PlayerControl.External,"other");
        try
        {
            yield return null;
            Assert.AreNotEqual(local.Id,other.Id);
            Assert.True(local.GetComponent<PlayerInputReader>().InteractAction.enabled);
            Assert.False(other.GetComponent<PlayerInputReader>().InteractAction.enabled);
            Assert.True(local.GetComponentInChildren<Camera>().enabled);
            Assert.False(other.GetComponentInChildren<Camera>().enabled);
            Assert.False(other.GetComponentsInChildren<AudioListener>(true).Any(x=>x.enabled));
            Assert.False(other.GetComponent<InteractionHUD>().enabled);
            Assert.True(local.GetComponent<InteractionHUD>().enabled);
            var a=local.GetComponent<PlayerMovement>();
            var b=other.GetComponent<PlayerMovement>();
            b.SprintEnabled=false;
            Assert.AreNotEqual(a.SprintEnabled,b.SprintEnabled);
            Assert.False(a.SubmitMovement(Vector3.forward));
            Assert.True(b.SubmitMovement(Vector3.right));
            yield return null;
            Assert.Greater(other.GetComponent<MovementComponent>().TargetVelocity.x,0);
            Assert.AreEqual(0,local.GetComponent<MovementComponent>().TargetVelocity.x);
            yield return null;
            Assert.AreEqual(0,other.GetComponent<MovementComponent>().TargetVelocity.x);
            var holder=local.gameObject.AddComponent<ItemHolderComponent>();
            var remoteHolder=other.gameObject.AddComponent<ItemHolderComponent>();
            var item=local.gameObject.AddComponent<ItemComponent>();
            Assert.True(holder.EquipItem(item));
            Assert.False(remoteHolder.EquipItem(item));
            Assert.IsNull(remoteHolder.CurrentItem);
            Assert.True(remoteHolder.EquipItem(other.gameObject.AddComponent<ItemComponent>()));
            Assert.AreNotSame(holder.CurrentItem,remoteHolder.CurrentItem);
            var panel=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var target=panel.AddComponent<ItemSystemTests.TestInteraction>();
                foreach(var actor in new[]{local,other})
                {
                    var interaction=actor.GetComponent<InteractionComponent>();
                    var eye=interaction.InteractionOrigin?interaction.InteractionOrigin:actor.transform;
                    panel.transform.position=eye.position+eye.forward*1.5f;
                    Physics.SyncTransforms();
                    Assert.True(interaction.TryInteract());
                    Assert.AreSame(actor.gameObject,target.Actor);
                }
            }
            finally{Object.Destroy(panel);}
            PlayerFactory.Despawn(other);
            yield return null;
            Assert.False(other);
            Assert.True(local.isActiveAndEnabled);
        }
        finally{PlayerFactory.Despawn(local);PlayerFactory.Despawn(other);}
        yield return new ExitPlayMode();
    }

    [Test]
    public void SameBlueprintHasIndependentRuntimeIdentities()
    {
        var source=AssetDatabase.LoadAssetAtPath<B>("Assets/Blueprints/Sandbox/Nereida.asset");
        var actors=new[]{new GameObject("A"),new GameObject("B")};
        var draft=source.Copy();
        try
        {
            var button=draft.Nodes[0].AddProp(draft.models,"device/Button",Side.Interior,Vector3.zero);
            ((PanelSettings)button.devices[0]).cooldown=0;
            var id=button.devices[0].id;
            var structures=actors.Select(x=>x.AddComponent<StructureComponent>()).ToArray();
            foreach(var item in structures){item.blueprint=draft;item.Generate();}
            Assert.AreNotEqual(structures[0].InstanceId,structures[1].InstanceId);
            var a=(PanelControl)structures[0].GetDeviceById(id);
            var b=(PanelControl)structures[1].GetDeviceById(id);
            Assert.AreNotSame(a.Settings,b.Settings);
            a.Interact(actors[0]);
            a.Interact(actors[1]);
            Assert.AreEqual(2,a.Presses);
            Assert.Zero(b.Presses);
            a.Settings.active=false;
            Assert.True(b.Settings.active && button.devices[0].active);
        }
        finally
        {
            foreach(var actor in actors) Object.DestroyImmediate(actor);
            Object.DestroyImmediate(draft);
        }
    }
}
