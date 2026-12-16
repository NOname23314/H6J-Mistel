using UnityEngine;
namespace Mistel3A
{
 public sealed class Bolt:Weapon
 {
    internal Mounted Owner;
    public override int GetAmmoLoaded()=>ammo;
    public override int GetAmmoTotal()=>ammo;
    public override int GetFullAmmo()=>1;
    public override void Fire(Unit from,Unit unused,Vector3 velocity,WeaponStation station,GlobalPosition position){
        if(ammo!=1 || !Owner || !Owner.Release())return;
        ammo=0;
        station.AccountAmmo();
        station.Updated();
    }
 }
}
