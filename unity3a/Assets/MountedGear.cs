using UnityEngine;
using System.Collections.Generic;
using State=LandingGear.GearState;
namespace Mistel3A
{
 public sealed class MountedGear
 {
    readonly Animation rig;
    readonly AnimationClip deploy,retract;
    readonly SphereCollider[] wheels;
    float progress=1;
    bool down=true;
    public State StateNow {get; private set;}=State.LockedExtended;
    public float Progress=>progress;
    public MountedGear(Animation rig,SphereCollider[] wheels){
        this.rig=rig;this.wheels=wheels;
        deploy=rig.GetClip("GearDeploy");retract=rig.GetClip("GearRetract");
        rig.Stop();deploy.SampleAnimation(rig.gameObject,deploy.length);
    }
    public void Request(bool extend){
        down=extend;
        Tick(0);
    }
    public void Tick(float dt){
        var clip=down?deploy:retract;
        progress=Mathf.MoveTowards(progress,down?1:0,dt/clip.length);
        StateNow=down?(progress>=1?State.LockedExtended:State.Extending):
                      (progress<=0?State.LockedRetracted:State.Retracting);
        clip.SampleAnimation(rig.gameObject,(down?progress:1-progress)*clip.length);
        foreach(var w in wheels)w.enabled=StateNow==State.LockedExtended;
    }
    public static Vector3 GroundForce(Vector3 forward,Vector3 normal,Vector3 velocity,float steer,float brake,bool nose){
        var rolling=Vector3.ProjectOnPlane(forward,normal).normalized;
        if(nose)rolling=Quaternion.AngleAxis(steer,normal)*rolling;
        var right=Vector3.Cross(normal,rolling);
        var lateral=-Vector3.Dot(velocity,right)*right*(nose?6f:4f);
        float speed=Vector3.Dot(velocity,rolling);
        var braking=-rolling*(Mathf.Clamp(speed*3,-.32f,.32f)+Mathf.Clamp(speed*9,-9,9)*Mathf.Clamp01(brake));
        return Vector3.ClampMagnitude(lateral+braking,nose?8:10)/3;
    }
 }

