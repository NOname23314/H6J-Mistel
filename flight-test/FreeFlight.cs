#if !UNITY_EDITOR
using PhysicMaterial = UnityEngine.PhysicsMaterial;
using PhysicMaterialCombine = UnityEngine.PhysicsMaterialCombine;
#endif
using System.Collections.Generic;
using UnityEngine;
using State=LandingGear.GearState;
namespace Mistel3A
{
 public sealed class FreeFlight:MonoBehaviour
 {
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
    float time,extension=1,lastImpact=-10;
    bool landing,parked;
    State state=State.LockedExtended;
    readonly RaycastHit[] hits=new RaycastHit[48];
    public void Init(Vector3 speed,Vector3 spin,float mass,Collider[] carrier,PhysicMaterial tireMaterial,float initialExtension=1,FlightModel.TwinJet engines=null){
        flight.Jets=engines??new FlightModel.TwinJet(mass,.55f);
        gameObject.name="H6J Independent";
        animationRig=GetComponentInChildren<Animation>();
        animationRig.Stop();
        deploy=animationRig.GetClip("GearDeploy");retract=animationRig.GetClip("GearRetract");
        extension=initialExtension; state=extension==1?State.LockedExtended:extension==0?State.LockedRetracted:State.Retracting;
        deploy.SampleAnimation(animationRig.gameObject,deploy.length*extension);
        Rig=gameObject.AddComponent<AirframeRig>();Rig.InitialKg=mass;Rig.Bind();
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
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        body.velocity=speed;body.angularVelocity=spin;
#else
        body.linearVelocity=speed;body.angularVelocity=spin;
#endif
        foreach(var c in GetComponentsInChildren<Collider>())
            foreach(var other in carrier)
                if(other && other.enabled && other.gameObject.activeInHierarchy && !Physics.GetIgnoreCollision(c,other)){
                    Physics.IgnoreCollision(c,other,true);ignored.Add((c,other));
                }
        // Datum is the game's floating world root. Keep world pose on reparenting.
        if(Datum.origin)transform.SetParent(Datum.origin,true);
        Plugin.Log($"H6J independent mass={body.mass} fuel={flight.Jets.Fuel} v={speed}, spin={spin}");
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
        // Unity drops ignored pairs when a collider is deactivated.
        if(extension==1)foreach(var pair in ignored)
            if(pair.child && pair.parent && pair.parent.enabled)Physics.IgnoreCollision(pair.child,pair.parent,true);
    }
    void FixedUpdate()=>Tick(Time.fixedDeltaTime);
    public void Tick(float dt){
        if(!body)return;

        time+=dt;
        Separation();
        if(health<=0)return;
        float agl=Clearance();
        bool ground=false;
        if(state==State.LockedExtended)
            foreach(var w in tires)if(suspension.Apply(body,w,transform,body.mass,0,parked?1:0,out var contact)){
                ground=true;
                Rig.WheelImpact(w,contact.point,contact.normal,-Vector3.Dot(body.GetPointVelocity(contact.point),contact.normal));
            }
        suspension.Animate(transform.up,state==State.LockedExtended,dt);
        if(landing && ground)parked=true;
        Gear(landing || agl<12 || (extension==1 && agl<20),dt);
        float climb=0,target=FlightModel.Cruise;
        if(landing){
            target=parked?0:90;
            climb=parked?0:-Mathf.Clamp(agl*.09f,.7f,9);
        }else if(agl<30)climb=6;
        else if(time<2.5f)climb=-4;
        var rates=transform.InverseTransformDirection(body.angularVelocity);
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        Rig.Drive(transform.right.y-rates.z,(climb-body.velocity.y)*.12f+rates.x,-rates.y,extension);
#else
        Rig.Drive(transform.right.y-rates.z,(climb-body.linearVelocity.y)*.12f+rates.x,-rates.y,extension);
#endif
        Rig.Exhaust(flight.Jets.LeftRPM,flight.Jets.RightRPM);
        flight.Step(body,dt,climb,target,extension,health,ground);
    }
    public void SetLanding(bool value){landing=value;parked=false;}
    public System.Func<bool> ShowFlight;
    public string FlightStatus(){
        var mode=health<=0?"WRECK":parked?"ROLLOUT":landing?"LANDING":flight.Jets.Fuel<=0?"GLIDE":"CRUISE";
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        return $"H-6J   {mode}   {body.velocity.magnitude*3.6f:F0} km/h   FUEL {flight.Jets.Fuel:F0} kg   GEAR {extension:P0}";
#else
        return $"H-6J   {mode}   {body.linearVelocity.magnitude*3.6f:F0} km/h   FUEL {flight.Jets.Fuel:F0} kg   GEAR {extension:P0}";
#endif
    }
    void OnGUI(){
        if(body && ShowFlight!=null && ShowFlight())
            GUI.Label(new Rect(18,Screen.height-83,Mathf.Min(640,Screen.width-36),25),FlightStatus());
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
        float damage=ContactDamage(speed,tire);
        // A gear-up runway slide must not restart the low-altitude climb controller.
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        if(!tire && normal.y>.45f && Vector3.ProjectOnPlane(body.velocity,normal).sqrMagnitude>900)
#else
        if(!tire && normal.y>.45f && Vector3.ProjectOnPlane(body.linearVelocity,normal).sqrMagnitude>900)
#endif
            damage=1;
        if(health<=0 && speed>=19)Rig.Wreck();
        if(health>0 && damage>0 && (time-lastImpact>.25f || damage>=1)){
            Rig.Hit(point,damage,shape);lastImpact=time;
            if(damage>=1 || (!tire && normal.y>.45f && speed>4))Rig.Wreck(speed>=19);
            Plugin.Log($"H6J impact {shape.name} {speed:F1} m/s integrity={health:P0}");
        }
        if(health<=0){
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
            float rebound=Vector3.Dot(body.velocity,normal);
#else
            float rebound=Vector3.Dot(body.linearVelocity,normal);
#endif
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
            if(rebound>0)body.velocity-=normal*rebound;
#else
            if(rebound>0)body.linearVelocity-=normal*rebound;
#endif
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
            body.angularDrag=3;body.maxDepenetrationVelocity=.6f;
#else
            body.angularDamping=3;body.maxDepenetrationVelocity=.6f;
#endif
        }
    }
    void OnCollisionEnter(Collision collision){
        if(collision.contactCount==0)return;
        var hit=collision.GetContact(0);
        float speed=-1;
        for(int i=0;i<collision.contactCount;i++){
            var c=collision.GetContact(i);
            float v=Mathf.Abs(Vector3.Dot(collision.relativeVelocity,c.normal));
            Rig?.GroundVisual(c.point,c.normal,v,c.thisCollider);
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
