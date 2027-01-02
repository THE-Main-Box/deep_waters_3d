using UnityEngine;

public sealed class SignalIndicator:StructureDeviceComponent
{
    Transform bar;
    public float Value;
    internal static Transform Make(Transform parent,Color color)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.GetComponent<Collider>().enabled=false;
        go.transform.SetParent(parent,false);
        var block=new MaterialPropertyBlock();
        block.SetColor("_BaseColor",color);block.SetColor("_Color",color);
        go.GetComponent<Renderer>().SetPropertyBlock(block);
        return go.transform;
    }
    public override void ResolveReferences()
    {
        if(bar) return;
        var c=(PanelSettings)Settings;
        bar=Make(transform,c.color);
        Value=c.initial;
    }
    void Update()
    {
        if(!bar) return;
        var c=(PanelSettings)Settings;
        float width=.3f*Mathf.InverseLerp(c.minimum,c.maximum,Value);
        bar.gameObject.SetActive(Operational && width>0);
        bar.localScale=new(width,.05f,.01f);
        bar.localPosition=new((width-.3f)*.5f,0,-.035f);
    }
}
