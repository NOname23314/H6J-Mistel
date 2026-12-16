using UnityEngine;

namespace Mistel3A
{
 // Bullets and blast damage look up IDamageable on the hit collider's own GameObject.
 // The H-6J skin colliders are plain props, so they get a proxy that feeds the airframe.
 public sealed class H6JDamageProxy:MonoBehaviour,IDamageable
 {
    internal H6JMissileBody Body;
    public void TakeDamage(float pierceDamage,float blastDamage,float amountAffected,float fireDamage,float impactDamage,PersistentID dealerID){
        if(Body)Body.Absorb(pierceDamage,blastDamage*amountAffected,fireDamage,impactDamage);
    }
    public void ApplyDamage(float pierceDamage,float blastDamage,float fireDamage,float impactDamage){
        if(Body)Body.Absorb(pierceDamage,blastDamage,fireDamage,impactDamage);
    }
    public void TakeShockwave(Vector3 origin,float overpressure,float blastPower){
        if(Body)Body.Absorb(0f,overpressure*2f,0f,0f);
    }
    public void Detach(Vector3 velocity,Vector3 relativePos){}
    public ArmorProperties GetArmorProperties()=>Body&&Body.Missile?Body.Missile.GetArmorProperties():default;
    public Unit GetUnit()=>Body?Body.Missile:null;
    public float GetMass()=>Body&&Body.Missile?Body.Missile.GetMass():1f;
    public Transform GetTransform()=>transform;
 }
}
