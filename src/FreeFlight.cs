using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using State=LandingGear.GearState;

namespace Mistel3A
{
 public sealed class FreeFlight:MonoBehaviour
 {
    const float SearchRange=55560f; // 30 海里
    const float FuseRange=65f;      // 近炸引爆半径(米)

    readonly FlightModel flight=new FlightModel();
    readonly List<(Collider child,Collider parent)> ignored=new List<(Collider,Collider)>();
    Rigidbody body;
    readonly Suspension suspension=new Suspension();
    Animation animationRig;
    AnimationClip deploy,retract;
    SphereCollider[] tires;
    PhysicMaterial rubber,skin;
    public AirframeRig Rig {get;private set;}
    float health=>Rig.Health;
    float time,extension=1,lastImpact=-10,nextScan;
    bool landing,parked,detonated;
    State state=State.LockedExtended;
    readonly RaycastHit[] hits=new RaycastHit[48];

    FactionHQ ownerHQ;
    Unit targetUnit;
    Vector3[] circuit;
    int waypoint;

    void BeginCircuit(){
        var start=body.position-(Datum.origin?Datum.origin.position:Vector3.zero);
        var ahead=Vector3.ProjectOnPlane(body.velocity,Vector3.up);
        if(ahead.sqrMagnitude<1)ahead=Vector3.ProjectOnPlane(transform.forward,Vector3.up);
        ahead=ahead.sqrMagnitude<.01f?Vector3.forward:ahead.normalized;
        var right=Vector3.Cross(Vector3.up,ahead);
        circuit=new Vector3[12];
        for(int i=0;i<circuit.Length;i++){
            float angle=2*Mathf.PI*(i+1)/circuit.Length;
            circuit[i]=start+6000*(ahead*Mathf.Sin(angle)+right*(1-Mathf.Cos(angle)));
        }
        waypoint=0;
    }
    Vector3 CircuitHeading(){
        var here=body.position-(Datum.origin?Datum.origin.position:Vector3.zero);
        var leg=Vector3.ProjectOnPlane(circuit[waypoint]-here,Vector3.up);
        if(leg.sqrMagnitude<500*500){
            waypoint=(waypoint+1)%circuit.Length;
            leg=Vector3.ProjectOnPlane(circuit[waypoint]-here,Vector3.up);
        }
        // Arcade steering for the practice scene only.
        var velocity=Vector3.ProjectOnPlane(body.velocity,Vector3.up);
        var heading=leg.normalized;
        body.AddForce(Vector3.ClampMagnitude(heading*velocity.magnitude-velocity,24f),ForceMode.Acceleration);
        return heading;
    }

    public void Init(Vector3 speed,Vector3 spin,float mass,Collider[] carrier,PhysicMaterial tireMaterial,float initialExtension=1,FlightModel.TwinJet engines=null,Aircraft carrierAircraft=null){
        flight.Jets=engines??new FlightModel.TwinJet(mass,.55f);
        bool practice=Plugin.PracticeCircuit?.Value==true;
        if(!practice && carrierAircraft){
            ownerHQ=carrierAircraft.NetworkHQ;
            var list=carrierAircraft.weaponManager?.GetTargetList();
            if(list!=null && list.Count>0)targetUnit=list[0];
        }
        gameObject.name="H6J Independent";
        animationRig=GetComponentInChildren<Animation>();
        animationRig.Stop();
        deploy=animationRig.GetClip("GearDeploy");retract=animationRig.GetClip("GearRetract");
        extension=initialExtension; state=extension==1?State.LockedExtended:extension==0?State.LockedRetracted:State.Retracting;
        deploy.SampleAnimation(animationRig.gameObject,deploy.length*extension);
        Rig=gameObject.AddComponent<AirframeRig>();Rig.Bind();
        tires=GetComponentsInChildren<SphereCollider>();
        suspension.Bind(transform);
        rubber=tireMaterial;
        skin=new PhysicMaterial("H6J hull"){bounciness=0,bounceCombine=PhysicMaterialCombine.Minimum,dynamicFriction=.65f};
        foreach(var box in GetComponentsInChildren<BoxCollider>())box.sharedMaterial=skin;
        foreach(var wheel in tires){wheel.sharedMaterial=rubber;wheel.enabled=extension==1;}
        body=gameObject.AddComponent<Rigidbody>();
        body.mass=mass;body.useGravity=true;body.maxDepenetrationVelocity=2;body.solverVelocityIterations=6;body.centerOfMass=Vector3.zero;
        body.interpolation=RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        body.maxAngularVelocity=Mathf.Max(body.maxAngularVelocity,spin.magnitude);
        body.velocity=speed;body.angularVelocity=spin;
        if(practice)BeginCircuit();
        foreach(var c in GetComponentsInChildren<Collider>())
            foreach(var other in carrier)
                if(other && other.enabled && other.gameObject.activeInHierarchy && !Physics.GetIgnoreCollision(c,other)){
                    Physics.IgnoreCollision(c,other,true);ignored.Add((c,other));
                }
        if(Datum.origin)transform.SetParent(Datum.origin,true);
        Plugin.Log($"H6J independent mass={body.mass} fuel={flight.Jets.Fuel} v={speed}, spin={spin}, initialTarget={targetUnit?.name}");
    }

