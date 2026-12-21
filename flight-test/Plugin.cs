using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using Object=UnityEngine.Object;

namespace Mistel3A
{
 [BepInDependency("com.nikkorap.blueprinter","2.2.1")]
 [BepInPlugin("nomod.h6j.mistel","H6J Mistel","0.35.2")]
 public sealed class Plugin:BaseUnityPlugin
 {
    internal static Plugin Instance;
    internal static GameObject Model,Free,Base;
    internal static ConfigEntry<float> Distance, Mass, Drag, Area, YieldKt;
    internal static ConfigEntry<bool> Selected,ShowFlight;
    internal static LoadoutSelector Selector;
    internal static Aircraft Preview;
    internal static bool ShowData;
    internal const string Label="爆炸螺栓 (Explosive Bolts)";
    AssetBundle bundle;
    Harmony patches;
    internal static bool Eligible(Aircraft a)=>a && a.definition && a.definition.jsonKey=="Multirole1";
    internal static bool Solo(){
        var net=NetworkManagerNuclearOption.i;
        return net && net.Server && net.Server.Active && net.Server.IsHost && net.Server.AllPlayers.Count<=1;
    }
    void Awake(){
        Instance=this;
        ShowFlight=Config.Bind("Display","ShowFlight",true,"Show local H-6J fuel, engine and flight state.");
        if(!Config.Bind("Loadout","Enabled",true,"Enable the local Mistel option on game startup.").Value){
            Logger.LogInfo("Mistel disabled in configuration");
            return;
        }
        Selected=Config.Bind("Loadout","Mistel",false,"Enable the single bolt slot on the next local KR-67 hangar spawn.");
        Distance=Config.Bind("Hangar","ClearanceMetres",80f,new ConfigDescription("Minimum horizontal displacement before a clear hull can be enabled.",new AcceptableValueRange<float>(0,100000)));
        Mass=Config.Bind("Payload","MassKg",34100f,new ConfigDescription("Provisional game mass",new AcceptableValueRange<float>(1,200000)));
        Area=Config.Bind("Payload","WingArea",129.37f,new ConfigDescription("Total game wing area",new AcceptableValueRange<float>(1,500)));
        Drag=Config.Bind("Payload","DragArea",5.03f,new ConfigDescription("Total additional drag area",new AcceptableValueRange<float>(0,100)));
        YieldKt=Config.Bind("Payload","YieldKt",500f,new ConfigDescription("Warhead yield of the released body",new AcceptableValueRange<float>(1,10000)));
        using(var stream=typeof(Plugin).Assembly.GetManifestResourceStream("Mistel3A.Model")){
            if(stream==null){Logger.LogError("Embedded Mistel model missing.");return;}
            using(var reader=new BinaryReader(stream)){
                var data=reader.ReadBytes(checked((int)stream.Length));
                if(data.Length!=stream.Length){Logger.LogError("Embedded Mistel model truncated.");return;}
                bundle=AssetBundle.LoadFromMemory(data);
            }
        }
        Model=bundle?bundle.LoadAsset<GameObject>("Mistel"):null;
        Free=bundle?bundle.LoadAsset<GameObject>("H6JFree"):null;
        Base=bundle?bundle.LoadAsset<GameObject>("Separated"):null;
        if(!Free || !Base || Free.GetComponentsInChildren<Collider>(true).Length!=44 || !Model || Model.GetComponentsInChildren<BoxCollider>(true).Length!=39 ||
           Model.GetComponentsInChildren<SphereCollider>(true).Length!=5 ||
           !Model.GetComponentInChildren<Animation>(true)?.GetClip("GearDeploy")){
            Logger.LogError("Mistel bundle incomplete. Stock configuration retained.");return;
        }
        // FBX materials use the built-in Standard shader. Bind the active player pipeline.
        if(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline){
            var lit=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Universal Render Pipeline/Simple Lit");
            if(!lit){Logger.LogError("No compatible URP shader. Keeping stock loadouts.");return;}
            foreach(var m in new[]{Model,Free,Base}.SelectMany(g=>g.GetComponentsInChildren<Renderer>(true)).SelectMany(r=>r.sharedMaterials).Distinct()){
                var tex=m.mainTexture;var color=m.color;
                m.shader=lit;m.SetTexture("_BaseMap",tex);m.SetColor("_BaseColor",color);
                if(m.name.Contains("900") || m.name.Contains("stripes")){
                    m.SetFloat("_AlphaClip",1);m.EnableKeyword("_ALPHATEST_ON");
                }
            }
        }
        StartCoroutine(Register());
    }
    System.Collections.IEnumerator Register(){
        while(Blueprinter.Api.CurrentState!=Blueprinter.Api.State.Ready){
            if(Blueprinter.Api.CurrentState==Blueprinter.Api.State.Failed){
                Logger.LogError("Blueprinter failed. Keeping stock loadouts.");yield break;
            }
            yield return null;
        }
        while(!Encyclopedia.i || Encyclopedia.WeaponLookup==null)yield return null;
        var enc=Encyclopedia.i;
        var mount=MistelCatalog.Register(enc);
        if(MistelCatalog.Register(enc)!=mount || enc.weaponMounts.Count(m=>m==mount)!=1)
            throw new System.InvalidOperationException("Mistel registration is not idempotent");
        Log("Blueprinter verified single mount "+mount.name);
        patches=new Harmony(Info.Metadata.GUID);
        patches.PatchAll(typeof(Plugin).Assembly);
        Logger.LogInfo($"Blueprinter Mistel {Info.Metadata.Version} ready");
    }
    void DrawData(){
        var list=H6JMissileBody.Live;
        var rows=0;
        foreach(var body in list)if(body)rows++;
        if(rows==0)return;
        GUI.Box(new Rect(18,18,470,44+rows*60),"");
        GUI.Label(new Rect(28,24,450,20),"H-6J released airframes  (F10)");
        var y=48;
        foreach(var body in list){
            if(!body)continue;
            GUI.Label(new Rect(28,y,450,18),$"{body.TargetName}   {body.SpeedKtn:F0} ktn   {body.AltitudeFt:F0} ft AGL   {body.DistanceNm:F1} nm");
            GUI.Label(new Rect(28,y+18,450,18),$"alpha {body.Alpha:F1} deg   cmd {body.Command:F2}   integrity {body.Integrity:P0}");
            GUI.Label(new Rect(28,y+36,450,18),$"L {body.Zone("left"):P0}   R {body.Zone("right"):P0}   tail {body.Zone("tail"):P0}   nose {body.Zone("nose"):P0}   body {body.Zone("body"):P0}");
            y+=60;
        }
    }
    void OnGUI(){
        var e=Event.current;
        if(e!=null && e.type==EventType.KeyDown && e.keyCode==KeyCode.F10){ShowData=!ShowData;e.Use();}
        if(ShowData)DrawData();
        if(Selected==null || !Selector || !Selector.isActiveAndEnabled || !Eligible(Preview) || !Solo())return;
        var rect=new Rect(20,Screen.height-125,355,46);
        if(GUI.Button(rect,Selected.Value?"Mistel  [1] "+Label:"KR-67   |   Select Mistel")){
            Selected.Value=!Selected.Value;
            Slots.Refresh();
        }
    }
    internal static void Log(string msg)=>Instance.Logger.LogInfo(msg);
    void OnDestroy(){patches?.UnpatchSelf();if(bundle)bundle.Unload(false);}
 }

