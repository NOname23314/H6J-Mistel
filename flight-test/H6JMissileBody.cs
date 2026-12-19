using HarmonyLib;
using UnityEngine;

namespace Mistel3A
{
 // The released unit keeps the native ALND-4 seeker, terrain following, fusing and
 // 20 kt warhead. The airframe is the H-6J: its colliders, mass, wing area, jet thrust,
 // damage zones and control surfaces.
 [DefaultExecutionOrder(10000)]
 public sealed class H6JMissileBody:MonoBehaviour
 {
    internal static readonly System.Collections.Generic.List<H6JMissileBody> Live=new System.Collections.Generic.List<H6JMissileBody>();
    Missile missile;
    Rigidbody body;
    AirframeRig rig;
    readonly System.Collections.Generic.List<(Collider own,Collider carrier)> carrier=new System.Collections.Generic.List<(Collider,Collider)>();
    float nextLog;
    float command, alpha;
    bool wreckLogged, tailLogged;
    float speedKtn, aglFt, distNm;
    string targetName="none";
    bool reported;
    static readonly System.Reflection.FieldInfo densityField=AccessTools.Field(typeof(Missile),"airDensity");
    static readonly System.Reflection.FieldInfo inputsField=AccessTools.Field(typeof(Missile),"inputs");
    static readonly System.Reflection.FieldInfo targetField=AccessTools.Field(typeof(Missile),"target");

