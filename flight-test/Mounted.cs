#if !UNITY_EDITOR
using PhysicMaterial = UnityEngine.PhysicsMaterial;
using PhysicMaterialCombine = UnityEngine.PhysicsMaterialCombine;
#endif
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using NuclearOption.SavedMission;

namespace Mistel3A
{
 [DefaultExecutionOrder(9000)]
 public sealed class Mounted:MonoBehaviour
 {
    internal Hangar Hangar;
    Aircraft aircraft;
    GameObject assembly;
    Transform exitFrame;
    Vector3 origin;
    Collider[] upper;
    BoxCollider[] hull,mainWing;
    SphereCollider[] wheels;
    readonly List<(Collider own,Collider wall)> ignored=new List<(Collider,Collider)>();
    bool clear;
    internal bool Released { get; private set; }
    readonly List<AeroPart> wings=new List<AeroPart>();
    readonly List<bool> oldGear=new List<bool>();
    float payload;
    UnitPart massOwner;
    bool applied;
    readonly TaxiInertia inertia=new TaxiInertia();
    readonly Suspension suspension=new Suspension();
    float supportedMass,accounted;
    readonly FlightModel engines=new FlightModel();
    void FuelMass(bool flush=false){
        float burn=engines.Jets.Burned-accounted;
        if(burn<=0 || (!flush && burn<1))return;
        if(massOwner)massOwner.ModifyMass(-burn);
        else aircraft.rb.mass-=burn;
        payload-=burn;supportedMass-=burn;accounted+=burn;
    }
    void OnGUI(){
        if(!Plugin.ShowFlight.Value || wreck || !Routing || Released || !CombatHUD.i || CombatHUD.i.aircraft!=aircraft)return;
        var j=engines.Jets;
        GUI.Label(new Rect(18,Screen.height-83,420,25),$"H-6J   L {j.LeftRPM:P0}   R {j.RightRPM:P0}   FUEL {j.Fuel:F0} kg");
    }
    void LoadMass(){
        var rb=aircraft.rb;
        massOwner=aircraft.partLookup.FirstOrDefault(p=>p && p.rb==rb && !wings.Contains(p as AeroPart));

        if(massOwner)massOwner.ModifyMass(payload);
        else rb.mass+=payload;
        applied=true;
        supportedMass=settings.Keys.Where(r=>r&&!r.isKinematic).Sum(r=>r.mass);
        Plugin.Log($"Loaded mass root={rb.mass} supported={supportedMass} owner={massOwner}");
    }
    void UnloadMass(){
        if(!applied || !aircraft || !aircraft.rb)return;
        applied=false;
        if(massOwner && massOwner.mass>payload)massOwner.ModifyMass(-payload);
        else if(aircraft.rb.mass>payload)aircraft.rb.mass-=payload;
    }
    AirframeRig rig;
    float lastImpact=-1;
    int logged=-1;
    Bolt bolt;
    readonly ExitGate gate=new ExitGate();
    WeaponMount bolts;
    PhysicMaterial rubber,skin;
    bool wreck;
    float settleUntil;
    Vector3 surfaceNormal;
    Collider[] nativeGear;
    MountedGear gear;
    public bool Routing {get;private set;}
    public LandingGear.GearState GearState=>gear.StateNow;
    float steer;
    bool steeringLogged;
    readonly List<LandingGear> stockSteering=new List<LandingGear>();
    static readonly System.Reflection.FieldInfo steeringField=AccessTools.Field(typeof(LandingGear),"steering");
    Vector3 noseHome;
    Quaternion noseRotation;
    float nextDriftCheck;
    void CheckDrift(){
        if(Time.time<nextDriftCheck)return;
        nextDriftCheck=Time.time+2;
        float gap=0;Joint worst=null;
        foreach(var j in joints.Keys){
            if(!j || !j.connectedBody)continue;
            float d=Vector3.Distance(j.transform.TransformPoint(j.anchor),j.connectedBody.transform.TransformPoint(j.connectedAnchor));
            if(d>gap){gap=d;worst=j;}
        }
        if(nose && cockpit){
            float offset=(cockpit.transform.InverseTransformPoint(nose.transform.position)-noseHome).magnitude;
            float angle=Quaternion.Angle(cockpit.transform.rotation*noseRotation,nose.transform.rotation);
            Plugin.Log($"KR nose offset={offset:F4}m angle={angle:F2} brace={noseLock!=null} clear={clear}");
        }
        if(worst)Plugin.Log($"Taxi yaw steer={steer:F1} max anchor gap={gap:F3} m {worst.name} -> {worst.connectedBody.name}");
    }
    HardpointSet boltSet;
    Renderer[] struts;
    Sprite icon;
    Texture2D iconTexture;

    readonly CarrierGuard guard=new CarrierGuard();

    readonly Collider[] nearby=new Collider[128];

