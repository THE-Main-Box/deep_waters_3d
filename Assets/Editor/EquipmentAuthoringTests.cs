using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using B=InternalExternalStructureBlueprint;

public class EquipmentAuthoringTests
{
    [Test]
    public void VariantAndFunctionsPersist()
    {
        var folder=AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets","Equipment"+System.Guid.NewGuid().ToString("N")));
        var data=AssetDatabase.LoadAssetAtPath<B>("Assets/Blueprints/Sandbox/Nereida.asset").Copy();
        var go=new GameObject("Test");
        var child=new GameObject("Lamp");
        child.transform.SetParent(go.transform);
        child.AddComponent<Light>().intensity=2;
        var source=PrefabUtility.SaveAsPrefabAsset(go,folder+"/Base.prefab");
        Object.DestroyImmediate(go);
        go=(GameObject)PrefabUtility.InstantiatePrefab(source);
        B decoded=null;
        try
        {
            var lamp=go.GetComponentInChildren<Light>();
            lamp.intensity=9;
            PrefabUtility.RecordPrefabInstancePropertyModifications(lamp);
            var variant=PrefabUtility.SaveAsPrefabAsset(go,folder+"/Variant.prefab");
            var node=data.Nodes[0];
            var a=node.AddProp(data.models,"device/Sonar",Side.Exterior,Vector3.zero);
            a.model.asset=variant;
            ((EchoSettings)a.devices[0]).originPath="Lamp";
            a.model.key=AssetDatabase.AssetPathToGUID(folder+"/Variant.prefab");
            var form=FunctionForm.For(a.devices[0]);
            try
            {
                using var so=new SerializedObject(form);
                var field=so.FindProperty("settings.detection.DirectionalPing");
                field.boolValue=true;
                so.FindProperty("settings.detection.AutoPing").boolValue=false;
                so.ApplyModifiedPropertiesWithoutUndo();
                a.devices[0]=form.settings;
            }
            finally{Object.DestroyImmediate(form);}
            var b=ConstructionCore.Duplicate(data,node,a);
            b.model.asset=source;
            b.model.key=AssetDatabase.AssetPathToGUID(folder+"/Base.prefab");
            var echo=((EchoSettings)b.devices[0]).detection;
            echo.DirectionalPing=false;
            echo.AutoPing=true;
            a.devices.Add(DeviceSettings.Create(DeviceKind.Camera));
            ((CaptureSettings)a.devices[1]).fieldOfView=47;
            DeviceSettings Add(DeviceKind kind)=>node.AddProp(data.models,"device/"+kind,Side.Interior,Vector3.one).devices[0];
            var door=(DoorSettings)Add(DeviceKind.Door);
            door.open=true;
            var tank=(BallastSettings)Add(DeviceKind.Ballast);
            tank.initial=.4f;
            var lever=(PanelSettings)Add(DeviceKind.BinaryLever);
            lever.initial=1;
            var indicator=(PanelSettings)Add(DeviceKind.Indicator);
            indicator.initial=.7f;
            data.hideFlags=HideFlags.None;
            AssetDatabase.CreateAsset(data,folder+"/Blueprint.asset");
            AssetDatabase.SaveAssetIfDirty(data);
            AssetDatabase.ImportAsset(folder+"/Blueprint.asset",ImportAssetOptions.ForceUpdate);
            var saved=AssetDatabase.LoadAssetAtPath<B>(folder+"/Blueprint.asset");
            decoded=BlueprintFile.Decode(BlueprintFile.Encode(saved),saved);
            var structure=go.AddComponent<StructureComponent>();
            structure.blueprint=decoded;
            structure.Generate();
            var first=((StructureSonarComponent)structure.GetDeviceById(a.devices[0].id));
            var second=((StructureSonarComponent)structure.GetDeviceById(b.devices[0].id));
            Assert.True(((StructureDoorComponent)structure.GetDeviceById(door.id)).Open);
            Assert.AreEqual(.4f,((BallastComponent)structure.GetDeviceById(tank.id)).Fill);
            Assert.AreEqual(1,((PanelControl)structure.GetDeviceById(lever.id)).Value);
            Assert.AreEqual(.7f,((SignalIndicator)structure.GetDeviceById(indicator.id)).Value);
            Assert.AreSame(first.GetComponentInChildren<Light>().transform,first.Sensor.Data.PingOrigin);
            Assert.True(first.Sensor.Data.DirectionalPing);
            Assert.False(first.Sensor.IsPinging);
            Assert.True(first.Execute(DeviceCommand.Ping));
            Assert.True(first.Sensor.CurrentPing.DirectionalPing);
            Assert.False(first.Sensor.Data.AutoPing);
            Assert.True(second.Sensor.Data.AutoPing);
            Assert.False(second.Sensor.Data.DirectionalPing);
            Assert.AreEqual(9,first.GetComponentInChildren<Light>().intensity);
            Assert.AreEqual(2,second.GetComponentInChildren<Light>().intensity);
            Assert.AreEqual(2,source.GetComponentInChildren<Light>().intensity);
            Assert.AreEqual(47,((CaptureSettings)structure.GetDeviceById(a.devices[1].id).Settings).fieldOfView);
        }
        finally
        {
            Object.DestroyImmediate(go);
            if(decoded) Object.DestroyImmediate(decoded);
            if(data && !AssetDatabase.Contains(data)) Object.DestroyImmediate(data);
            AssetDatabase.DeleteAsset(folder);
        }
    }
}
