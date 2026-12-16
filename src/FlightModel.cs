using UnityEngine;
namespace Mistel3A
{
 // Local game physics. Speeds and forces use the Phase 1 FastBomber1 reference.
 public sealed class FlightModel
 {
    public const float Cruise=250f, Wing=129.37f, ReferenceWing=150f;
    public const float Thrust=4*45000f*Wing/ReferenceWing;
    public sealed class TwinJet {
        public float LeftFuel,RightFuel,LeftRPM,RightRPM;
        public float Fuel=>LeftFuel+RightFuel;
        public float Burned {get;private set;}
        public TwinJet(float mass,float rpm=0){
            LeftFuel=RightFuel=Mathf.Min(4000,mass*.12f);
            LeftRPM=RightRPM=rpm;
        }
        static float Engine(ref float rpm,ref float fuel,float throttle,float dt){
            rpm=Mathf.MoveTowards(rpm,fuel>0?throttle:0,dt*.48f);
            if(fuel<=0)return 0;
            float amount=Mathf.Min(fuel,rpm*dt*1.65f);
            fuel-=amount;
            return rpm*Thrust*.5f;
        }
        public float Run(float throttle,float dt,float health){
            float demand=Mathf.Clamp01(throttle)*Mathf.Clamp01(health);
            float before=Fuel;
            var thrust=Engine(ref LeftRPM,ref LeftFuel,demand,dt)+Engine(ref RightRPM,ref RightFuel,demand,dt);
            Burned+=before-Fuel;
            return thrust*health;
        }
    }
    public TwinJet Jets;
    // Supplement the native AeroParts only while the pilot controls the combined aircraft.
    Vector3 stick;
    public void MountedStep(Rigidbody body,float dt,float throttle,float roll,float pitch,float yaw,float gear,float health,float supportedMass=0){
        var t=body.transform;
        var v=t.InverseTransformDirection(body.velocity);
        var rates=t.InverseTransformDirection(body.angularVelocity);
        float speed=Mathf.Max(0,v.z);
        float mass=Mathf.Max(body.mass,supportedMass);
        float thrust=Jets.Run(throttle,dt,health);
        float authority=Mathf.SmoothStep(0,1,Mathf.InverseLerp(15,87,speed));
        float highSpeed=Mathf.SmoothStep(0,1,Mathf.InverseLerp(110,235,speed));
        float incidence=Mathf.Atan2(-v.y,Mathf.Max(1,speed))*Mathf.Rad2Deg;
        float attached=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(13,25,Mathf.Abs(incidence)));
        float deploy=Mathf.Clamp01(gear)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(105,165,speed)));
        float lift=deploy*Mathf.Min(1,speed*speed/(84*84))*attached*health;
        float drag=gear*Mathf.Min(3,speed*speed/10000f)*health;
        body.AddRelativeForce(new Vector3(-Mathf.Clamp(v.x*.32f,-4,4)*authority*mass*health,
            lift*mass*2.4f,thrust-mass*drag*.32f));
        var input=new Vector3(-pitch,yaw,-roll);
        stick=Vector3.MoveTowards(stick,input,dt*8);
        var response=Vector3.Scale(stick,new Vector3(.76f,.32f,1.28f));
        response*=Mathf.Lerp(1,.56f,highSpeed)*Mathf.Lerp(.4f,1,attached);
        var damping=Vector3.Scale(rates,new Vector3(1.65f,1.4f,1.55f));
        body.AddRelativeTorque(Vector3.ClampMagnitude(response-damping,1.65f)*authority*health,ForceMode.Acceleration);
    }
    public void Step(Rigidbody body,float dt,float climb,float targetSpeed,float gear,float power,bool grounded,Vector3? desiredDirection=null){
        Vector3 v=body.velocity;
        var horizontal=Vector3.ProjectOnPlane(v,Vector3.up);
        var forward=body.rotation*Vector3.forward;
        var course=horizontal.sqrMagnitude>100 ? horizontal.normalized : Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
        if(desiredDirection.HasValue){
            var flat=Vector3.ProjectOnPlane(desiredDirection.Value,Vector3.up);
            if(flat.sqrMagnitude>.001f)course=flat.normalized;
        }
        if(course.sqrMagnitude<.5f)course=Vector3.forward;
        float speed=horizontal.magnitude;
        float drag=(5.03f*Wing/ReferenceWing+gear*2.3f)*.36f*v.sqrMagnitude;
        float demand=targetSpeed<=0?0:Mathf.Clamp01((drag+body.mass*(targetSpeed-speed)*.22f)/Thrust);
        if(Jets==null)Jets=new TwinJet(body.mass,.55f);
        float before=Jets.Fuel;
        float thrust=Jets.Run(demand,dt,power);
        body.mass=Mathf.Max(1,body.mass-(before-Jets.Fuel));
        float gravity=Physics.gravity.magnitude;
        float support=Mathf.Clamp(speed*speed/(80f*80f),0,2.3f);
        float lift=Mathf.Clamp(gravity+(climb-v.y)*1.3f,0,gravity*support);
        if(grounded && targetSpeed<=0)lift=0;
        float pitch=Mathf.Clamp((climb-v.y)*.9f+climb*.45f,-8,10);
        if(desiredDirection.HasValue && !grounded){
            float targetPitch=Mathf.Asin(Mathf.Clamp(desiredDirection.Value.normalized.y,-.95f,.95f))*Mathf.Rad2Deg;
            pitch=Mathf.Clamp(targetPitch,-55f,35f);
        }else if(grounded && speed<75)pitch=0;
        var desired=Quaternion.LookRotation(course,Vector3.up)*Quaternion.Euler(-pitch,0,0);
        var err=desired*Quaternion.Inverse(body.rotation);
        err.ToAngleAxis(out float angle,out Vector3 axis);
        if(angle>180)angle-=360;
        float gain=desiredDirection.HasValue?10f:6f;
        float maxTorque=desiredDirection.HasValue?12f:5f;
        var correction=angle==0?Vector3.zero:axis*(angle*Mathf.Deg2Rad*gain);
        body.AddTorque(Vector3.ClampMagnitude(correction-body.angularVelocity*4,maxTorque),ForceMode.Acceleration);
        var up=body.rotation*Vector3.up;
        body.AddForce(forward*thrust-v.normalized*drag+up*(lift*body.mass*power));
        if(grounded && targetSpeed<=0)
            body.AddForce(-Vector3.ClampMagnitude(horizontal/dt,4),ForceMode.Acceleration);
    }
 }
}