    static void EmptyArray(object owner,string name){
        var f=AccessTools.Field(owner.GetType(),name);
        f.SetValue(owner,Array.CreateInstance(f.FieldType.GetElementType(),0));
    }
    internal void Install(Aircraft a){
        if(assembly || !Hangar || !a.rb)return;
        aircraft=a;

        exitFrame=Hangar.GetSpawnTransform();
        origin=exitFrame.InverseTransformPoint(a.transform.position);
        upper=a.GetComponentsInChildren<Collider>(true).Where(c=>!c.isTrigger).ToArray();
        nativeGear=a.GetComponentsInChildren<LandingGear>(true)
            .Select(g=>Traverse.Create(g).Field("gearCollider").GetValue<Collider>()).Where(c=>c).ToArray();
        foreach(var c in nativeGear)oldGear.Add(c.enabled);
        payload=Plugin.Mass.Value;engines.Jets=new FlightModel.TwinJet(payload);
        inertia.Capture(a.rb);
        assembly=Instantiate(Plugin.Model,transform,false);
        assembly.name="H6J_Mistel";
        var animation=assembly.GetComponentInChildren<Animation>();
        animation.Stop();
        animation.GetClip("GearDeploy").SampleAnimation(animation.gameObject,2);
        hull=assembly.GetComponentsInChildren<BoxCollider>();
        wheels=assembly.GetComponentsInChildren<SphereCollider>();
        gear=new MountedGear(animation,wheels);
        struts=assembly.transform.Find("Bracket").GetComponentsInChildren<Renderer>(true);
        AirframeRig.PaintSupports(assembly);
        ShowBracket();
        rig=assembly.transform.Find("H6J").gameObject.AddComponent<AirframeRig>();rig.InitialKg=payload;
        rig.MassRemoved=kg=>{
            if(applied && aircraft){
                if(massOwner)massOwner.ModifyMass(-kg);
                else aircraft.rb.mass=Mathf.Max(1,aircraft.rb.mass-kg);
                supportedMass-=kg;
            }
            payload=Mathf.Max(1,payload-kg);
        };
        rig.Bind();
        hull=rig.GetComponentsInChildren<BoxCollider>();
        supports=AirframeRig.SupportBoxes(assembly.transform.Find("Bracket"));
        foreach(var c in supports){
            c.enabled=false;DamageRegion.AttachSupport(c,aircraft,d=>supportLoss+=d/32f);
        }
        suspension.Bind(rig.transform);rig.Protected=true;DamageRegion.Attach(rig,a);
        rubber=new PhysicMaterial("Mistel rolling contact"){
            staticFriction=.14f,dynamicFriction=.045f,frictionCombine=PhysicMaterialCombine.Minimum,
            bounciness=0,bounceCombine=PhysicMaterialCombine.Minimum
        };
        skin=new PhysicMaterial("Mistel hull"){bounciness=0,bounceCombine=PhysicMaterialCombine.Minimum,dynamicFriction=.65f};
        foreach(var c in hull)c.sharedMaterial=skin;
        foreach(var c in wheels){c.sharedMaterial=rubber;c.isTrigger=true;}
        buildingShapes=Hangar.GetComponentsInChildren<Collider>(true)
            .Where(c=>!c.transform.IsChildOf(transform) && !(c is TerrainCollider)).ToArray();
        Plugin.Log($"Hangar isolation: {buildingShapes.Length} shapes, 5 ray-supported wheels");
        mainWing=hull.Where(c=>AirframeRig.MainWing(c)).ToArray();
        foreach(var c in hull)c.enabled=AirframeRig.MainWing(c);
        foreach(var c in wheels)ExcludeCarrier(c);
        InstallSlot();
        // Register before Unit.onInitialize invokes AeroPart_OnInitialize.
        foreach(int sign in new[]{-1,1})AddWing(sign);

        Reinforce();
        a.SetGear(false);
        foreach(var stock in a.GetComponentsInChildren<LandingGear>(true)){
            if(!((bool)steeringField.GetValue(stock)))continue;
            stockSteering.Add(stock);
            steeringField.SetValue(stock,false);
            var node=Traverse.Create(stock).Field("unsprung").GetValue<GameObject>();
            Plugin.Log($"Mounted steering isolated: {stock.name}, unsprung={node?.name}");
        }
        foreach(var c in nativeGear)c.enabled=false;
        Physics.SyncTransforms();
        SuppressUpper();
        inertia.Hold();
        CheckBuildings();
        Routing=true;
        Plugin.Log("KR-67: 5 wheels and 12 wing boxes active, 27 other boxes + upper suppressed: "+guard.Count+" bracket renderers="+struts.Length);
    }
    void InstallSlot(){
        var wm=aircraft.weaponManager;
        var hp=new Hardpoint{transform=assembly.GetComponentsInChildren<Transform>().Single(t=>t.name=="PylonBase"),
            part=aircraft.partLookup.FirstOrDefault(),HardpointIndex=0};
        foreach(var name in new[]{"pylonOptions","bayDoors","BuiltInWeapons","BuiltInTurrets"})EmptyArray(hp,name);
        bolts=ScriptableObject.CreateInstance<WeaponMount>();
        bolts.name=bolts.mountName=Plugin.Label;
        bolts.jsonKey="nomod.mistel.bolts";
        bolts.info=ScriptableObject.CreateInstance<WeaponInfo>();
        bolts.info.weaponName=bolts.info.shortName="Explosive Bolts";
        iconTexture=new Texture2D(64,64,TextureFormat.RGBA32,false);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){
            int dx=Math.Abs(2*x-63);
            bool head=y>=42 && y<54 && dx<36 && dx+Math.Abs(y-48)<39;
            bool shaft=y>=10 && y<42 && dx<14 && (y>32 || (y+x/4)%5!=0);
            iconTexture.SetPixel(x,y,head||shaft?Color.white:Color.clear);
        }
        iconTexture.Apply();
        icon=Sprite.Create(iconTexture,new Rect(0,0,64,64),new Vector2(.5f,.5f));
        bolts.info.weaponIcon=icon;
        bolts.ammo=1;
        bolts.info.name=bolts.name;
        bolts.info.fireInterval=.5f;
        bolts.info.useWeaponDoors=false;
        // Without missile data the HUD has no range bracket and always reports OUT OF RANGE.
        bolts.info.missile=true;
        bolts.info.muzzleVelocity=0;
        var missileDefinition=Nuke();
        if(missileDefinition)bolts.info.weaponPrefab=missileDefinition.unitPrefab;
        bolts.info.targetRequirements=new TargetRequirements{minRange=0,maxRange=200000,minAlignment=180,minOwnerSpeed=0};
        bolt=gameObject.AddComponent<Bolt>();
        bolt.Owner=this;bolt.info=bolts.info;bolt.ammo=1;bolt.Rearmable=false;
        var set=new HardpointSet{name=Plugin.Label,weaponOptions=new List<WeaponMount>{bolts},
            precludingHardpointSets=new List<byte>(),hardpoints=new List<Hardpoint>{hp}};
        boltSet=set;wm.hardpointSets=new[]{set};
        wm.HardpointsIndexes.Clear(); wm.HardpointsIndexes[0]=new List<Weapon>();
        aircraft.loadout=new Loadout(new List<Loadout.Mount>{Loadout.Mount.Empty});
    }
    internal void EnsureStation(WeaponManager wm){
        if(Released || !bolt || !aircraft || wm!=aircraft.weaponManager)return;
        if(aircraft.weaponStations.Any(s=>s.Weapons.Contains(bolt)))return;
        boltSet.mount=new Loadout.Mount(bolts);
        wm.HardpointsIndexes.Clear();
        wm.RegisterWeapon(bolt,bolts,boltSet.hardpoints[0]);
        Plugin.Log("Mistel registered: stations="+aircraft.weaponStations.Count+" ammo="+bolt.ammo);
    }
    internal void CheckStation(){
        if(!bolt || Released)return;
        var wm=aircraft.weaponManager;
        if(!aircraft.weaponStations.Any(s=>s.Weapons.Contains(bolt))){
            Plugin.Log("Repairing missing bolt station after native initialization");
            EnsureStation(wm);
            Traverse.Create(wm).Method("OrganizeWeaponStations").GetValue();
        }
        var station=aircraft.weaponStations.FirstOrDefault(s=>s.Weapons.Contains(bolt));
        if(station==null){Plugin.Log("Mistel station unavailable");return;}
        station.AccountAmmo();
        if(wm.currentWeaponStation!=station)wm.SetActiveStation(station.Number);
        Plugin.Log($"HUD {station.WeaponInfo.weaponName} [{station.Ammo}] active={wm.currentWeaponStation==station}");
    }
    System.Collections.IEnumerator Start(){
        yield return null;
        if(!aircraft || Released)yield break;
        CheckStation();ShowBracket();
        for(int i=0;i<300 && aircraft && !Released;i++){
            var hud=CombatHUD.i;
            var station=aircraft.weaponManager.currentWeaponStation;
            if(hud && hud.aircraft==aircraft && station!=null && station.Weapons.Contains(bolt)){
                hud.ShowWeaponStation(station);
                Plugin.Log("CombatHUD bound to Explosive Bolts ["+station.Ammo+"]");
                break;
            }
            yield return null;
        }
    }
    void ShowBracket(){
        var layer=assembly.transform.Find("H6J").GetComponentInChildren<Renderer>().gameObject.layer;
        foreach(var r in struts){
            r.gameObject.layer=layer;r.gameObject.SetActive(true);r.enabled=true;
            r.forceRenderingOff=false;r.allowOcclusionWhenDynamic=false;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
        }
    }
    internal bool CommandGear(bool down){
        if(wreck)return true;
        if(!down && wheels.Any(w=>w.enabled && suspension.Apply(aircraft.rb,w,transform,0,0,0,out _))){
            Plugin.Log("Mistel gear: wheel contact, holding extended");return true;
        }
        gear.Request(down);
        Plugin.Log("Mistel SetGear -> "+GearState);return true;
    }
    internal bool Release(){
        if(wreck || Released || !assembly || !aircraft || !aircraft.rb)return false;
        FuelMass(true);RestoreJoints();RestoreUpper();
        var pose=assembly.transform.Find("H6J");
        var rb=aircraft.rb;
        Missile missile=null;
        try{missile=Launch(pose);}catch(Exception error){Plugin.Log("ALND-4 launch failed: "+error.Message);}
        GameObject free=null;
        if(missile){
            foreach(var r in missile.GetComponentsInChildren<Renderer>(true))r.enabled=false;
            var skin=Instantiate(Plugin.Free,missile.transform,false);
            skin.name="H6J skin";
            skin.transform.localPosition=Vector3.zero;
            skin.transform.localRotation=Quaternion.identity;
            skin.transform.localScale=Vector3.one;
            foreach(var c in skin.GetComponentsInChildren<Collider>(true))c.enabled=false;
            var anim=skin.GetComponentInChildren<Animation>(true);
            if(anim && anim.GetClip("GearRetract")){anim.Stop();anim.Play("GearRetract");}
            missile.gameObject.AddComponent<H6JMissileBody>().Init(missile,skin,upper);
            try{Plugin.Log($"Mistel released as {missile.definition.unitName} yield={missile.GetYield()} seeker={missile.GetSeekerType()} body={missile.GetInstanceID()}");}
            catch(Exception error){Plugin.Log("Mistel release details: "+error.Message);}
        }else{
            Plugin.Log("ALND-4 missile unavailable, using independent flight");
            free=Instantiate(Plugin.Free,pose.position,pose.rotation);
            var plane=free.AddComponent<FreeFlight>();
            plane.Init(rb.linearVelocity,rb.angularVelocity,payload,upper,rubber,gear.Progress,engines.Jets);
            plane.ShowFlight=()=>Plugin.ShowFlight.Value && CombatHUD.i && aircraft && CombatHUD.i.aircraft==aircraft;
            plane.Rig.CopyFrom(rig);DamageRegion.Attach(plane.Rig,null);
            rubber=null;
        }
        RemoveAssembly(false);
        Plugin.Log("Mistel released: body "+(missile?missile.GetInstanceID():free.GetInstanceID())+" KR mass "+rb.mass);
        return true;
    }
    void RemoveAssembly(bool broken){
        Routing=false;Released=true;
        enabled=false;
        Restore();
        if(!broken)foreach(var c in hull)c.enabled=false;
        foreach(var c in wheels)c.enabled=false;
        var plate=Instantiate(Plugin.Base,transform,false);
        aircraft.weaponManager.hardpointSets[0].hardpoints[0].transform=plate.transform.GetChild(0);
        foreach(var w in wings){
            if(!w)continue;
            var init=AccessTools.Method(typeof(AeroPart),"AeroPart_OnInitialize");
            aircraft.onInitialize-=(Action)Delegate.CreateDelegate(typeof(Action),w,init);
            w.SetWingArea(0);w.dragArea=0;
            w.UnregisterFromJob();
            w.RemoveFromUnit();
        }
        wings.Clear();
        assembly.SetActive(false);
        Destroy(assembly);
        UnloadMass();inertia.Restore();
        for(int i=0;i<nativeGear.Length;i++)if(nativeGear[i])nativeGear[i].enabled=oldGear[i];
        if(!broken)aircraft.SetGear(false);
    }
    static MissileDefinition Nuke(){
        var all=new List<MissileDefinition>();
        try{var loaded=Resources.LoadAll<MissileDefinition>("");if(loaded!=null)all.AddRange(loaded.Where(d=>d));}
        catch(Exception error){Plugin.Log("MissileDefinition load failed: "+error.Message);}
        if(all.Count==0)all.AddRange(Resources.FindObjectsOfTypeAll<MissileDefinition>().Where(d=>d));
        var found=all.FirstOrDefault(d=>d.unitName=="ALND-4 (20kt)")
            ?? all.FirstOrDefault(d=>!string.IsNullOrEmpty(d.unitName) && d.unitName.Contains("ALND-4"))
            ?? all.FirstOrDefault(d=>d.name.Contains("ALND-4"));
        Plugin.Log("ALND-4 lookup: "+all.Count+" definitions, prefab="+(found&&found.unitPrefab?found.unitPrefab.name:"none"));
        return found;
    }
    Missile Launch(Transform pose){
        var spawner=Spawner.i;
        var definition=Nuke();
        if(!spawner || !spawner.IsServer || !definition)return null;
        var target=aircraft.weaponManager?aircraft.weaponManager.GetTargetList()?.FirstOrDefault(u=>u):null;
        return spawner.SpawnMissile(definition,pose.position,pose.rotation,aircraft.rb.linearVelocity,target,aircraft);
    }
    void AddWing(int side){
        var go=new GameObject("MistelWing"+side);
        go.SetActive(false);
        go.transform.SetParent(assembly.transform.Find("H6J"),false);
        go.transform.localPosition=new Vector3(side*8,-.2f,-1.044f);
        var wing=go.AddComponent<AeroPart>();
        wing.parentUnit=aircraft;
        wings.Add(wing);wing.mass=payload*.5f;
        wing.dragArea=0;
        wing.SetWingArea(0);
        EmptyArray(wing,"joints");
        AccessTools.Field(typeof(UnitPart),"damageMaterial").SetValue(wing,new DamageMaterial());
        AccessTools.Field(typeof(UnitPart),"centerOfMass").SetValue(wing,go.transform);
        if(aircraft.definition.aircraftParameters.airfoils?.Length>0)
            AccessTools.Field(typeof(AeroPart),"airfoil").SetValue(wing,0);
        go.SetActive(true);
    }
    void ExcludeCarrier(Collider c){
        foreach(var p in upper)if(p && p.enabled && p.gameObject.activeInHierarchy && p.attachedRigidbody!=c.attachedRigidbody)
            Physics.IgnoreCollision(c,p,true);
    }
    Collider[] buildingShapes;
    bool CheckBuildings(){
        // Wings remain solid against the terrain throughout taxi. Ignore only the
        // spawning building. Reapply pairs when a door or collider reactivates.
        foreach(var wing in mainWing){
            if(rig.Broken(wing))continue;
            wing.enabled=true;wing.isTrigger=false;
            foreach(var wall in buildingShapes){
                if(!wall || !wall.enabled || !wall.gameObject.activeInHierarchy || Physics.GetIgnoreCollision(wing,wall))continue;
                Physics.IgnoreCollision(wing,wall,true);
                if(!ignored.Contains((wing,wall)))ignored.Add((wing,wall));
            }
        }
        // Suppress even trigger contacts with the
        // spawn building, including combined floor/door meshes and doors enabled later.
        foreach(var wheel in wheels){
            if(!wheel.enabled)continue;
            wheel.isTrigger=true;
            foreach(var wall in buildingShapes){
                if(!wall || !wall.enabled || !wall.gameObject.activeInHierarchy || Physics.GetIgnoreCollision(wheel,wall))continue;
                Physics.IgnoreCollision(wheel,wall,true);
                if(!ignored.Contains((wheel,wall)))ignored.Add((wheel,wall));
            }
            var b=wheel.bounds;
            int n=Physics.OverlapSphereNonAlloc(b.center,b.extents.x+.025f,nearby,~0,QueryTriggerInteraction.Ignore);
            if(n==nearby.Length)return true;
            for(int i=0;i<n;i++){
                var c=nearby[i];
                if(c.transform.IsChildOf(transform))continue;
                if(Physics.ComputePenetration(wheel,wheel.transform.position,wheel.transform.rotation,
                    c,c.transform.position,c.transform.rotation,out _,out float depth) && depth>.005f)return true;
            }
        }
        return ExitGate.Blocked(hull,transform,nearby) || guard.Blocked(transform,nearby);
    }
    void SuppressUpper(){
        guard.Suppress(transform,assembly.transform,nativeGear);
        foreach(var part in aircraft.partLookup){
            if(!part || part.IsDetached() || part.transform.IsChildOf(assembly.transform))continue;
            guard.Include(part.transform,part.rb,aircraft.rb,assembly.transform,nativeGear);
            if(part.rb && part.rb!=aircraft.rb && !part.rb.transform.IsChildOf(transform))
                guard.Suppress(part.rb.transform,assembly.transform,nativeGear);
        }
        if(logged!=guard.Count){
            logged=guard.Count;
            Plugin.Log($"Carrier guard: {logged} colliders, {guard.BodyCount} secondary bodies, parts={aircraft.partLookup.Count}");
        }
    }
    BoxCollider[] supports;
    float supportLoss;
    void BreakSupports(float speed){
        if(Released || !assembly || !rig || !aircraft.rb)return;
        wreck=true;
        var host=aircraft.rb;
        var v=host.GetPointVelocity(rig.transform.position);
        var spin=host.angularVelocity;
        foreach(var c in supports)c.enabled=false;
        RestoreUpper();Restore();RestoreJoints();
        foreach(var region in rig.GetComponentsInChildren<DamageRegion>())region.enabled=false;
        var lower=rig.PassiveWreck(payload,v,spin,speed>=19);
        foreach(var r in struts){
            if(!r || !r.name.StartsWith("Mistel_Strut"))continue;
            var t=r.transform;t.SetParent(lower.transform,true);
            var b=r.bounds;
            t.RotateAround(b.center-Vector3.up*b.extents.y,lower.transform.right,57);
        }
        RemoveAssembly(true);
        Plugin.Log("Support failure: passive wreck separated");
    }
    void GroundWreck(Vector3 normal,float speed=0){
        if(clear && !Released && !wreck){BreakSupports(speed);return;}
        if(speed>=19)rig.Wreck();
        if(!wreck){
            wreck=true;
            AirframeRig.Settle(aircraft.rb,normal);
            rig.Wreck(false);
            foreach(var wing in wings)if(wing){wing.SetWingArea(0);wing.dragArea=0;}
            if(!clear){
                RestoreUpper();Restore();clear=true;rig.Protected=false;
                foreach(var c in hull)if(!rig.Broken(c)){
                    c.enabled=true;ExcludeCarrier(c);
                }
            }
            foreach(var w in wheels)w.enabled=false;
            RestoreJoints();
            Plugin.Log($"Mounted wreck: wheels and lift off, {rig.Debris.Count} detached sections");
        }
        surfaceNormal=normal;settleUntil=Time.time+.35f;
        AirframeRig.Settle(aircraft.rb,normal);
    }
    void OnCollisionStay(Collision collision){
        if(!wreck || Released)return;
        for(int i=0;i<collision.contactCount;i++){
            var c=collision.GetContact(i);
            if(c.normal.y>.35f){GroundWreck(c.normal);break;}
        }
    }
    void OnCollisionEnter(Collision collision){
        if(!rig || Released || !aircraft)return;
        float peak=0;ContactPoint hit=default;
        for(int i=0;i<collision.contactCount;i++){
            var c=collision.GetContact(i);
            if(!clear && buildingShapes.Contains(c.otherCollider))continue;
            float speed=Mathf.Abs(Vector3.Dot(c.normal,collision.relativeVelocity));
            rig.GroundVisual(c.point,c.normal,speed,c.thisCollider);
            if(speed>peak){hit=c;peak=speed;}
        }
        if(peak<=0)return;
        if(clear && !wreck && (hit.thisCollider.name.StartsWith("Support_") && peak>2.5f ||
            !(hit.thisCollider is SphereCollider) && peak>7f)){
            BreakSupports(peak);return;
        }
        bool tire=hit.thisCollider is SphereCollider;
        bool lower=hit.thisCollider.transform.IsChildOf(rig.transform);
        bool severe=peak>=(tire?16:10) || (lower && !tire && peak>4 && hit.thisCollider.name.StartsWith("COL_Body"));
        if(hit.normal.y>.35f && (severe || wreck || rig.Health<=0)){
            GroundWreck(hit.normal,peak);return;
        }
        if(wreck || !lower || Time.time-lastImpact<.25f)return;
        float damage=FreeFlight.ContactDamage(peak,tire);
        if(damage<=0)return;
        rig.Hit(hit.point,damage,hit.thisCollider);lastImpact=Time.time;
        if(rig.Health<=0 && hit.normal.y>.35f)GroundWreck(hit.normal,peak);
    }
    void RestoreUpper()=>upper=guard.Restore(upper);
    void FixedUpdate(){
        if(!assembly || !aircraft || Released)return;
        if(clear && !wreck && (supportLoss>=1 || rig.Health<=0)){BreakSupports(0);return;}
        if(wreck){
            if(Time.time<settleUntil)AirframeRig.Settle(aircraft.rb,surfaceNormal);
            return;
        }
        foreach(var c in nativeGear)if(c && c.enabled)c.enabled=false;
        if(!clear){SuppressUpper();if(!rescanned){Reinforce();LoadMass();inertia.Hold();rescanned=true;}}
        if(GearState==LandingGear.GearState.Retracting || GearState==LandingGear.GearState.Extending){
            gear.Tick(Time.fixedDeltaTime);
            if(GearState==LandingGear.GearState.LockedExtended){
                foreach(var c in wheels)ExcludeCarrier(c);
                Plugin.Log("Mistel gear extended");
            }else if(GearState==LandingGear.GearState.LockedRetracted)Plugin.Log("Mistel gear retracted");
        }
        var controls=aircraft.GetInputs();
        if(controls!=null && Mathf.Abs(controls.yaw)>.1f)CheckDrift();
        if(applied && !aircraft.rb.isKinematic && rig.Health>0){
            engines.MountedArea=Plugin.Area.Value;engines.MountedDrag=Plugin.Drag.Value;
            engines.MountedStep(aircraft.rb,Time.fixedDeltaTime,controls?.throttle??0,controls?.roll??0,controls?.pitch??0,controls?.yaw??0,gear.Progress,rig.Health,supportedMass,rig,Time.time<runwayUntil);
            rig.Exhaust(engines.Jets.LeftRPM,engines.Jets.RightRPM);
            if(Time.time>=nextSlipReport && Time.time>=runwayUntil){
                var local=aircraft.rb.transform.InverseTransformDirection(aircraft.rb.linearVelocity);
                float slip=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
                if(local.magnitude>45 && (Mathf.Abs(slip)>10 || Mathf.Abs(controls?.yaw??0)>.65f)){
                    nextSlipReport=Time.time+.5f;
                    Plugin.Log($"Mounted slip={slip:F1} support={engines.WingSupport:F2} speed={local.magnitude:F1} vertical={aircraft.rb.linearVelocity.y:F1} bankSin={aircraft.rb.transform.right.y:F2}");
                }
            }
            FuelMass();
        }


        Taxi();
        suspension.Animate(transform.up,GearState==LandingGear.GearState.LockedExtended,Time.fixedDeltaTime);
        if(clear){
            foreach(var wing in mainWing)if((!wing.enabled || wing.isTrigger) && !rig.Broken(wing)){
                if(rig.Broken(wing))continue;
            wing.enabled=true;wing.isTrigger=false;ExcludeCarrier(wing);
                Plugin.Log("Restored wing contact "+wing.name);
            }
            return;
        }
        bool blocked=CheckBuildings();
        if(!exitFrame)return;
        var delta=exitFrame.InverseTransformPoint(transform.position)-origin;
        delta.y=0;
        float travel=exitFrame.TransformVector(delta).magnitude;
        float rear=ExitGate.RearDistance(hull,exitFrame.TransformVector(delta),transform.position);
        if(!gate.Ready(rear,Plugin.Distance.Value,blocked))return;
        RestoreUpper();
        foreach(var c in hull){if(rig.Broken(c))continue;c.enabled=true;ExcludeCarrier(c);}
        foreach(var c in supports){c.enabled=true;ExcludeCarrier(c);}
        foreach(var c in wheels){c.isTrigger=false;if(c.enabled)ExcludeCarrier(c);}
        Restore();clear=true;rig.Protected=false;
        foreach(var pair in joints)if(pair.Key){float factor=pair.Key.name=="nose"?10:pair.Key.connectedBody==aircraft.rb || pair.Key.GetComponent<Rigidbody>()==aircraft.rb?6:3;
            pair.Key.breakForce=pair.Value.x*factor;pair.Key.breakTorque=pair.Value.y*factor;}
        Plugin.Log($"Clear of hangar at {travel:F1} m, rear={rear:F1} m. KR + H6J restored, gear={GearState}");
    }
    float runwayUntil,nextSlipReport;
    bool onRunway,airborne;
    float offGround,run,elapsed,nextRotationLog;
    void MeasureRun(bool grounded,float speed){
        if(airborne)return;
        float dt=Time.fixedDeltaTime;
        if(grounded){
            offGround=0;
            if(speed<1){onRunway=false;run=elapsed=0;return;}
            onRunway=true;run+=speed*dt;elapsed+=dt;
        }else if(onRunway && speed>30){
            offGround+=dt;
            if(offGround>=.3f){
                airborne=true;
                Plugin.Log($"Flight test liftoff: {speed*1.943844f:F1} ktn run={run*3.28084f:F0} ft elapsed={elapsed:F1} s");
            }
        }
    }
    void Taxi(){
        if(GearState!=LandingGear.GearState.LockedExtended || aircraft.rb.isKinematic)return;
        var input=aircraft.GetInputs();
        var rb=aircraft.rb;
        float limit=Mathf.Lerp(32,4,Mathf.InverseLerp(10,45,rb.linearVelocity.magnitude));
        steer=Mathf.MoveTowards(steer,Mathf.Clamp((input?.yaw??0),-1,1)*limit,95*Time.fixedDeltaTime);
        bool grounded=false,noseContact=false;
        foreach(var w in wheels){
            if(!suspension.Apply(rb,w,transform,Mathf.Max(supportedMass,rb.mass),steer,input?.brake??0,out var hit))continue;
            grounded=true;
            var velocity=rb.GetPointVelocity(hit.point);
            bool nose=w.name=="COL_82";
            noseContact|=nose;
            if(clear)rig.WheelImpact(w,hit.point,hit.normal,-Vector3.Dot(velocity,hit.normal));
            if(nose && Mathf.Abs(steer)>1 && velocity.magnitude>.5f){
                // Contact-patch lateral force already supplies the yaw moment.

                if(!steeringLogged){Plugin.Log($"Nose steering yaw={input?.yaw:F2} angle={steer:F1}");steeringLogged=true;}
            }
        }
        float groundSpeed=Vector3.ProjectOnPlane(rb.linearVelocity,Vector3.up).magnitude;
        if(!airborne && input!=null && groundSpeed>30 && Time.time>=nextRotationLog){
            nextRotationLog=Time.time+.5f;
            float elevation=Mathf.Asin(Mathf.Clamp(transform.forward.y,-1,1))*Mathf.Rad2Deg;
            float pitchRate=-Vector3.Dot(rb.angularVelocity,transform.right)*Mathf.Rad2Deg;
            Plugin.Log($"Pilot rotation {groundSpeed*1.943844f:F1} ktn stick={input.pitch:F2} nose={elevation:F1} deg rate={pitchRate:F1} deg/s gear={gear.Progress:F2} ground={grounded} noseContact={noseContact} mass={supportedMass:F0}");
        }
        if(grounded)runwayUntil=Time.time+.1f;
        MeasureRun(grounded,groundSpeed);
    }
    void Restore(){
        foreach(var pair in ignored)if(pair.own && pair.wall)Physics.IgnoreCollision(pair.own,pair.wall,false);
        ignored.Clear();
    }
    UnitPart nose,cockpit;
    ConfigurableJoint noseLock;
    bool noseBound;
    void BindNose(){
        if(noseBound)return;
        nose=aircraft.partLookup.FirstOrDefault(p=>p && p.name=="nose");
        cockpit=aircraft.partLookup.FirstOrDefault(p=>p && p.name=="cockpit");
        if(!nose || !cockpit || !nose.rb || !cockpit.rb || nose.IsDetached() || cockpit.IsDetached())return;
        if(nose.rb==cockpit.rb)return;
        noseBound=true;
        noseLock=CarrierGuard.Brace(nose.rb,cockpit.rb);
        noseHome=cockpit.transform.InverseTransformPoint(nose.transform.position);
        noseRotation=Quaternion.Inverse(cockpit.transform.rotation)*nose.transform.rotation;
        nose.OnDetach+=UnbindNose;cockpit.OnDetach+=UnbindNose;
        Plugin.Log("KR nose linked to cockpit, projection active");
    }
    void UnbindNose(UnitPart detached){
        if(nose)nose.OnDetach-=UnbindNose;
        if(cockpit)cockpit.OnDetach-=UnbindNose;
        if(noseLock)Destroy(noseLock);
        if(detached)Plugin.Log("Nose link released on native detachment: "+detached.name);
    }
    bool rescanned;
    readonly Dictionary<Joint,Vector2> joints=new Dictionary<Joint,Vector2>();
    readonly Dictionary<Rigidbody,Vector2Int> settings=new Dictionary<Rigidbody,Vector2Int>();
    void Reinforce(){
        var owned=new HashSet<Rigidbody>{aircraft.rb};
        foreach(var p in aircraft.partLookup)if(p && p.rb && !p.IsDetached())owned.Add(p.rb);
        foreach(var rb in owned){
            if(rb!=aircraft.rb)guard.Preserve(rb);
            if(!settings.ContainsKey(rb))settings.Add(rb,new Vector2Int(rb.solverIterations,rb.solverVelocityIterations));
            rb.solverIterations=Math.Max(24,rb.solverIterations);
            rb.solverVelocityIterations=Math.Max(8,rb.solverVelocityIterations);
            foreach(var j in rb.GetComponents<Joint>()){
                if(j==noseLock || !j.connectedBody || !owned.Contains(j.connectedBody) || joints.ContainsKey(j))continue;
                joints.Add(j,new Vector2(j.breakForce,j.breakTorque));
                j.breakForce=j.breakTorque=float.PositiveInfinity;
            }
        }
        BindNose();
        Plugin.Log($"Mistel stabilization: {owned.Count} bodies, {joints.Count} joints, mass={aircraft.rb.mass}");
    }
    void RestoreJoints(){
        UnbindNose(null);
        foreach(var stock in stockSteering)if(stock)steeringField.SetValue(stock,true);
        stockSteering.Clear();
        foreach(var pair in joints)if(pair.Key){pair.Key.breakForce=pair.Value.x;pair.Key.breakTorque=pair.Value.y;}
        foreach(var pair in settings)if(pair.Key){pair.Key.solverIterations=pair.Value.x;pair.Key.solverVelocityIterations=pair.Value.y;}
        joints.Clear();settings.Clear();
    }
    void OnDestroy(){
        UnloadMass();RestoreJoints();
        Restore();
        RestoreUpper();inertia.Restore();
        if(icon)Destroy(icon);if(iconTexture)Destroy(iconTexture);
        if(rubber)Destroy(rubber);if(skin)Destroy(skin);
        if(bolts){Destroy(bolts.info);Destroy(bolts);}
    }
 }
}