    public void Init(Missile source,GameObject skin,Collider[] carrierShapes){
        missile=source;body=source.rb;
        Live.Add(this);
        // Do not collide with the mothership during separation, then let it hurt us.
        foreach(var own in GetComponentsInChildren<Collider>(true))
            foreach(var shape in carrierShapes)
                if(own && shape && shape.enabled && !Physics.GetIgnoreCollision(own,shape)){
                    Physics.IgnoreCollision(own,shape,true);carrier.Add((own,shape));
                }
        // Use the complete H-6J collision set that ships in the asset bundle.
        foreach(var c in GetComponentsInChildren<Collider>(true))c.enabled=false;
        int colliders=0;
        foreach(var c in skin.GetComponentsInChildren<Collider>(true)){
            c.enabled=true;colliders++;
            if(!c.GetComponent<H6JDamageProxy>())c.gameObject.AddComponent<H6JDamageProxy>().Body=this;
        }
        body.mass=Plugin.Mass.Value;
        body.centerOfMass=Vector3.zero;
        body.ResetInertiaTensor();
        body.linearDamping=0;body.angularDamping=.05f;
        body.useGravity=true;
        body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        body.maxDepenetrationVelocity=5;
        var yieldField=AccessTools.Field(typeof(Missile),"blastYield");
        if(yieldField!=null){
            yieldField.SetValue(missile,Plugin.YieldKt.Value*1E+06f);
            missile.unitName=$"ALND-4 ({Plugin.YieldKt.Value:F0}kt)";
            Plugin.Log($"H6J missile warhead set to {Plugin.YieldKt.Value:F0} kt");
        }
        // Damage zones and control surfaces, same rig the mounted airframe uses.
        rig=skin.AddComponent<AirframeRig>();rig.InitialKg=body.mass;rig.Bind();
        // The stock cruise altitude is a sea-skimming value sized for a 6 m missile.
        var seeker=GetComponent<OpticalSeekerCruiseMissile>();
        var altitude=seeker?AccessTools.Field(typeof(OpticalSeekerCruiseMissile),"altitudeTarget"):null;
        if(altitude!=null){
            var before=(float)altitude.GetValue(seeker);
            altitude.SetValue(seeker,Mathf.Max(before,150f));
            Plugin.Log($"H6J missile cruise altitude {before:F0} -> {altitude.GetValue(seeker)} m");
        }
        Plugin.Log($"H6J missile body: {colliders} hull colliders, {rig.Count} control surfaces, mass={body.mass:F0} kg, thrust={FlightModel.Thrust:F0} N, wing={FlightModel.Wing} m2");
    }
    void OnDestroy()=>Live.Remove(this);
    void ClearCarrier(){
        foreach(var pair in carrier)
            if(pair.own && pair.carrier && pair.own.bounds.Intersects(pair.carrier.bounds))return;
        foreach(var pair in carrier)
            if(pair.own && pair.carrier)Physics.IgnoreCollision(pair.own,pair.carrier,false);
        carrier.Clear();
        Plugin.Log("H6J missile clear of carrier, collisions restored");
    }
    public float Integrity=>rig?rig.Health:1f;
    public Missile Missile=>missile;
    public float Zone(string zone)=>rig?rig.ZoneLoss(zone):0f;
    public float SpeedKtn=>speedKtn;
    public float AltitudeFt=>aglFt;
    public float DistanceNm=>distNm;
    public float Alpha=>alpha*Mathf.Rad2Deg;
    public float Command=>command;
    public string TargetName=>targetName;
    float Density(){
        if(densityField==null)return 1.2f;
        var value=(float)densityField.GetValue(missile);
        return value>0f?value:1.2f;
    }
    void FixedUpdate(){
        try{Step();}
        catch(System.Exception error){
            if(!reported){reported=true;Plugin.Log("H6J missile body failed: "+error);}
        }
    }
    // Physical impact: damage the matching zone. Only a hit on or near the target,
    // or a destroyed airframe, lets the native warhead detonate.
    public bool Crash(Vector3 normal){
        if(!rig || !missile)return false;
        var unit=targetField!=null?targetField.GetValue(missile) as Unit:null;
        var near=unit?Vector3.Distance(unit.transform.position,transform.position):float.MaxValue;
        if(near<600f || rig.Health<=.25f)return false;
        if(transform.position.y-Datum.LocalSeaY<20f)return false;
        var point=transform.position+(body?body.linearVelocity.normalized*5f:transform.forward*5f);
        rig.Hit(point,.28f);
        Plugin.Log($"H6J missile crash: integrity={rig.Health:P0} left={rig.ZoneLoss("left"):P0} right={rig.ZoneLoss("right"):P0} tail={rig.ZoneLoss("tail"):P0} nose={rig.ZoneLoss("nose"):P0}");
        return true;
    }
    void OnCollisionEnter(Collision collision){
        if(!rig || !collision.collider)return;
        if(collision.collider.transform.IsChildOf(transform))return;
        for(int i=0;i<collision.contactCount;i++){
            var c=collision.GetContact(i);
            rig.GroundVisual(c.point,c.normal,Mathf.Abs(Vector3.Dot(collision.relativeVelocity,c.normal)),c.thisCollider);
        }
        var speed=collision.relativeVelocity.magnitude;
        if(speed<15f)return;
        rig.Hit(collision.contacts.Length>0?collision.contacts[0].point:transform.position,
            Mathf.Clamp01((speed-15f)/120f)*.5f,collision.collider);
        Plugin.Log($"H6J missile impact {collision.collider.name} {speed:F0} m/s integrity={rig.Health:P0}");
    }
    void Step(){
        if(!missile || missile.disabled || !body)return;
        if(carrier.Count>0 && missile.timeSinceSpawn>2f)ClearCarrier();
        // Native StartMissile can rewrite the rigidbody mass after spawning.
        float remaining=Mathf.Max(1,Plugin.Mass.Value-rig.ShedKg);
        if(Mathf.Abs(body.mass-remaining)>1f)body.mass=remaining;
        var velocity=body.linearVelocity;
        var speed=velocity.magnitude;
        alpha=Vector3.Angle(transform.forward,velocity)*Mathf.Deg2Rad;
        var left=rig?rig.ZoneLoss("left"):0f;
        var right=rig?rig.ZoneLoss("right"):0f;
        var tail=rig?rig.ZoneLoss("tail"):0f;
        var nose=rig?rig.ZoneLoss("nose"):0f;
        var hull=rig?rig.ZoneLoss("body"):0f;
        var wreck=rig&&rig.Health<=0f;
        var tailLost=tail>=.99f;
        if(wreck&&!wreckLogged){wreckLogged=true;Plugin.Log("H6J missile airframe destroyed, no thrust or control");}
        if(tailLost&&!tailLogged){tailLogged=true;Plugin.Log("H6J missile tail lost, pitch stability gone");}
        var liftScale=Mathf.Clamp01(1f-.55f*Mathf.Max(left,right)-.25f*(left+right));
        if(wreck)liftScale*=.35f;
        var authority=wreck||tailLost?0f:Mathf.Clamp01((1f-.9f*tail)*(1f-.5f*hull));
        var extraDrag=.02f*(nose*.8f+hull*.6f+tail*.5f)+(wreck?.05f:0f);
        if(speed>2f){
            var density=Density();
            // Real lifting surfaces: wing halves, tailplane and fin, each at its own
            // local airflow, so damage and rotation produce genuine moments.
            H6JAero.Apply(body,transform,density,z=>rig?rig.ZoneLoss(z):0f);
            // Fuselage and damaged-structure drag, still on the H-6J wing area.
            var drag=extraDrag+Mathf.Clamp01(1f-liftScale)*.02f;
            body.AddForce(-velocity.normalized*(drag*density*speed*speed*.5f*FlightModel.Wing));
        }
        // Bomber thrust curve: full power low down, tapering off near the H-6J cruise speed.
        var governor=wreck?0f:Mathf.Clamp01((250f-speed)/50f)*Mathf.Clamp01(rig?rig.Health:1f);
        body.AddForce(transform.forward*FlightModel.Thrust*governor);
        var inputs=inputsField!=null?(Vector3)inputsField.GetValue(missile):Vector3.zero;
        command=inputs.magnitude;
        speedKtn=speed*1.943844f;
        // Aircraft-like rate control instead of the missile's angular-acceleration command.
        var rates=transform.InverseTransformDirection(body.angularVelocity);
        var target=new Vector3(inputs.x*12f,inputs.y*4f,inputs.z*35f)*Mathf.Deg2Rad*authority;
        var accel=(target-rates)*4f;
        body.AddRelativeTorque(Vector3.ClampMagnitude(accel,4f),ForceMode.Acceleration);
        // Losing one wing rolls the airframe towards the damaged side.
        if(left>right)body.AddRelativeTorque(new Vector3(0f,0f,-(left-right)*1.2f),ForceMode.Acceleration);
        else if(right>left)body.AddRelativeTorque(new Vector3(0f,0f,(right-left)*1.2f),ForceMode.Acceleration);
        // Without a tail nothing damps the pitch attitude: alpha diverges and it stalls away.
        if(wreck||tailLost)body.AddRelativeTorque(new Vector3(-alpha*7f*(wreck?1f:tail),0f,0f),ForceMode.Acceleration);
        if(wreck)body.AddRelativeTorque(new Vector3(0f,0f,(left-right)+Mathf.Sin(Time.time*1.7f)*.6f),ForceMode.Acceleration);
        if(rig)rig.PilotPose(inputs.z,inputs.x,inputs.y,0f,Time.fixedDeltaTime);
        var agl=transform.position.y-Datum.LocalSeaY;
        if(missile.timeSinceSpawn>2f && agl<3f){missile.Detonate(Vector3.up,false,false);return;}
        aglFt=agl*3.28084f;
        var unit=targetField!=null?targetField.GetValue(missile) as Unit:null;
        targetName=unit?unit.name:"none";
        distNm=unit?Vector3.Distance(unit.transform.position,transform.position)*.000539957f:-1f;
        if(Time.time>nextLog){
            nextLog=Time.time+10f;
            Plugin.Log($"H6J missile: {speedKtn:F0} ktn agl={aglFt:F0} ft alpha={alpha*Mathf.Rad2Deg:F1} deg cmd={command:F2} dist={(distNm<0f?"-":distNm.ToString("F1")+" nm")} hp={Integrity:P0} target={targetName}");
        }
    }
    // Bullets, blasts and fire all feed the same five zone damage model.
    internal void Absorb(float pierce,float blast,float fire,float impact){
        if(!rig)return;
        var amount=Mathf.Clamp01(pierce/400f+blast/400f+fire/400f+impact/200f);
        if(amount<=0f)return;
        var point=transform.position+transform.forward*(impact>0f?5f:0f);
        rig.Hit(point,amount,null);
        if(impact>0f)Plugin.Log($"H6J missile struck, impact={impact:F0} integrity={rig.Health:P0}");
    }
    // Linear lift with a soft stall past 15 degrees, scaled to the H-6J wing.
    static float Lift(float alpha){
        var a=Mathf.Min(alpha,Mathf.PI*.5f);
        var cl=2f*Mathf.PI*a;
        if(a>.26f)cl*=Mathf.Clamp01(1f-(a-.26f)*1.4f);
        return Mathf.Clamp(cl,-1.6f,1.6f);
    }
 }
}
