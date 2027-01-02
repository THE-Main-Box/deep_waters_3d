using NUnit.Framework;
using UnityEngine.InputSystem;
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
    public void HeldCommandsBlockSprintOnlyUntilLastRelease()
    {
        var holder=actor.AddComponent<ItemHolderComponent>();
        holder.EquipItem(actor.AddComponent<TestItem>());
        Assert.False(holder.IsUsingItem);
        holder.SecondaryPressed();
        Assert.True(holder.IsUsingItem);
        holder.PrimaryPressed();
        holder.SecondaryReleased();
        Assert.True(holder.IsUsingItem);
        holder.PrimaryReleased();
        Assert.False(holder.IsUsingItem);
    }

    [Test]
    public void SprintComposesWithExistingModifiersOnlyOnHorizontalTarget()
    {
        var movement=actor.AddComponent<MovementComponent>();
        movement.SpeedMultiplier=new Vector3(2,3,4);
        movement.SetTargetVelocity(Vector3.one);
        var normal=movement.EffectiveTargetVelocity;
        Assert.Greater(normal.z,0);
        movement.SetTargetVelocity(Vector3.one,1.5f);
        Assert.AreEqual(Vector3.Scale(normal,new Vector3(1.5f,1,1.5f)),movement.EffectiveTargetVelocity);
        movement.SetTargetVelocity(Vector3.one);
        Assert.AreEqual(normal,movement.EffectiveTargetVelocity);
        Assert.AreEqual(Vector3.zero,movement.Velocity);
    }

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
        Assert.True(holder.IsUsingItem);
        holder.SecondaryPressed();
        Assert.True(holder.EquipItem(b));
        Assert.False(holder.IsUsingItem);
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

public class SprintPlayTests
{
    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator ShiftResumesAfterEachItemCommand()
    {
        yield return new UnityEngine.TestTools.EnterPlayMode();
        var actor=new GameObject("Sprint test");
        // A batch-mode editor has no focused Game View. Isolate test input settings.
        var original=InputSystem.settings;
        // InputManager destroys transient settings when replacing them.
        var settings=original.hideFlags==HideFlags.HideAndDontSave?original:Object.Instantiate(original);
        var update=settings.updateMode;
        var focus=settings.backgroundBehavior;
        var editor=settings.editorInputBehaviorInPlayMode;
        settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
        settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings=settings;
        var keyboard=InputSystem.AddDevice<Keyboard>();
        InputSystem.EnableDevice(keyboard);
        try
        {
            var holder=actor.AddComponent<ItemHolderComponent>();
            var player=actor.AddComponent<PlayerMovement>();
            var movement=actor.GetComponent<MovementComponent>();
            var item=actor.AddComponent<ItemSystemTests.TestItem>();
            var reader=actor.GetComponent<PlayerInputReader>();
            // EditMode's test coroutine may advance between two player frames.
            void Check(bool expected)
            {
                player.SendMessage("Update");
                Assert.AreEqual(expected,player.IsSprinting,$"key={keyboard.wKey.isPressed}, active={reader.Actions.FindAction("Move").enabled}, Move={reader.Move}, Shift={reader.SprintHeld}, CanMove={movement.CanMove}, Using={holder.IsUsingItem}");
            }
            void Press(params Key[] keys)
            {
                InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));
                InputSystem.Update();
            }
            Press(Key.W,Key.LeftShift);
            Check(true);
            Assert.AreEqual(movement.MaxSpeed*1.5f,movement.EffectiveTargetVelocity.z,.001f);
            holder.EquipItem(item);
            Check(true);
            holder.PrimaryPressed();
            Check(false);
            holder.PrimaryReleased();
            Check(true);
            holder.SecondaryPressed();
            Check(false);
            holder.SecondaryReleased();
            Check(true);
            Press(Key.W);
            Check(false);
        }
        finally
        {
            Object.Destroy(actor);
            InputSystem.RemoveDevice(keyboard);
            if(settings==original)
            {
                settings.updateMode=update;
                settings.backgroundBehavior=focus;
                settings.editorInputBehaviorInPlayMode=editor;
            }
            else
            {
                InputSystem.settings=original;
                if(settings) Object.Destroy(settings);
            }
        }
        yield return new UnityEngine.TestTools.ExitPlayMode();
    }
}
