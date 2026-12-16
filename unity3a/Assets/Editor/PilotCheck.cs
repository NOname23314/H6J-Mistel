using UnityEngine;
using UnityEditor;
using System.Linq;
using Mistel3A;
public static class PilotCheck {
 static void Check(bool ok,string msg){if(!ok)throw new System.Exception(msg);}
 public static void Run(){
  Physics.simulationMode=SimulationMode.Script;
  foreach(bool mounted in new[]{false,true})foreach(float angle in new[]{0f,60f,-60f,90f,150f}){
   var probe=new GameObject("Slip");
   var b=probe.AddComponent<Rigidbody>();b.mass=50000;b.position=Vector3.up*1000;
   b.velocity=Quaternion.Euler(0,angle,0)*Vector3.forward*180;
   var initial=b.velocity;
   var f=new FlightModel{Jets=new FlightModel.TwinJet(b.mass)};
   if(mounted)f.MountedStep(b,.02f,0,0,0,0,0,1);
   else f.Step(b,.02f,0,180,0,1,false);
   Physics.Simulate(.02f);
   float ay=b.velocity.y/.02f,ax=(b.velocity.x-initial.x)/.02f;
   Debug.Log($"SLIP {mounted} {angle} ay={ay:F2} ax={ax:F2} roll={b.angularVelocity.z:F4}");
   if(angle==0)Check(Mathf.Abs(ax)<.01f && (mounted||Mathf.Abs(ay)<.1f),"straight");
   else Check((!mounted||f.WingSupport<.05f) && ay< -4 && ax*Mathf.Sign(angle)< -2 && b.angularVelocity.z*Mathf.Sign(angle)>0,"large slip must lose support and roll");
   Object.DestroyImmediate(probe);
  }
  foreach(float angle in new[]{60f,-60f,90f,150f}){
   var probe=new GameObject("Continuous sideslip");
   var b=probe.AddComponent<Rigidbody>();b.mass=58340;b.position=Vector3.up*1500;
   b.inertiaTensor=new Vector3(40,75,35)*b.mass;
   b.velocity=Quaternion.Euler(0,angle,0)*Vector3.forward*180;
   var f=new FlightModel{Jets=new FlightModel.TwinJet(34100)};
   float peak=0,minHeight=1500;
   for(int k=0;k<250;k++){
    f.MountedStep(b,.02f,0,0,0,0,0,1);
    Physics.Simulate(.02f);
    minHeight=Mathf.Min(minHeight,b.position.y);peak=Mathf.Max(peak,Mathf.Abs(b.transform.right.y));
   }
   var local=b.transform.InverseTransformDirection(b.velocity);
   float beta=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
   Debug.Log($"SLIP5 {angle} final={beta:F1} speed={b.velocity.magnitude:F1} drop={1500-b.position.y:F1} bankSin={peak:F2}");
   Check(Mathf.Abs(beta)<Mathf.Abs(angle)*.65f && peak>.1f && minHeight<1495 && b.velocity.magnitude<180,"sustained sideslip");
   Object.DestroyImmediate(probe);
  }
  var ground=new GameObject("Runway").AddComponent<BoxCollider>();
  ground.transform.position=Vector3.down*.5f;ground.size=new Vector3(500,1,10000);
  foreach(float mass in new[]{50550f,58340f})foreach(bool updated in new[]{false,true}){
   var root=new GameObject("Pilot test");
   root.transform.position=Vector3.up*8.8f;
   var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/H6JFree.prefab"),root.transform,false);
   model.transform.localPosition=new Vector3(0,-5.3f,-3);
   var anim=model.GetComponentInChildren<Animation>();
   anim.GetClip("GearDeploy").SampleAnimation(anim.gameObject,2);
   var wheels=model.GetComponentsInChildren<SphereCollider>();
   foreach(var w in wheels)w.isTrigger=true;
   var springs=new Suspension();springs.Bind(model.transform);
   var rig=model.AddComponent<AirframeRig>();rig.Bind();
   if(!updated && mass<51000){
    rig.Exhaust(.42f,.9f);
    var jets=model.GetComponentsInChildren<ParticleSystem>();
    Check(jets.Length==2 && jets[1].emission.rateOverTime.constant>jets[0].emission.rateOverTime.constant,"twin smoke");
    rig.Exhaust(0,0);Check(jets.All(j=>j.emission.rateOverTime.constant==0),"smoke off");
    Check(springs.RollingCount==5,"wheel count");
    var tires=model.GetComponentsInChildren<MeshFilter>().Where(m=>m.name.Contains("gear_wheel")).ToArray();
    var home=tires.Select(m=>m.transform.localRotation).ToArray();
    foreach(var w in wheels)springs.WheelMotion(w,9,25);
    springs.Animate(Vector3.up,true,.1f);
    Check(tires.Length==5 && tires.Select((m,i)=>Quaternion.Angle(m.transform.localRotation,home[i])).All(a=>a>5) && springs.Steering>5,"wheel animation");
    springs.Animate(Vector3.up,false,1);
    Check(springs.Steering==0 && tires.Select((m,i)=>Quaternion.Angle(m.transform.localRotation,home[i])).All(a=>a<.1f),"wheel reset");
    foreach(var c in model.GetComponentsInChildren<BoxCollider>().Where(c=>c.name.Contains("Body_") || c.name.Contains("Duct_")))Debug.Log("HULL "+c.name+" "+c.bounds.size);
    Debug.Log("MOTION checks passed");
   }
   var rb=root.AddComponent<Rigidbody>();rb.mass=mass;rb.centerOfMass=Vector3.zero;
   rb.inertiaTensorRotation=Quaternion.identity;rb.inertiaTensor=new Vector3(40,75,35)*mass;
   var fm=new FlightModel{Jets=new FlightModel.TwinJet(34100)};
   Physics.SyncTransforms();
   float off=0,run=0,kt=0;int free=0,noseFree=0;float rotate=0;
   for(int i=0;i<2400;i++){
    var t=root.transform;float speed=rb.velocity.z;
    float pull=Mathf.SmoothStep(0,1,Mathf.InverseLerp(updated?45:65,updated?52:79,speed));
    float pitch=Mathf.Clamp01((.135f-t.forward.y)*10)*pull;
    // Same proxy for stock KR thrust and steady lift in both runs.
    rb.AddForce(Vector3.forward*170000+t.up*(speed*speed*30));
    fm.MountedStep(rb,.02f,1,0,updated?-pitch:pitch,0,1,1,mass,updated?rig:null,updated && free<5);
    bool contact=false;
    bool nose=false;
    foreach(var w in wheels)if(springs.Apply(rb,w,t,mass,0,0,out _)){contact=true;if(w.name=="COL_82")nose=true;}
    noseFree=(nose||speed<35)?0:noseFree+1;
    if(noseFree==5 && rotate==0)rotate=speed*1.943844f;
    springs.Animate(t.up,true,.02f);Physics.Simulate(.02f);
    free=contact?0:free+1;
    if(free==15 && off==0){off=i*.02f;kt=speed*1.943844f;run=rb.position.z*3.28084f;}
    if(rb.position.y>8.624f+15.24f)break;
   }
   Debug.Log($"PILOT mass={mass} updated={updated} rotate={rotate:F1} ktn={kt:F1} ft={run:F0} seconds={off:F2} endAGL={(rb.position.y-8.624f)*3.28084f:F1}");
   Check(off>0 && rb.position.y>23.8f,"no climb");
   if(updated){
    // Native local +X pitches forward down. Check the nose, not just the command sign.
    foreach(float direction in new[]{-1f,1f}){
     rb.useGravity=false;rb.position=Vector3.up*500;
     foreach(float gear in new[]{1f,.75f,.5f,.25f,0f}){
      rb.rotation=Quaternion.identity;rb.angularVelocity=Vector3.zero;
      rig.PilotPose(0,0,0,gear,1);
      for(int k=0;k<25;k++){
       rb.velocity=rb.rotation*Vector3.forward*82;
       fm.MountedStep(rb,.02f,0,0,direction,0,gear,1,mass,rig);
       Physics.Simulate(.02f);
      }
      float elevation=Mathf.Asin((rb.rotation*Vector3.forward).y)*Mathf.Rad2Deg;
      Debug.Log($"PILOT gear={gear:F2} pitch={direction} elevation={elevation:F2}");
      Check(elevation*direction<-.5f,"nose moves against stick");
     }
    }
    foreach(var axis in new[]{Vector3.right,Vector3.up,Vector3.forward,-Vector3.right,-Vector3.up,-Vector3.forward}){
     rb.useGravity=false;rb.position=Vector3.up*500;rb.rotation=Quaternion.identity;rb.angularVelocity=Vector3.zero;rig.PilotPose(0,0,0,0,1);
     for(int k=0;k<40;k++){
      rb.velocity=rb.rotation*Vector3.forward*95;
      fm.MountedStep(rb,.02f,0,axis.z,axis.x,axis.y,0,1,mass,rig);Physics.Simulate(.02f);
     }
     float rate=Vector3.Dot(rb.angularVelocity,axis)*Mathf.Rad2Deg;
     Debug.Log($"PILOT axis={axis} rate={rate:F2}");
     Check(rate*(axis.z!=0?-1:1)>3,"wrong direction");
     for(int k=0;k<180;k++){
      rb.velocity=rb.rotation*Vector3.forward*95;
      fm.MountedStep(rb,.02f,0,0,0,0,0,1,mass,rig);Physics.Simulate(.02f);
     }
     Check(rb.angularVelocity.magnitude<.02f,"stick release");
    }
    foreach(float rudder in new[]{-1f,1f}){
     rb.useGravity=true;rb.position=Vector3.up*2000;rb.rotation=Quaternion.identity;
     rb.velocity=Vector3.forward*155;rb.angularVelocity=Vector3.zero;
     rig.PilotPose(0,0,0,0,1);
     float maxSlip=0;
     for(int k=0;k<400;k++){
      fm.MountedStep(rb,.02f,.6f,0,0,rudder,0,1,mass,rig);
      Physics.Simulate(.02f);
      var local=rb.transform.InverseTransformDirection(rb.velocity);
      maxSlip=Mathf.Max(maxSlip,Mathf.Abs(Mathf.Atan2(local.x,local.z))*Mathf.Rad2Deg);
     }
     Debug.Log($"HELD mass={mass} rudder={rudder} peak={maxSlip:F1} drop={2000-rb.position.y:F1} bank={rb.transform.right.y:F2}");
     Check(maxSlip>3 && maxSlip<50 && Mathf.Abs(rb.transform.right.y)>.04f,"sustained rudder");
    }
    rb.useGravity=false;rig.PilotPose(0,0,0,0,1);Physics.SyncTransforms();
    foreach(var c in model.GetComponentsInChildren<BoxCollider>().Where(b=>b.name.Contains("elevator")))
        rig.Hit(c.bounds.center,1,c);
    rb.angularVelocity=Vector3.zero;
    for(int k=0;k<30;k++){
        rb.velocity=rb.rotation*Vector3.forward*95;
        fm.MountedStep(rb,.02f,0,0,1,0,0,rig.Health,mass,rig);Physics.Simulate(.02f);
    }
    Check(rb.angularVelocity.magnitude<.005f,"disabled elevator");
    Debug.Log("PILOT neutral and disabled elevator OK");
   }
   Object.DestroyImmediate(root);
  }
 }
}





