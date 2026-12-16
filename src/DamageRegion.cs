using UnityEngine;
namespace Mistel3A {
 public sealed class DamageRegion:MonoBehaviour,IDamageable {
    AirframeRig rig;
    Aircraft carrier;
    Collider shape;
    int count;
    readonly ArmorProperties armor=new ArmorProperties();
    public static void Attach(AirframeRig rig,Aircraft carrier){
        var shapes=rig.GetComponentsInChildren<Collider>(true);
        foreach(var c in shapes){
            var region=c.gameObject.AddComponent<DamageRegion>();
            region.shape=c;region.count=shapes.Length;region.rig=rig;region.carrier=carrier;
        }
    }
    System.Action<float> support;
    public static void AttachSupport(BoxCollider box,Aircraft upper,System.Action<float> onHit){
        var r=box.gameObject.AddComponent<DamageRegion>();r.shape=box;r.carrier=upper;r.count=1000;r.support=onHit;
    }
    public void TakeDamage(float p,float b,float fraction,float fire,float impact,PersistentID dealer)=>
        ApplyDamage(p,b*Mathf.Clamp01(fraction),fire,impact);
    public void ApplyDamage(float p,float b,float fire,float impact){
        if(!shape.enabled)return;
        if(support!=null){support(Mathf.Max(0,p+b+fire+impact));return;}
        if(!rig)return;
        float amount=Mathf.Clamp01((p+b+fire+impact)/100);
        if(b>0)rig.Blast(shape.bounds.center,amount,shape);
        else rig.Hit(shape.bounds.center,amount,shape);
    }
    public void TakeShockwave(Vector3 origin,float pressure,float power)=>ApplyDamage(0,pressure,0,0);
    public void Detach(Vector3 v,Vector3 spin)=>ApplyDamage(100,0,0,0);
    public ArmorProperties GetArmorProperties()=>armor;
    public Unit GetUnit()=>carrier;
    public float GetMass()=>Plugin.Mass.Value/count;
    public Transform GetTransform()=>transform;
 }
}
