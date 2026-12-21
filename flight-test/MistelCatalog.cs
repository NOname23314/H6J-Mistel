using System;
using HarmonyLib;
using UnityEngine;

namespace Mistel3A
{
 internal static class MistelCatalog
 {
    const string Key="nomod.mistel.bolts";
    static WeaponMount shared;

    internal static WeaponMount Register(Encyclopedia enc){
        var lookup=Encyclopedia.WeaponLookup;
        if(lookup.TryGetValue(Key,out var existing)){
            if(!existing || existing!=shared)throw new InvalidOperationException("Duplicate Mistel mount key");
            if(!enc.weaponMounts.Contains(existing))enc.weaponMounts.Add(existing);
            return existing;
        }
        if(!shared)shared=Build();
        var add=AccessTools.Method(typeof(Blueprinter.Ops.EncyclopediaLoader),"AddWeaponMount",
            new[]{typeof(Encyclopedia),typeof(WeaponMount)});
        if(add==null)throw new MissingMethodException("Blueprinter AddWeaponMount");
        enc.weaponMounts.Remove(shared);
        try{
            add.Invoke(null,new object[]{enc,shared});
            // Payload mass is already applied by Mounted.
            shared.mass=0;
            shared.info.massPerRound=0;
            if(!lookup.TryGetValue(Key,out var result) || result!=shared || !enc.weaponMounts.Contains(shared))
                throw new InvalidOperationException("Blueprinter mount lookup mismatch");
        }catch{
            enc.weaponMounts.Remove(shared);
            if(lookup.TryGetValue(Key,out var current) && current==shared)lookup.Remove(Key);
            throw;
        }
        Plugin.Log("Blueprinter registered "+Key);
        return shared;
    }

    static WeaponMount Build(){
        var bolts=ScriptableObject.CreateInstance<WeaponMount>();
        bolts.name=bolts.mountName=Plugin.Label;
        bolts.jsonKey=Key;
        bolts.info=ScriptableObject.CreateInstance<WeaponInfo>();
        bolts.info.weaponName=bolts.info.shortName="Explosive Bolts";
        var iconTexture=new Texture2D(64,64,TextureFormat.RGBA32,false);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){
            int dx=Math.Abs(2*x-63);
            bool head=y>=42 && y<54 && dx<36 && dx+Math.Abs(y-48)<39;
            bool shaft=y>=10 && y<42 && dx<14 && (y>32 || (y+x/4)%5!=0);
            iconTexture.SetPixel(x,y,head||shaft?Color.white:Color.clear);
        }
        iconTexture.Apply();
        var icon=Sprite.Create(iconTexture,new Rect(0,0,64,64),new Vector2(.5f,.5f));
        bolts.info.weaponIcon=icon;
        bolts.ammo=1;
        bolts.info.name=bolts.name;
        bolts.info.fireInterval=.5f;
        bolts.info.useWeaponDoors=false;
        // Without missile data the HUD has no range bracket and always reports OUT OF RANGE.
        bolts.info.missile=true;
        bolts.info.muzzleVelocity=0;
        var missileDefinition=Mounted.Nuke();
        if(missileDefinition)bolts.info.weaponPrefab=missileDefinition.unitPrefab;
        bolts.info.targetRequirements=new TargetRequirements{minRange=0,maxRange=200000,minAlignment=180,minOwnerSpeed=0};
        // The stock initializer enumerates the mount prefab even for a virtual station.
        var template=new GameObject(Key);
        template.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(template);
        var bolt=template.AddComponent<Bolt>();
        bolt.info=bolts.info;
        bolt.ammo=1;
        bolt.Rearmable=false;
        bolts.prefab=template;
        return bolts;
    }
 }
}
