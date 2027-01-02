using NUnit.Framework;
using UnityEngine.UIElements;
using UnityEditor.UIElements;
using UnityEditor;
using UnityEngine;
using B=InternalExternalStructureBlueprint;

public class PropConfigurationTests
{
    string folder;
    [SetUp] public void StartTest()=>folder=AssetDatabase.GUIDToAssetPath(
        AssetDatabase.CreateFolder("Assets","PropTest"+System.Guid.NewGuid().ToString("N")));
    [TearDown] public void Cleanup()=>AssetDatabase.DeleteAsset(folder);

    [Test]
    public void ReusableFunctionsSurviveReloadAndResolvePerStructure()
    {
        var data=AssetDatabase.LoadAssetAtPath<B>("Assets/Blueprints/Sandbox/Nereida.asset").Copy();
        data.hideFlags=HideFlags.None;
        data.models=Object.Instantiate(data.models);
        var node=data.Nodes[0];
        var a=node.AddProp(data.models,"device/Sonar",Side.Exterior,Vector3.zero);
        var sonar=(EchoSettings)a.devices[0];
        sonar.detection.AutoPing=false;
        sonar.detection.DirectionalPing=true;
        var monitor=(MonitorSettings)DeviceSettings.Create(DeviceKind.SonarMonitor);
        monitor.source=sonar.id;
        a.devices.Add(monitor);
        var template=PropConfiguration.Capture(data.models.Prop(a.type),a,"Composite");
        data.models.props.Add(template);
        a.type=template.id;
        var b=node.AddProp(data.models,template.id,Side.Interior,Vector3.right);
        var other=(EchoSettings)b.devices[0];
        Assert.AreNotEqual(sonar.id,other.id);
        Assert.AreEqual(Side.Exterior,b.side);
        Assert.AreEqual(other.id,((MonitorSettings)b.devices[1]).source);
        other.detection.AutoPing=true;
        other.detection.DirectionalPing=false;
        var push=(PanelSettings)node.AddProp(data.models,"device/Button",Side.Interior,Vector3.zero).devices[0];
        push.mode=PushMode.Toggle;
        data.wires.Add(new Wire{source=push.id,output=Port.Pressed,target=sonar.id,input=Port.Ping,operation=Operation.Pulse});
        var reset=(EchoSettings)PropConfiguration.Defaults(template,other);
        Assert.False(reset.detection.AutoPing);
        Assert.AreEqual(other.id,reset.id);
        AssetDatabase.CreateAsset(data.models,folder+"/Catalog.asset");
        AssetDatabase.CreateAsset(data,folder+"/Ship.asset");
        AssetDatabase.SaveAssetIfDirty(data);
        var catalog=data.models;
        Resources.UnloadAsset(data);
        Resources.UnloadAsset(catalog);
        var saved=AssetDatabase.LoadAssetAtPath<B>(folder+"/Ship.asset");
        Assert.False(((EchoSettings)saved.models.Prop(template.id).functions[0]).detection.AutoPing);
        var roots=new[]{new GameObject("First"),new GameObject("Second")};
        try
        {
            StructureSonarComponent previous=null;
            foreach(var root in roots)
            {
                var ship=root.AddComponent<StructureComponent>();
                ship.blueprint=saved;
                ship.Generate();
                var first=(StructureSonarComponent)ship.GetDeviceById(sonar.id);
                var second=(StructureSonarComponent)ship.GetDeviceById(other.id);
                Assert.AreSame(first,((StructureMonitorComponent)ship.GetDeviceById(monitor.id)).Source);
                Assert.AreSame(second,((StructureMonitorComponent)ship.GetDeviceById(b.devices[1].id)).Source);
                Assert.False(first.Sensor.Data.AutoPing);
                Assert.True(first.Sensor.Data.DirectionalPing);
                Assert.True(second.Sensor.Data.AutoPing);
                Assert.False(second.Sensor.Data.DirectionalPing);
                Assert.AreNotSame(previous,first);
                var tick=typeof(SonarComponent).GetMethod("Update",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                tick.Invoke(first.Sensor,null);
                tick.Invoke(second.Sensor,null);
                Assert.Zero(first.Sensor.CurrentPing.Id);
                Assert.Greater(second.Sensor.CurrentPing.Id,0);
                var control=(PanelControl)ship.GetDeviceById(push.id);
                Assert.Zero(control.Value);
                control.Interact(root);
                ship.StepWiring(.02f);
                Assert.AreEqual(1,control.Value);
                Assert.Greater(first.Sensor.CurrentPing.Id,0);
                previous=first;
            }
        }
        finally{foreach(var root in roots) Object.DestroyImmediate(root);}
    }

    [Test]
    public void ConstructionPanelListsPrimitiveChildAndNativeInspector()
    {
        var window=ScriptableObject.CreateInstance<ConstructionWindow>();
        try
        {
            window.ShowUtility();
            window.ShowComponents(new B.EquipmentPrefab(),null,new ModelSet.PropType());
            var tree=window.rootVisualElement;
            var objects=tree.Q<PopupField<string>>();
            Assert.AreEqual(2,objects.choices.Count);
            objects.index=1;
            var components=tree.Query<PopupField<string>>().ToList()[1];
            Assert.True(components.choices.Exists(c=>c.Contains("Box Collider")));
            Assert.NotNull(tree.Q<InspectorElement>());
        }
        finally{window.Close();}
    }

    [Test]
    public void PrimitiveChildInspectorAndEventPersistInPrivateVariant()
    {
        GameObject source;
        using(var draft=new PrefabWorkspace(null,new ModelSet.PropType{size=Vector3.one*2}))
        {
            var child=draft.Root.transform.GetChild(0).gameObject;
            child.AddComponent<AudioSource>();
            var button=draft.Root.AddComponent<UnityEngine.UI.Button>();
            UnityEditor.Events.UnityEventTools.AddBoolPersistentListener(button.onClick,child.SetActive,false);
            source=draft.Save(folder+"/Base.prefab");
        }
        GameObject variant;
        using(var draft=new PrefabWorkspace(source,null))
        {
            using var data=new SerializedObject(draft.Root.GetComponentInChildren<AudioSource>());
            data.FindProperty("m_Volume").floatValue=.35f;
            data.ApplyModifiedPropertiesWithoutUndo();
            variant=draft.Save(folder+"/Base.prefab");
        }
        var instance=Object.Instantiate(variant);
        try
        {
            Assert.AreEqual(1f,source.GetComponentInChildren<AudioSource>().volume);
            Assert.AreEqual(.35f,instance.GetComponentInChildren<AudioSource>().volume);
            Assert.AreSame(instance.transform.GetChild(0).gameObject,instance.GetComponent<UnityEngine.UI.Button>().onClick.GetPersistentTarget(0));
        }
        finally{Object.DestroyImmediate(instance);}
    }
}
