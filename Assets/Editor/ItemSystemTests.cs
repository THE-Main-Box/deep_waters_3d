using NUnit.Framework;
using UnityEngine;

public class ItemSystemTests
{
    private GameObject actor;

    [SetUp]
    public void Setup()
    {
        actor = new GameObject("Item test");
        actor.transform.position = new Vector3(700, 830, 555);
    }

    [TearDown]
    public void Cleanup() => Object.DestroyImmediate(actor);

    [Test]
    public void SwitchingDoesNotLeakReleasesOrDuplicatePresses()
    {
        var holder = actor.AddComponent<ItemHolderComponent>();
        var a = actor.AddComponent<TestItem>();
        var b = actor.AddComponent<TestItem>();
        int changes = 0;
        holder.ItemChanged += _ => changes++;
        holder.PrimaryPressed();
        Assert.True(holder.EquipItem(a));
        Assert.False(holder.EquipItem(a));
        holder.PrimaryPressed();
        holder.PrimaryPressed();
        holder.SecondaryPressed();
        Assert.True(holder.EquipItem(b));
        holder.PrimaryReleased();
        holder.SecondaryReleased();
        Assert.AreEqual("equip primary secondary release1 release2 unequip ", a.Trace);
        Assert.AreEqual("equip ", b.Trace);
        Assert.IsNull(a.Holder);
        holder.UnequipItem();
        holder.UnequipItem();
        Assert.False(holder.HasItem);
        Assert.AreEqual(3, changes);
    }

    [Test]
    public void InventorySwapsFollowSelectedSlotAndReleaseTheOldItem()
    {
        var inventory = actor.AddComponent<InventoryComponent>();
        var holder = actor.GetComponent<ItemHolderComponent>();
        var a = actor.AddComponent<TestItem>();
        var b = actor.AddComponent<TestItem>();
        using (var config = new UnityEditor.SerializedObject(inventory))
        {
            var slots = config.FindProperty("slots");
            slots.GetArrayElementAtIndex(0).objectReferenceValue = a;
            slots.GetArrayElementAtIndex(1).objectReferenceValue = b;
            config.ApplyModifiedPropertiesWithoutUndo();
        }
        Assert.AreEqual(5, inventory.Count);
        Assert.True(inventory.SelectSlot(0));
        holder.PrimaryPressed();
        Assert.True(inventory.SwapSlots(0, 1));
        Assert.AreSame(b, holder.CurrentItem);
        Assert.AreSame(a, inventory.GetItem(1));
        holder.PrimaryReleased();
        Assert.AreEqual("equip primary release1 unequip ", a.Trace);
        Assert.AreEqual("equip ", b.Trace);
        Assert.True(inventory.SwapSlots(0, 4));
        Assert.False(holder.HasItem);
        Assert.True(inventory.SelectSlot(4));
        Assert.False(inventory.SwapSlots(4, -1));
        Assert.False(inventory.SelectSlot(5));
        var stored = inventory.GetItem(4);
        Assert.True(inventory.ToggleSlot(4));
        Assert.AreEqual(-1, inventory.SelectedIndex);
        Assert.False(actor.GetComponent<ItemHolderComponent>().HasItem);
        Assert.AreSame(stored, inventory.GetItem(4));
        Assert.True(inventory.ToggleSlot(4));
        Assert.AreSame(stored, actor.GetComponent<ItemHolderComponent>().CurrentItem);
        Assert.AreSame(b, holder.CurrentItem);
    }

    [Test]
    public void InteractionRechecksObstaclesEvenOutsideTargetMask()
    {
        var interaction = actor.AddComponent<InteractionComponent>();
        interaction.InteractionMask = 1;
        var door = new GameObject("Door");
        var wall = new GameObject("Wall");
        try
        {
            var target = door.AddComponent<TestInteraction>();
            var surface = new GameObject("Surface");
            surface.transform.SetParent(door.transform, false);
            surface.AddComponent<BoxCollider>();
            door.transform.position = actor.transform.position + Vector3.forward * 2.5f;
            wall.layer = 2;
            wall.AddComponent<BoxCollider>();
            wall.transform.position = actor.transform.position + Vector3.right * 5;
            Physics.SyncTransforms();
            Assert.AreSame(target, interaction.DetectTarget());
            wall.transform.position = actor.transform.position + Vector3.forward;
            Physics.SyncTransforms();
            Assert.False(interaction.TryInteract());
            Assert.IsNull(target.Actor);
            wall.transform.SetParent(actor.transform, true);
            Assert.True(interaction.TryInteract());
            Assert.AreSame(actor, target.Actor);
            target.enabled = false;
            Assert.IsNull(interaction.DetectTarget());
        }
        finally
        {
            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(door);
        }
    }

    [Test]
    public void OnlyAcceptedPingsClearMemoryAndAccumulationIsOptional()
    {
        var sonar = actor.AddComponent<SonarComponent>();
        sonar.Grid.Store(default, sonar.Data);
        Assert.True(sonar.Ping());
        Assert.Zero(sonar.StoredPoints);
        sonar.Grid.Store(default, sonar.Data);
        Assert.False(sonar.Ping());
        Assert.AreEqual(1, sonar.StoredPoints);
        sonar.CancelPing();
        sonar.Data.ClearMemoryOnPing = false;
        Assert.True(sonar.Ping());
        Assert.AreEqual(1, sonar.StoredPoints);
    }

    public class TestItem : ItemComponent, IUsableItem
    {
        public string Trace = "";
        public string PrimaryDescription => "Use";
        public string SecondaryDescription => "Toggle";
        public void OnEquip(ItemHolderComponent holder) => Trace += "equip ";
        public void OnUnequip() => Trace += "unequip ";
        public void OnPrimaryPressed() => Trace += "primary ";
        public void OnPrimaryReleased() => Trace += "release1 ";
        public void OnSecondaryPressed() => Trace += "secondary ";
        public void OnSecondaryReleased() => Trace += "release2 ";
    }

    public class TestInteraction : MonoBehaviour, IInteractable
    {
        public GameObject Actor;
        public string InteractionPrompt => "Open";
        public bool CanInteract(GameObject actor) => true;
        public void Interact(GameObject actor) => Actor = actor;
    }
}
