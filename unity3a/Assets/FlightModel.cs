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
    public float MountedArea=Wing,MountedDrag=5.03f;
    public float WingSupport {get;private set;}=1;
    // Blend out pilot assists when travel diverges from the nose, independent of heading.
    static float Slip(Rigidbody body,Vector3 local,bool ground){
        if(ground)return 0;
        float speed=new Vector2(local.x,local.z).magnitude;
        float beta=Mathf.Atan2(Mathf.Abs(local.x),local.z)*Mathf.Rad2Deg;
        float loss=Mathf.SmoothStep(0,1,Mathf.InverseLerp(10,65,beta))
                  *Mathf.SmoothStep(0,1,Mathf.InverseLerp(18,65,speed));
        if(loss<=0)return 0;
        float cross=local.x/Mathf.Max(1,speed);
        float load=loss*Mathf.Min(2,speed*speed/22500f);
        float side=Mathf.Clamp(local.x*.16f,-22,22);
        body.AddRelativeForce(new Vector3(-side,0,
            -Mathf.Clamp(local.z*.045f,-9,9))*load,ForceMode.Acceleration);
        body.AddRelativeTorque(new Vector3(.16f,.38f*cross,.86f*cross)*load,ForceMode.Acceleration);
        return loss;
    }
    public void MountedStep(Rigidbody body,float dt,float throttle,float roll,float pitch,float yaw,float gear,float health,float supportedMass=0,AirframeRig surfaces=null,bool runway=false){
        var t=body.transform;
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        var v=t.InverseTransformDirection(body.velocity);
#else
        var v=t.InverseTransformDirection(body.linearVelocity);
#endif
        var rates=t.InverseTransformDirection(body.angularVelocity);
        float mass=Mathf.Max(body.mass,supportedMass);
        float forward=Mathf.Max(0,v.z);
        float speed=v.magnitude;
        float alpha=Mathf.Atan2(-v.y,Mathf.Max(1,forward));
        float beta=Mathf.Atan2(v.x,Mathf.Max(.01f,v.z));
        float Ramp(float low,float high,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(low,high,x));
        float air=Ramp(12,65,speed);
        float lateral=Ramp(7,58,Mathf.Abs(beta)*Mathf.Rad2Deg);
        float stall=Ramp(13,29,Mathf.Abs(alpha)*Mathf.Rad2Deg);
        WingSupport=(1-lateral)*(1-stall);
        float flap=Mathf.Clamp01(gear)*(1-Ramp(100,158,forward));
        float left=surfaces?1-surfaces.ZoneLoss("left"):1;
        float right=surfaces?1-surfaces.ZoneLoss("right"):1;
        float fin=surfaces?1-Mathf.Max(surfaces.ZoneLoss("vertical"),surfaces.ZoneLoss("tail")):1;
        float area=MountedArea*health*(left+right)*.5f;
        // Resolve lift perpendicular to the local flight path. Only forward flow carries the wing.
        float cl=Mathf.Clamp(.075f+.29f*flap+4.1f*alpha,-1.05f,1.38f)*WingSupport;
        float lift=.56f*forward*forward*area*cl;
        var liftAxis=new Vector3(0,forward,-v.y).normalized;
        float drag=.49f*speed*speed*(MountedDrag+2.2f*gear+area*(.065f*cl*cl+.32f*stall));
        float broadside=.54f*(MountedArea*.54f+18)*v.x*Mathf.Abs(v.x);
        float reverse=Mathf.Min(0,v.z);
        float thrust=Jets.Run(throttle,dt,health);
        body.AddRelativeForce(liftAxis*lift-v.normalized*drag+
            new Vector3(-broadside*air,0,thrust+.42f*MountedArea*reverse*reverse));
        float load=Mathf.Sqrt(mass/58340f);
        float contact=runway?Mathf.Lerp(.08f,1,Ramp(60*load,85*load,forward)):1;
        float control=Ramp(17,90,forward)*health*Mathf.Lerp(.07f,1,WingSupport)*Mathf.Lerp(1,.44f,Ramp(105,230,forward));
        if(surfaces){
            surfaces.PilotPose(roll,pitch,yaw,flap,dt);
            surfaces.SurfaceForces(body,mass,control,flap*9*(1-Ramp(.06f,.18f,alpha)),contact);
        }else body.AddRelativeTorque(new Vector3(-pitch*.7f,yaw*.31f,-roll)*control,ForceMode.Acceleration);
        // Signed restoring moments remain active through the stall, even without forward flow.
        float flow=air*Mathf.Min(1.65f,speed/105);
        float cross=v.x/Mathf.Max(1,speed);
        float skew=Mathf.Clamp(beta,-1.25f,1.25f)*fin;
        float bank=(left-right)*lift*5/(mass*35);
        var moments=new Vector3(.64f*alpha*contact,skew*1.04f,cross*(.26f+.57f*lateral))*flow;
        moments.z+=bank;
        var damping=Vector3.Scale(rates,new Vector3(1.65f,1.55f,1.71f))*Mathf.Min(1.45f,flow*1.21f);
        body.AddRelativeTorque(moments-damping,ForceMode.Acceleration);
    }
    public void Step(Rigidbody body,float dt,float climb,float targetSpeed,float gear,float power,bool grounded){
#if UNITY_EDITOR && !UNITY_6000_0_OR_NEWER
        Vector3 v=body.velocity;
#else
        Vector3 v=body.linearVelocity;
#endif
        var horizontal=Vector3.ProjectOnPlane(v,Vector3.up);
        var forward=body.rotation*Vector3.forward;
        var course=horizontal.sqrMagnitude>100 ? horizontal.normalized : Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
        if(course.sqrMagnitude<.5f)course=Vector3.forward;
        float speed=horizontal.magnitude;
        float drag=(5.03f*Wing/ReferenceWing+gear*2.3f)*.36f*v.sqrMagnitude;
        float demand=targetSpeed<=0?0:Mathf.Clamp01((drag+body.mass*(targetSpeed-speed)*.22f)/Thrust);
        if(Jets==null)Jets=new TwinJet(body.mass,.55f);
        float before=Jets.Fuel;
        float thrust=Jets.Run(demand,dt,power);
        body.mass=Mathf.Max(1,body.mass-(before-Jets.Fuel));
        float gravity=Physics.gravity.magnitude;
        var local=body.transform.InverseTransformDirection(v);
        float slip=Slip(body,local,grounded);
        float airspeed=Mathf.Lerp(speed,Mathf.Max(0,local.z),slip);
        float support=Mathf.Clamp(airspeed*airspeed/(80f*80f),0,2.3f);
        float lift=Mathf.Clamp(gravity+(climb-v.y)*1.3f,0,gravity*support)*(1-slip);
        if(grounded && targetSpeed<=0)lift=0;
        float pitch=Mathf.Clamp((climb-v.y)*.9f+climb*.45f,-8,10);
        if(grounded && speed<75)pitch=0;
        var desired=Quaternion.LookRotation(course,Vector3.up)*Quaternion.Euler(-pitch,0,0);
        var err=desired*Quaternion.Inverse(body.rotation);
        err.ToAngleAxis(out float angle,out Vector3 axis);
        if(angle>180)angle-=360;
        var correction=angle==0?Vector3.zero:axis*(angle*Mathf.Deg2Rad*6);
        body.AddTorque(Vector3.ClampMagnitude(correction-body.angularVelocity*4,5)*(1-.97f*slip),ForceMode.Acceleration);
        var up=body.rotation*Vector3.up;
        body.AddForce(forward*thrust-v.normalized*drag+up*(lift*body.mass*power));
        if(grounded && targetSpeed<=0)
            body.AddForce(-Vector3.ClampMagnitude(horizontal/dt,4),ForceMode.Acceleration);
    }
 }
}
