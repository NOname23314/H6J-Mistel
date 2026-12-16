using UnityEngine;

public static class BundleProbe
{
    public static void Run()
    {
        var bundle=AssetBundle.LoadFromFile("E:/NOmod/H6J逆天导弹项目/bundle/mistel3a");
        if(!bundle){Debug.Log("PROBE bundle missing");return;}
        var prefab=bundle.LoadAsset<GameObject>("H6JFree");
        if(!prefab){Debug.Log("PROBE H6JFree missing");return;}
        var inst=Object.Instantiate(prefab);
        int all=0,boxes=0,active=0,live=0,triggers=0;
        foreach(var c in inst.GetComponentsInChildren<Collider>(true)){
            all++;
            if(c is BoxCollider)boxes++;
            if(c.isTrigger)triggers++;
            bool act=c.gameObject.activeInHierarchy;
            if(act)active++;
            if(act && c.enabled && !c.isTrigger)live++;
            Debug.Log($"PROBE {c.GetType().Name} {c.gameObject.name} active={act} enabled={c.enabled} trigger={c.isTrigger} layer={c.gameObject.layer}");
        }
        Debug.Log($"PROBE SUM all={all} boxes={boxes} active={active} live={live} triggers={triggers}");
        var mounted=bundle.LoadAsset<GameObject>("Mistel");
        var m=Object.Instantiate(mounted);
        int mb=0,ms=0;
        foreach(var c in m.GetComponentsInChildren<Collider>(true)){
            if(c is BoxCollider)mb++;
            if(c is SphereCollider)ms++;
        }
        Debug.Log($"PROBE MISTEL boxes={mb} spheres={ms}");
        bundle.Unload(false);
    }
}