 public sealed class TaxiInertia {
    Rigidbody body;
    Vector3 tensor,center;
    Quaternion orientation;
    bool autoTensor,autoCenter;
    public void Capture(Rigidbody rb){
        body=rb;
        autoTensor=rb.automaticInertiaTensor;autoCenter=rb.automaticCenterOfMass;
        tensor=rb.inertiaTensor;orientation=rb.inertiaTensorRotation;center=rb.centerOfMass;
    }
    public void Hold(){
        if(!body)return;
        body.centerOfMass=center;
        body.inertiaTensorRotation=orientation;
        body.inertiaTensor=tensor+new Vector3(40,75,35)*body.mass;
    }
    public void Restore(){
        if(!body)return;
        if(autoCenter)body.ResetCenterOfMass();else body.centerOfMass=center;
        if(autoTensor)body.ResetInertiaTensor();
        else {body.inertiaTensorRotation=orientation;body.inertiaTensor=tensor;}
        body=null;
    }
 }
 public sealed class Suspension {
    // The sphere is the mechanical stop. Leave room for spring compression.
    const float Travel=.16f;
    readonly System.Collections.Generic.HashSet<SphereCollider> prepared=new System.Collections.Generic.HashSet<SphereCollider>();
    readonly RaycastHit[] hits=new RaycastHit[48];
    // The FBX armature uses local +Y from each pin to the other pin.
    sealed class Linkage {
        readonly Transform root,cart,lower,upper,barrel,rod;
        readonly Vector3 a,b,j,eye,elbow;
        readonly float l1,l2,span;
        readonly Vector3 scale1,scale2;
        public float Error;
        public Linkage(Transform frame,Transform bogie){
            root=frame;cart=bogie;
            bool left=cart.name=="Bogie_L";
            var all=root.GetComponentsInChildren<Transform>();
            Transform Node(int id)=>System.Array.Find(all,t=>t.name=="Link_"+id);
            lower=Node(left?38:64);upper=Node(left?39:65);
            barrel=Node(left?47:58);rod=Node(left?48:59);
            scale1=lower.localScale;scale2=upper.localScale;
            a=Pos(lower);b=Pos(upper);
            j=Pos(barrel);
            var u=Axis(lower);var v=Axis(upper);
            var n=Vector3.Cross(u,v);
            l1=Vector3.Dot(Vector3.Cross(b-a,v),n)/n.sqrMagnitude;
            var pivot=a+u*l1;
            l2=Vector3.Distance(pivot,b);
            elbow=pivot;
            // J and E from blender_setup.py, expressed in model metres.
            span=new Vector2(1.99f-.72f,.50f-.149f).magnitude;
            eye=Relative(cart).inverse.MultiplyPoint3x4(j+Axis(barrel)*span);
        }
        Matrix4x4 Relative(Transform t){
            var result=Matrix4x4.identity;
            while(t && t!=root){
                result=Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale)*result;
                t=t.parent;
            }
            return result;
        }
        Vector3 Pos(Transform t)=>Relative(t).MultiplyPoint3x4(Vector3.zero);
        Vector3 Axis(Transform t)=>Relative(t).MultiplyVector(Vector3.up).normalized;
        void Aim(Transform t,Vector3 start,Vector3 end){
            var inv=Relative(t.parent).inverse;
            t.localPosition=inv.MultiplyPoint3x4(start);
            var dir=inv.MultiplyVector(end-start).normalized;
            var right=t.localRotation*Vector3.right;
            t.localRotation=Quaternion.LookRotation(Vector3.Cross(right,dir),dir);
        }
        public void Solve(Vector3 slide){
            slide=root.InverseTransformVector(slide);
            var p=a+slide;var q=b;
            var d=q-p;float length=Mathf.Max(.001f,d.magnitude);
            var axis=d/length;
            var side=Vector3.ProjectOnPlane(elbow-a,axis).normalized;
            float x=Mathf.Clamp((length*length+l1*l1-l2*l2)/(2*length),0,length);
            var mid=p+axis*x+side*Mathf.Sqrt(Mathf.Max(0,l1*l1-x*x));
            Aim(lower,p,mid);Aim(upper,q,mid);
            var s=scale1;s.y*=Vector3.Distance(mid,p)/l1;lower.localScale=s;
            s=scale2;s.y*=Vector3.Distance(mid,q)/l2;upper.localScale=s;
            var top=j;var bottom=Relative(cart).MultiplyPoint3x4(eye)+slide;
            Aim(barrel,top,bottom);
            Aim(rod,bottom-(bottom-top).normalized*span,bottom);
            Error=Mathf.Max(Vector3.Distance(Pos(rod)+Axis(rod)*span,bottom),
                Vector3.Distance(Pos(lower)+Axis(lower)*(l1*lower.localScale.y/scale1.y),
                                 Pos(upper)+Axis(upper)*(l2*upper.localScale.y/scale2.y)));
        }
    }
    // Nose pin centres measured in the deployed H6J mesh frame.
    sealed class NoseScissors {
        readonly Transform frame,lower,upper;
        readonly Vector3 a=new Vector3(.00045f,-2.802f,10.966f);
        readonly Vector3 b=new Vector3(.00045f,-2.211f,10.980f);
        readonly Vector3 joint=new Vector3(.00045f,-2.497f,11.058f);
        readonly float first,second;
        readonly Vector3 lowRest,highRest;
        readonly Quaternion lowRot,highRot;
        Transform Pivot(Transform mesh,Vector3 pin){
            var p=new GameObject("Stroke_"+mesh.name).transform;
            p.SetParent(mesh.parent,false);
            p.position=frame.TransformPoint(pin);
            p.rotation=frame.rotation*Quaternion.LookRotation(Vector3.Cross(Vector3.right,joint-pin),joint-pin);
            mesh.SetParent(p,true);
            return p;
        }
        public NoseScissors(Transform root,Transform group){
            frame=root;
            var children=group.GetComponentsInChildren<MeshFilter>();
            lower=Pivot(System.Array.Find(children,m=>m.name.StartsWith("vehicle#79_")).transform,a);
            upper=Pivot(System.Array.Find(children,m=>m.name.StartsWith("vehicle#80_")).transform,b);
            first=(joint-a).magnitude;second=(joint-b).magnitude;
            lowRest=lower.localPosition;highRest=upper.localPosition;lowRot=lower.localRotation;highRot=upper.localRotation;
        }
        public void Reset(){
            lower.localPosition=lowRest;upper.localPosition=highRest;
            lower.localRotation=lowRot;upper.localRotation=highRot;
            lower.localScale=upper.localScale=Vector3.one;
        }
        public void Set(float stroke){
            var p=a+Vector3.up*stroke;var d=b-p;
            float len=d.magnitude;
            float x=(first*first-second*second+len*len)/(2*len);
            float reach=Mathf.Max(.015f,Mathf.Sqrt(Mathf.Max(0,first*first-x*x)));
            var mid=p+d.normalized*x+Vector3.Cross(Vector3.right,d.normalized)*reach;
            void Arm(Transform t,Vector3 v,float rest){
                t.rotation=frame.rotation*Quaternion.LookRotation(Vector3.Cross(Vector3.right,v),v);
                t.localScale=new Vector3(1,v.magnitude/rest,1);
            }
            lower.localPosition=lowRest+lower.parent.InverseTransformVector(frame.up*stroke);
            upper.localPosition=highRest;
            Arm(lower,mid-p,first);Arm(upper,mid-b,second);
        }
    }
    sealed class Strut {
        public NoseScissors nose;
        public Linkage links;
        public readonly List<(Transform mesh,Vector3 rest,float ratio)> parts=new List<(Transform,Vector3,float)>();
        public float stroke=-.18f,shown;
        public Transform group;
        public SphereCollider[] axles;
        public Quaternion unloaded;
        public bool initialized;
        public Vector3 normal;
        public int contacts,previous;
        public void Pitch(bool extended,float dt){
            if(axles.Length!=2)return;
            if(!extended){initialized=false;contacts=previous=0;normal=Vector3.zero;return;}
            if(!initialized){unloaded=group.localRotation;initialized=true;}
            var target=unloaded;
            if(contacts>0){
                var line=axles[1].transform.position-axles[0].transform.position;
                var tangent=Vector3.ProjectOnPlane(line,normal.normalized);
                if(tangent.sqrMagnitude>.001f){
                    var correction=Quaternion.FromToRotation(line,tangent);
                    var local=Quaternion.Inverse(group.parent.rotation)*correction*group.rotation;
                    target=Quaternion.RotateTowards(unloaded,local,22);
                }
            }
            group.localRotation=Quaternion.RotateTowards(group.localRotation,target,75*dt);
            previous=contacts;contacts=0;normal=Vector3.zero;
        }
    }
    sealed class Tire {
        public Transform mesh;
        public Quaternion rest;
        public Vector3 pivot;
        public float angle,rate,turn;
        public bool contact;
    }
    readonly Dictionary<SphereCollider,Tire> rolling=new Dictionary<SphereCollider,Tire>();
    Transform fork;
    Quaternion forkRest;
    float steerVisual;
    public float Steering=>steerVisual;
    public int RollingCount=>rolling.Count;
    public void WheelMotion(SphereCollider axle,float velocity,float steer){
        if(!rolling.TryGetValue(axle,out var tire))return;
        tire.rate=velocity/Mathf.Max(.1f,axle.radius*Mathf.Abs(axle.transform.lossyScale.x))*Mathf.Rad2Deg;
        tire.turn=steer;tire.contact=true;
    }
    void Roll(bool down,float dt){
        foreach(var pair in rolling){
            var t=pair.Value;var m=t.mesh;
            if(!m)continue;
            if(!t.contact)t.rate=Mathf.MoveTowards(t.rate,0,dt*320);
            m.localRotation=t.rest;
            bool nose=pair.Key.name=="COL_82";
            if(nose){
                steerVisual=Mathf.MoveTowards(steerVisual,down&&t.contact?t.turn:0,dt*115);
                if(fork)fork.localRotation=forkRest;
            }
            if(down){
                var center=m.TransformPoint(t.pivot);
                t.angle=(t.angle+t.rate*dt)%360;
                m.RotateAround(center,frame.right,t.angle);
                if(nose && fork){
                    var pivot=fork.GetComponent<MeshFilter>().sharedMesh.bounds.center;
                    var pin=fork.TransformPoint(pivot);
                    fork.RotateAround(pin,frame.up,steerVisual);
                    m.RotateAround(pin,frame.up,steerVisual);
                }
            }else t.rate=t.angle=0;
            t.contact=false;
        }
    }
    readonly Dictionary<Transform,Strut> struts=new Dictionary<Transform,Strut>();
    Transform frame;
    public float PinError {get;private set;}
    public void Bind(Transform root){
        frame=root;
        var meshes=root.GetComponentsInChildren<MeshFilter>();
        foreach(var w in root.GetComponentsInChildren<SphereCollider>()){
            string id="vehicle#"+w.name.Substring(4)+"_";
            var tire=System.Array.Find(meshes,m=>m.name.StartsWith(id));
            if(tire)rolling[w]=new Tire{mesh=tire.transform,rest=tire.transform.localRotation,pivot=tire.sharedMesh.bounds.center};
            if(w.name=="COL_82"){
                fork=System.Array.Find(meshes,m=>m.name.StartsWith("vehicle#77_")).transform;
                forkRest=fork.localRotation;
            }
            var group=w.transform.parent;
            if(struts.ContainsKey(group))continue;
            var strut=new Strut{group=group,axles=group.GetComponentsInChildren<SphereCollider>()};
            struts.Add(group,strut);
            bool left=group.name=="Bogie_L";
            bool nose=group.name=="Gear_N";
            foreach(var mf in meshes){
                var t=mf.transform;
                string n=t.parent.name;
                float ratio=0;
                if(nose){
                    if(t.parent!=group)continue;
                    if(t.name.StartsWith("vehicle#77_") || t.name.StartsWith("vehicle#82_"))ratio=1;

                }else if(t.parent==group || n==(left?"Piston_L":"Piston_R"))ratio=1;
                if(ratio>0)strut.parts.Add((t,t.localPosition,ratio));
            }
        }
    }
    public void Animate(Vector3 up,bool extended,float dt){
        // Pitch the complete bogie at its bearing. Spring travel only offsets visible parts.
        foreach(var leg in struts.Values){
            if(extended && leg.group.name=="Gear_N" && leg.nose==null)leg.nose=new NoseScissors(frame,leg.group);
            if(extended && leg.axles.Length==2 && leg.links==null)leg.links=new Linkage(frame,leg.group);
            leg.Pitch(extended,dt);
            leg.shown=extended?Mathf.MoveTowards(leg.shown,leg.stroke,dt*2.4f):0;
            foreach(var p in leg.parts)
                p.mesh.localPosition=p.rest+p.mesh.parent.InverseTransformVector(up*(leg.shown*p.ratio));
            if(extended)leg.nose?.Set(leg.shown);else leg.nose?.Reset();
            if(extended && leg.links!=null){
                leg.links.Solve(up*leg.shown);
                PinError=Mathf.Max(PinError,leg.links.Error);
            }
            leg.stroke=-.18f;
        }
        Roll(extended,dt);
    }
    public static float Support(float compression,float velocity){
        return Mathf.Clamp(60*compression-12*velocity,0,42);
    }
    public bool Apply(Rigidbody body,SphereCollider wheel,Transform owner,float mass,float steer,float brake,out RaycastHit ground){
        ground=default;
        if(!wheel.enabled || !wheel.gameObject.activeInHierarchy || body.isKinematic)return false;
        var up=owner.up;
        if(prepared.Add(wheel))wheel.center+=wheel.transform.InverseTransformVector(up*Travel);
        var b=wheel.bounds;
        // Cast from above the wheel even after bottoming out. Use the same
        // extension datum for both clearance checks and load-bearing rays.
        const float lift=1.55f;
        var start=b.center+up*lift;
        float reach=b.extents.y+lift+.18f+Travel;
        int count=Physics.RaycastNonAlloc(start,-up,hits,reach,~0,QueryTriggerInteraction.Ignore);
        float best=reach;
        float fallback=reach;RaycastHit raised=default;
        for(int i=0;i<count;i++){
            var h=hits[i];
            if(h.rigidbody==body || h.transform.IsChildOf(owner) || h.distance>=best || Vector3.Dot(h.normal,up)<.6f)continue;
            // A door sill can sit above the continuous floor. Prefer the floor
            // inside the available suspension travel, retaining support on a single mesh.
            if(wheel.isTrigger && h.distance<b.extents.y+lift-.05f){
                if(h.distance<fallback){fallback=h.distance;raised=h;}
                continue;
            }
            best=h.distance;ground=h;
        }
        if(best>=reach && fallback<reach){best=fallback;ground=raised;}
        if(best>=reach)return false;
        if(mass<=0)return true;
        if(struts.TryGetValue(wheel.transform.parent,out var leg))
        {
            leg.stroke=Mathf.Max(leg.stroke,Mathf.Min(Travel,reach-best-.18f));
            leg.normal+=ground.normal;leg.contacts++;
        }
        var v=body.GetPointVelocity(ground.point);
        if(ground.rigidbody)v-=ground.rigidbody.GetPointVelocity(ground.point);
        bool nose=wheel.name=="COL_82";
        var course=Quaternion.AngleAxis(nose?steer:0,ground.normal)*Vector3.ProjectOnPlane(owner.forward,ground.normal).normalized;
        WheelMotion(wheel,Vector3.Dot(v,course),steer);
        float weight=nose?.18f:.41f/Mathf.Max(1,leg?.previous??1);
        float depth=reach-best;
        float speed=Vector3.Dot(v,ground.normal);
        float support=Support(depth,speed)*weight;
        // Progressive stop before the trigger-only wheel reaches full compression.
        float reserve=Mathf.Max(0,depth-.245f);
        float loadShare=nose?1f:weight;
        support+=loadShare*Mathf.Min(28,reserve*105+Mathf.Clamp01(reserve/.055f)*Mathf.Max(0,-speed)*7);
        var grip=MountedGear.GroundForce(owner.forward,ground.normal,v,steer,brake,nose);
        var friction=Vector3.ClampMagnitude(grip,support*.94f);
        body.AddForceAtPosition(ground.normal*(support*mass),ground.point);
        var longitudinal=Vector3.Project(friction,Vector3.ProjectOnPlane(owner.forward,ground.normal));
        float height=Mathf.Max(0,Vector3.Dot(body.worldCenterOfMass-ground.point,ground.normal));
        float offset=Mathf.Max(0,height-3.2f)*Mathf.Clamp01(brake);
        body.AddForceAtPosition((friction-longitudinal)*mass,ground.point);
        body.AddForceAtPosition(longitudinal*mass,ground.point+ground.normal*offset);
        return true;
    }
 }
}