    void ScanTarget(){
        if(targetUnit && !targetUnit.disabled){
            float d=Vector3.Distance(body.position,targetUnit.transform.position);
            if(d<=SearchRange*1.2f)return;
        }
        targetUnit=null;
        float best=SearchRange;
        foreach(var u in UnitRegistry.allUnits){
            if(!u || u.disabled || u.NetworkHQ==null)continue;
            if(ownerHQ && u.NetworkHQ==ownerHQ)continue;
            float d=Vector3.Distance(body.position,u.transform.position);
            if(d<best){best=d;targetUnit=u;}
        }
        if(targetUnit)Plugin.Log($"H6J radar locked: {targetUnit.name} dist={best:F0}m");
    }

    void Detonate(Vector3 point){
        if(detonated)return;
        detonated=true;
        Plugin.Log($"H6J warhead detonating at {point}");
        try{
            var missiles=Resources.FindObjectsOfTypeAll<Missile>();
            var prefab=missiles.FirstOrDefault(m=>m && m.name.IndexOf("CruiseMissile20kt",StringComparison.OrdinalIgnoreCase)>=0)
                ?? missiles.FirstOrDefault(m=>m && m.name.IndexOf("CruiseMissile",StringComparison.OrdinalIgnoreCase)>=0);
            if(prefab){
                var nuke=Instantiate(prefab,point,transform.rotation);
                var detonate=AccessTools.Method(nuke.GetType(),"Detonate")
                    ?? AccessTools.Method(nuke.GetType(),"Explode")
                    ?? AccessTools.Method(typeof(Missile),"Detonate");
                if(detonate!=null){
                    var ps=detonate.GetParameters();
                    var args=new object[ps.Length];
                    for(int i=0;i<ps.Length;i++)args[i]=ps[i].HasDefaultValue?ps[i].DefaultValue:null;
                    detonate.Invoke(nuke,args);
                }else{
                    foreach(var comp in nuke.GetComponentsInChildren<MonoBehaviour>(true)){
                        if(!comp)continue;
                        var m=AccessTools.Method(comp.GetType(),"Detonate")??AccessTools.Method(comp.GetType(),"Explode");
                        if(m!=null){
                            var ps=m.GetParameters();
                            var args=new object[ps.Length];
                            for(int i=0;i<ps.Length;i++)args[i]=ps[i].HasDefaultValue?ps[i].DefaultValue:null;
                            m.Invoke(comp,args);
                            break;
                        }
                    }
                }
            }
        }catch(Exception ex){
            Plugin.Log("H6J detonate fallback: "+ex.Message);
        }
        Destroy(gameObject);
    }

