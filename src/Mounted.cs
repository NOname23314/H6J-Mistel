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
        ShowBracket();
        rig=assembly.transform.Find("H6J").gameObject.AddComponent<AirframeRig>();rig.Bind();suspension.Bind(rig.transform);rig.Protected=true;DamageRegion.Attach(rig,a);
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
        bolt=gameObject.AddComponent<Bolt>();
        bolt.Owner=this;bolt.info=bolts.info;bolt.ammo=1;bolt.Rearmable=false;
        var set=new HardpointSet{name=Plugin.Label,weaponOptions=new List<WeaponMount>{bolts},
            precludingHardpointSets=new List<byte>(),hardpoints=new List<Hardpoint>{hp}};
        boltSet=set;wm.hardpointSets=new[]{set};
        wm.HardpointsIndexes.Clear(); wm.HardpointsIndexes[0]=new List<Weapon>();
        aircraft.loadout=new Loadout{weapons=new List<WeaponMount>{null}};
    }
    internal void EnsureStation(WeaponManager wm){
        if(Released || !bolt || !aircraft || wm!=aircraft.weaponManager)return;
        if(aircraft.weaponStations.Any(s=>s.Weapons.Contains(bolt)))return;
        boltSet.weaponMount=bolts;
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
        var free=Instantiate(Plugin.Free,pose.position,pose.rotation);
        var plane=free.AddComponent<FreeFlight>();
        plane.Init(rb.velocity,rb.angularVelocity,payload,upper,rubber,gear.Progress,engines.Jets);
        plane.ShowFlight=()=>Plugin.ShowFlight.Value && CombatHUD.i && aircraft && CombatHUD.i.aircraft==aircraft;
        plane.Rig.CopyFrom(rig);DamageRegion.Attach(plane.Rig,null);
        rubber=null;
        Routing=false;Released=true;
        enabled=false;
        Restore();
        foreach(var c in hull)c.enabled=false;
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
        aircraft.SetGear(false);
        Plugin.Log("Mistel released: independent body "+free.GetInstanceID()+" KR mass "+rb.mass);
        return true;
    }
    void AddWing(int side){
        var go=new GameObject("MistelWing"+side);
        go.SetActive(false);
        go.transform.SetParent(assembly.transform.Find("H6J"),false);
        go.transform.localPosition=new Vector3(side*8,-.2f,-1.044f);
        var wing=go.AddComponent<AeroPart>();
        wing.parentUnit=aircraft;
        wings.Add(wing);wing.mass=payload*.5f;
        wing.dragArea=Plugin.Drag.Value*.5f;
        wing.SetWingArea(Plugin.Area.Value*.5f);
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
    void GroundWreck(Vector3 normal){
        if(!wreck){
            wreck=true;
            AirframeRig.Settle(aircraft.rb,normal);
            rig.Wreck();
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
            if(speed>peak){hit=c;peak=speed;}
        }
        if(peak<=0)return;
        bool tire=hit.thisCollider is SphereCollider;
        bool lower=hit.thisCollider.transform.IsChildOf(rig.transform);
        bool severe=peak>=(tire?16:10) || (lower && !tire && peak>4 && hit.thisCollider.name.StartsWith("COL_Body"));
        if(hit.normal.y>.35f && (severe || wreck || rig.Health<=0)){
            GroundWreck(hit.normal);return;
        }
        if(wreck || !lower || Time.time-lastImpact<.25f)return;
        float damage=FreeFlight.ContactDamage(peak,tire);
        if(damage<=0)return;
        rig.Hit(hit.point,damage,hit.thisCollider);lastImpact=Time.time;
        if(rig.Health<=0 && hit.normal.y>.35f)GroundWreck(hit.normal);
    }
    void RestoreUpper()=>upper=guard.Restore(upper);
    void FixedUpdate(){
        if(!assembly || !aircraft)return;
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
        if(controls!=null && applied && !aircraft.rb.isKinematic && rig.Health>0){
            engines.MountedStep(aircraft.rb,Time.fixedDeltaTime,controls.throttle,controls.roll,controls.pitch,controls.yaw,gear.Progress,rig.Health,supportedMass);
            FuelMass();
        }
        if(controls!=null)rig.Drive(controls.roll,controls.pitch,controls.yaw,gear.Progress);
        foreach(var wing in wings)if(wing)wing.SetWingArea(Plugin.Area.Value*.5f*rig.Health);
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
        foreach(var c in wheels){c.isTrigger=false;if(c.enabled)ExcludeCarrier(c);}
        Restore();clear=true;rig.Protected=false;
        foreach(var pair in joints)if(pair.Key){float factor=pair.Key.name=="nose"?10:pair.Key.connectedBody==aircraft.rb || pair.Key.GetComponent<Rigidbody>()==aircraft.rb?6:3;
            pair.Key.breakForce=pair.Value.x*factor;pair.Key.breakTorque=pair.Value.y*factor;}
        Plugin.Log($"Clear of hangar at {travel:F1} m, rear={rear:F1} m. KR + H6J restored, gear={GearState}");
    }
    void Taxi(){
        if(GearState!=LandingGear.GearState.LockedExtended || aircraft.rb.isKinematic)return;
        var input=aircraft.GetInputs();
        var rb=aircraft.rb;
        float limit=Mathf.Lerp(32,4,Mathf.InverseLerp(10,45,rb.velocity.magnitude));
        steer=Mathf.MoveTowards(steer,Mathf.Clamp((input?.yaw??0),-1,1)*limit,95*Time.fixedDeltaTime);
        foreach(var w in wheels){
            if(!suspension.Apply(rb,w,transform,Mathf.Max(supportedMass,rb.mass),steer,input?.brake??0,out var hit))continue;
            var velocity=rb.GetPointVelocity(hit.point);
            bool nose=w.name=="COL_82";
            if(nose && Mathf.Abs(steer)>1 && velocity.magnitude>.5f){
                // Contact-patch lateral force already supplies the yaw moment.

                if(!steeringLogged){Plugin.Log($"Nose steering yaw={input?.yaw:F2} angle={steer:F1}");steeringLogged=true;}
            }
        }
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
        nose.onPartDetached+=UnbindNose;cockpit.onPartDetached+=UnbindNose;
        Plugin.Log("KR nose linked to cockpit, projection active");
    }
    void UnbindNose(UnitPart detached){
        if(nose)nose.onPartDetached-=UnbindNose;
        if(cockpit)cockpit.onPartDetached-=UnbindNose;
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