 [HarmonyPatch(typeof(LoadoutSelector),"AssignAircraft")]
 static class Slots
 {
    static readonly List<GameObject> hidden=new List<GameObject>();
    static GameObject previewModel;
    static void Restore(){
        if(previewModel){previewModel.SetActive(false);Object.Destroy(previewModel);}
        foreach(var g in hidden)if(g)g.SetActive(true);
        hidden.Clear();
    }
    static void Prefix(){Restore();}
    static void Postfix(LoadoutSelector __instance,Aircraft __0){
        Plugin.Selector=__instance;Plugin.Preview=__0;Refresh();
    }
    internal static void Refresh(){
        Restore();
        if(!Plugin.Selected.Value || !Plugin.Eligible(Plugin.Preview) || !Plugin.Solo())return;
        previewModel=Object.Instantiate(Plugin.Model,Plugin.Preview.transform,false);
        foreach(var c in previewModel.GetComponentsInChildren<Collider>(true))c.enabled=false;
        var anim=previewModel.GetComponentInChildren<Animation>();
        anim.Stop();anim.GetClip("GearDeploy").SampleAnimation(anim.gameObject,2);
        foreach(var set in Plugin.Preview.weaponManager.hardpointSets)
            foreach(var hp in set.hardpoints){
                var g=Traverse.Create(hp).Field("spawnedPrefab").GetValue<GameObject>();
                if(g && g.activeSelf){hidden.Add(g);g.SetActive(false);}
            }
        var rows=Traverse.Create(Plugin.Selector).Field("weaponSelectors").GetValue<List<WeaponSelector>>();
        foreach(var row in rows)if(row && row.gameObject.activeSelf){
            hidden.Add(row.gameObject); row.gameObject.SetActive(false);
        }
    }
 }