    void Separation(){
        if(ignored.Count==0 || time<1.5f)return;
        foreach(var p in ignored)
            if(p.child && p.child.enabled && p.parent && p.parent.enabled &&
               p.child.bounds.Intersects(p.parent.bounds))return;
        foreach(var p in ignored)
            if(p.child && p.parent)Physics.IgnoreCollision(p.child,p.parent,false);
        ignored.Clear();
        Plugin.Log("H6J clear of carrier");
    }
    float Clearance(){
        int n=Physics.RaycastNonAlloc(body.position,Vector3.down,hits,1500,~0,QueryTriggerInteraction.Ignore);
        float distance=1500;
        for(int i=0;i<n;i++)
            if(hits[i].rigidbody!=body && !hits[i].transform.IsChildOf(transform))
                distance=Mathf.Min(distance,hits[i].distance);
        return distance-3.323833f;
    }
    void Gear(bool down,float dt){
        if((down && extension==1)||(!down && extension==0))return;
        var clip=down?deploy:retract;
        extension=Mathf.MoveTowards(extension,down?1:0,dt/clip.length);
        state=extension==1?State.LockedExtended:extension==0?State.LockedRetracted:
            down?State.Extending:State.Retracting;
        clip.SampleAnimation(animationRig.gameObject,(down?extension:1-extension)*clip.length);
        foreach(var wheel in tires)wheel.enabled=state==State.LockedExtended;
        if(extension==1)foreach(var pair in ignored)
            if(pair.child && pair.parent && pair.parent.enabled)Physics.IgnoreCollision(pair.child,pair.parent,true);
    }
    void FixedUpdate()=>Tick(Time.fixedDeltaTime);
    public void Tick(float dt){
        if(!body || detonated)return;

        time+=dt;
        Separation();
        if(health<=0)return;
        float agl=Clearance();
        bool ground=false;
        if(state==State.LockedExtended)
            foreach(var w in tires)ground|=suspension.Apply(body,w,transform,body.mass,0,parked?1:0,out _);
        suspension.Animate(transform.up,state==State.LockedExtended,dt);
        if(landing && ground)parked=true;
        Gear(landing || agl<12 || (extension==1 && agl<20),dt);

        Vector3? guideDir=null;
        if(circuit!=null){
            if(!landing && !parked && !ground && time>2.5f && flight.Jets.Fuel>0)
                guideDir=CircuitHeading();
        }else if(!landing && !parked && time>2.5f){
            if(time>=nextScan){nextScan=time+.25f;ScanTarget();}
            if(targetUnit && !targetUnit.disabled){
                Vector3 tPos=targetUnit.transform.position;
                float dist=Vector3.Distance(body.position,tPos);
                if(dist<=FuseRange){Detonate(tPos);return;}
                Vector3 tVel=targetUnit.rb?targetUnit.rb.velocity:Vector3.zero;
                float tGo=Mathf.Clamp(dist/Mathf.Max(body.velocity.magnitude,120f),0f,15f);
                Vector3 aimPos=tPos+tVel*tGo;
                if(agl<60 && aimPos.y<body.position.y && dist>400f)aimPos.y=body.position.y+15f;
                guideDir=(aimPos-body.position).normalized;
            }
        }

        float climb=0,target=FlightModel.Cruise;
        if(landing){
            target=parked?0:90;
            climb=parked?0:-Mathf.Clamp(agl*.09f,.7f,9);
        }else if(agl<30)climb=6;
        else if(time<2.5f)climb=-4;
        else if(guideDir.HasValue)climb=guideDir.Value.y*FlightModel.Cruise;

        var rates=transform.InverseTransformDirection(body.angularVelocity);
        Rig.Drive(transform.right.y-rates.z,(climb-body.velocity.y)*.12f+rates.x,-rates.y,extension);
        flight.Step(body,dt,climb,target,extension,health,ground,guideDir);
    }
    public void SetLanding(bool value){
        if(!value && landing && circuit!=null)BeginCircuit();
        landing=value;parked=false;
    }
    public System.Func<bool> ShowFlight;
    public string FlightStatus(){
        string tgt=targetUnit&&!targetUnit.disabled?$"   TGT {targetUnit.name} {Vector3.Distance(body.position,targetUnit.transform.position)/1000f:F1}km":"   SEEK 30NM";
        var mode=health<=0?"WRECK":parked?"ROLLOUT":landing?"LANDING":targetUnit?"GUIDED":flight.Jets.Fuel<=0?"GLIDE":"CRUISE";
        if(circuit!=null)tgt=mode=="CRUISE"?$"   PRACTICE WP {waypoint+1}/{circuit.Length}":"   PRACTICE";
        return $"H-6J   {mode}   {body.velocity.magnitude*3.6f:F0} km/h   FUEL {flight.Jets.Fuel:F0} kg   GEAR {extension:P0}{tgt}";
    }
    void OnGUI(){
        if(body && ShowFlight!=null && ShowFlight())
            GUI.Label(new Rect(18,Screen.height-83,Mathf.Min(760,Screen.width-36),25),FlightStatus());
        var e=Event.current;
        if(e.type!=EventType.KeyDown || !e.alt || health<=0)return;
        if(e.keyCode==KeyCode.L){SetLanding(true);Plugin.Log("H6J: descend and roll out");}
        else if(e.keyCode==KeyCode.T){SetLanding(false);Plugin.Log("H6J: take off / cruise");}
    }
    public static float ContactDamage(float normalSpeed,bool tire){
        return Mathf.Clamp01((normalSpeed-(tire?4f:1f))/12f);
    }
    public void Impact(Vector3 point,Vector3 normal,float speed,Collider shape){
        bool tire=shape is SphereCollider && state==State.LockedExtended;
        if(circuit==null && !landing && !tire && time>2.5f && (targetUnit || speed>25f)){Detonate(point);return;}
        float damage=ContactDamage(speed,tire);
        if(!tire && normal.y>.45f && Vector3.ProjectOnPlane(body.velocity,normal).sqrMagnitude>900)
            damage=1;
        if(health>0 && damage>0 && (time-lastImpact>.25f || damage>=1)){
            Rig.Hit(point,damage,shape);lastImpact=time;
            if(damage>=1 || (!tire && normal.y>.45f && speed>4))Rig.Wreck();
            Plugin.Log($"H6J impact {shape.name} {speed:F1} m/s integrity={health:P0}");
        }
        if(health<=0){
            float rebound=Vector3.Dot(body.velocity,normal);
            if(rebound>0)body.velocity-=normal*rebound;
            body.angularDrag=3;body.maxDepenetrationVelocity=.6f;
        }
    }
    void OnCollisionEnter(Collision collision){
        if(collision.contactCount==0)return;
        var hit=collision.GetContact(0);
        float speed=-1;
        for(int i=0;i<collision.contactCount;i++){
            var c=collision.GetContact(i);
            float v=Mathf.Abs(Vector3.Dot(collision.relativeVelocity,c.normal));
            if(v>speed){speed=v;hit=c;}
        }
        Impact(hit.point,hit.normal,speed,hit.thisCollider);
    }
    void OnCollisionStay(Collision collision){
        if(health<=0 && collision.contactCount>0){
            var hit=collision.GetContact(0);
            Impact(hit.point,hit.normal,0,hit.thisCollider);
        }
    }
    void OnDestroy(){if(rubber)Destroy(rubber);if(skin)Destroy(skin);}
 }
}