 [HarmonyPatch(typeof(Spawner),"SpawnAircraft")]
 static class Spawn
 {
    [ThreadStatic] internal static Hangar pending;
    static void Prefix(Player __0,GameObject __1,ref GlobalPosition __5,Quaternion __6,Hangar __8,out Hangar __state){
        __state=pending;pending=null;
        if(!Plugin.Selected.Value || !__8 || !__0 || !GameManager.IsLocalPlayer(__0) || !Plugin.Solo())return;
        var a=__1.GetComponent<Aircraft>();
        if(!Plugin.Eligible(a))return;
        // Hangar adds the stock offset before entering Spawner. Replace only its height.
        __5+=__6*Vector3.up*(8.623833f-a.definition.spawnOffset.y);
        pending=__8;
    }
    static void Finalizer(Hangar __state){pending=__state;}
 }

 [HarmonyPatch(typeof(Aircraft),"set_NetworkspawningHangar")]
 static class MarkSpawn
 {
    static void Postfix(Aircraft __instance,Hangar __0){
        if(Spawn.pending && __0==Spawn.pending && Plugin.Eligible(__instance) && !__instance.GetComponent<Mounted>())
            __instance.gameObject.AddComponent<Mounted>().Hangar=__0;
    }
 }

 // OnStartClient treats a high root as an airborne start and sets throttle to 60%.
 // Only correct the one-time ground test for marked hangar spawns.
 [HarmonyPatch(typeof(Aircraft),"SpawnedInPosition")]
 static class GroundStart
 {
    static void Postfix(Aircraft __instance){
        if(__instance.GetComponent<Mounted>() is Mounted mount && !mount.Released)__instance.radarAlt=0;
    }
 }

 [HarmonyPatch(typeof(Unit),"InitializeUnit")]
 static class Setup
 {
    static void Prefix(Unit __instance){
        if(__instance is Aircraft a && a.GetComponent<Mounted>() is Mounted mount)mount.Install(a);
    }
 }

 // Register after stock RemoveWeapons, before the game numbers and selects stations.
 [HarmonyPatch(typeof(WeaponManager),"OrganizeWeaponStations")]
 static class StationHook
 {
    static void Prefix(WeaponManager __instance,Aircraft ___aircraft){
        if(___aircraft && ___aircraft.GetComponent<Mounted>() is Mounted m)m.EnsureStation(__instance);
    }
 }
 [HarmonyPatch(typeof(WeaponManager),"InitializeWeaponManager")]
 static class ManagerHook
 {
    static void Postfix(WeaponManager __instance,Aircraft ___aircraft){
        if(___aircraft && ___aircraft.GetComponent<Mounted>() is Mounted m)m.CheckStation();
    }
 }
 [HarmonyPatch(typeof(Aircraft),"SetGear",new Type[]{typeof(bool)})]
 static class GearCommand
 {
    static bool Prefix(Aircraft __instance,bool __0){
        var m=__instance.GetComponent<Mounted>();
        return !m || !m.Routing || !m.CommandGear(__0);
    }
 }
 [HarmonyPatch(typeof(PilotPlayerState),"PlayerControls")]
 static class GearToggle
 {
    // Only substitute the two state reads used by the original Rewired Gear toggle.
    static LandingGear.GearState Read(Aircraft a){
        var m=a.GetComponent<Mounted>();
        return m && m.Routing?m.GearState:a.gearState;
    }
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
        var field=AccessTools.Field(typeof(Aircraft),"gearState");
        int count=0;
        foreach(var op in instructions){
            if(op.opcode==System.Reflection.Emit.OpCodes.Ldfld && field.Equals(op.operand)){
                op.opcode=System.Reflection.Emit.OpCodes.Call;
                op.operand=AccessTools.Method(typeof(GearToggle),nameof(Read));count++;
            }
            yield return op;
        }
        Plugin.Log("Gear toggle native state reads patched: "+count);
    }
 }

 // The released H-6J airframe supplies its own lift, drag and control torque.
 // Guidance, seeker, fusing and the warhead stay native.
 [HarmonyPatch(typeof(Missile),"ApplyAero")]
 static class MissileAero
 {
    static bool Prefix(Missile __instance)=>!__instance.GetComponent<H6JMissileBody>();
 }
 [HarmonyPatch(typeof(Missile),"MotorThrust")]
 static class MissileMotor
 {
    static bool Prefix(Missile __instance)=>!__instance.GetComponent<H6JMissileBody>();
 }
 [HarmonyPatch(typeof(Missile),"Detonate")]
 static class MissileFuse
 {
    // A crash away from the target tears up the H-6J airframe instead of ending it.
    static bool Prefix(Missile __instance){
        var body=__instance.GetComponent<H6JMissileBody>();
        return !body || !body.Crash(default);
    }
 }
}
